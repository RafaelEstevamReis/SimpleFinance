namespace Simple.Finance.WebApi.Tests;

using ModelContextProtocol.Client;
using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

/// <summary>
/// The tools that reach outside the money records: the account and its settings, the planning
/// drafts, and the audit trail of a period
/// </summary>
[Collection(McpHostCollection.Name)]
public class McpAccountAndPlanningTests(McpTestHost host)
{
    private static readonly DateTime past = new(2026, 3, 10, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task A_fresh_account_reports_an_empty_database()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());

        var info = await client.CallJsonAsync("get_account");

        Assert.Equal(0, info.GetProperty("database").GetProperty("walletCount").GetInt32());
        Assert.StartsWith("db_", info.GetProperty("database").GetProperty("fileName").GetString());
    }

    [Fact]
    public async Task A_preference_is_written_read_back_and_removed()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());

        await client.CallJsonAsync("save_preference", new { name = "ui-theme", value = "dark" });
        await client.CallJsonAsync("save_preference", new { name = "ui-theme", value = "light" });

        var all = await client.CallJsonAsync("get_preferences");
        var only = all.EnumerateArray().Single();

        // Writing the same name twice replaces it, it never duplicates
        Assert.Equal("ui-theme", only.GetProperty("name").GetString());
        Assert.Equal("light", only.GetProperty("value").GetString());

        await client.CallTextAsync("delete_preference", new { name = "ui-theme" });
        Assert.Empty((await client.CallJsonAsync("get_preferences")).EnumerateArray());
    }

    [Fact]
    public async Task A_preference_name_outside_the_rule_is_refused()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());

        var message = await client.CallExpectingErrorAsync("save_preference", new { name = "UI/Theme", value = "dark" });

        Assert.Contains("'a'-'z'", message);
    }

    [Fact]
    public async Task A_scenario_item_takes_its_sign_from_the_category_and_moves_no_balance()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);

        var scenarioId = (await client.CallJsonAsync("save_scenario", new { id = 0, name = "Move house" }))
            .GetProperty("id").GetInt64();

        var items = await client.CallJsonAsync("save_scenario_items", new
        {
            scenarioId,
            items = new[] { new { id = 0, walletId, categoryId = expenseId, date = past, value = 1200m, name = "Rent", isEnabled = true } },
        });

        Assert.Equal(-1200m, items.EnumerateArray().Single().GetProperty("value").GetDecimal());

        // A draft is not money: no balance can see it
        var balances = await client.CallJsonAsync("get_balances", new { atDate = past.AddYears(1) });
        Assert.Equal(0m, balances.EnumerateArray().Single(o => o.GetProperty("walletId").GetInt64() == walletId)
                                 .GetProperty("balance").GetDecimal());
    }

    [Fact]
    public async Task The_projection_takes_an_item_only_while_its_scenario_and_itself_are_on()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);

        var scenarioId = (await client.CallJsonAsync("save_scenario", new { id = 0, name = "New job", isActive = true }))
            .GetProperty("id").GetInt64();
        var items = await client.CallJsonAsync("save_scenario_items", new
        {
            scenarioId,
            items = new[]
            {
                new { id = 0, walletId, categoryId = expenseId, date = past, value = 100m, name = "Commute", isEnabled = true },
                new { id = 0, walletId, categoryId = expenseId, date = past, value = 200m, name = "Parking", isEnabled = false },
            },
        });
        var enabledId = items.EnumerateArray().First().GetProperty("id").GetInt64();

        var window = new { start = past.AddDays(-1), end = past.AddDays(1) };

        var active = await client.CallJsonAsync("project_scenarios", new { window.start, window.end, isActive = true });
        Assert.Equal("Commute", active.EnumerateArray().Single().GetProperty("name").GetString());

        // The complement is exact: the disabled item is the one the projection leaves out
        var inactive = await client.CallJsonAsync("project_scenarios", new { window.start, window.end, isActive = false });
        Assert.Equal("Parking", inactive.EnumerateArray().Single().GetProperty("name").GetString());

        // Turning the scenario off takes its enabled item with it
        await client.CallTextAsync("set_scenarios_active", new { ids = new[] { scenarioId }, active = false });
        Assert.Empty((await client.CallJsonAsync("project_scenarios", new { window.start, window.end, isActive = true })).EnumerateArray());

        // And so does disabling the item alone
        await client.CallTextAsync("set_scenarios_active", new { ids = new[] { scenarioId }, active = true });
        await client.CallTextAsync("set_scenario_items_enabled", new { ids = new[] { enabledId }, enabled = false });
        Assert.Empty((await client.CallJsonAsync("project_scenarios", new { window.start, window.end, isActive = true })).EnumerateArray());
    }

    [Fact]
    public async Task The_scenario_list_says_how_much_is_in_each_one_without_listing_it()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);

        var scenarioId = (await client.CallJsonAsync("save_scenario", new { id = 0, name = "Move out", isActive = true }))
            .GetProperty("id").GetInt64();

        await client.CallJsonAsync("save_scenario_items", new
        {
            scenarioId,
            items = new[]
            {
                new { id = 0, walletId, categoryId = expenseId, date = past, value = 5200m, name = "Deposit", isEnabled = true },
                new { id = 0, walletId, categoryId = expenseId, date = past, value = 2600m, name = "Rent", isEnabled = true },
            },
        });

        var listed = (await client.CallJsonAsync("get_scenarios")).EnumerateArray().Single();

        // The list carries the real figures: an empty 'items' array would read as a scenario with
        // nothing in it, and that is exactly the number a plan is decided on
        Assert.Equal(2, listed.GetProperty("itemCount").GetInt32());
        Assert.Equal(-7800m, listed.GetProperty("itemsTotal").GetDecimal());
        Assert.Equal(JsonValueKind.Null, listed.GetProperty("items").ValueKind);

        var one = (await client.CallJsonAsync("get_scenarios", new { scenarioId })).EnumerateArray().Single();

        Assert.Equal(2, one.GetProperty("items").EnumerateArray().Count());
    }

    [Fact]
    public async Task Deleting_a_scenario_takes_its_items_with_it()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);

        var scenarioId = (await client.CallJsonAsync("save_scenario", new { id = 0, name = "Buy the car" }))
            .GetProperty("id").GetInt64();
        await client.CallJsonAsync("save_scenario_items", new
        {
            scenarioId,
            items = new[] { new { id = 0, walletId, categoryId = expenseId, date = past, value = 500m, name = "Installment", isEnabled = true } },
        });

        await client.CallTextAsync("delete_scenario", new { scenarioId });

        Assert.Empty((await client.CallJsonAsync("get_scenarios")).EnumerateArray());
        Assert.Empty((await client.CallJsonAsync("project_scenarios",
            new { start = past.AddDays(-1), end = past.AddDays(1), isActive = (bool?)null })).EnumerateArray());
    }

    [Fact]
    public async Task The_change_log_of_a_period_carries_the_writes_of_that_period()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);

        await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Groceries",
            dueDate = past,
            dueValue = 150m,
        });

        var log = await client.CallJsonAsync("search_changelog", new
        {
            start = DateTime.UtcNow.AddHours(-1),
            end = DateTime.UtcNow.AddHours(1),
        });

        var tables = log.GetProperty("entries").EnumerateArray()
                        .Select(o => o.GetProperty("table").GetString())
                        .ToArray();

        Assert.Contains("Wallet", tables);
        Assert.Contains("Transac", tables);
        // Scenarios are drafts and invoices are documents: neither is audited
        Assert.DoesNotContain("Scenario", tables);
    }

    private static async Task<(long walletId, long expenseId)> setupAsync(McpClient client)
    {
        var wallet = await client.CallJsonAsync("save_wallet", new { id = 0, name = "Checking", baseCurrency = "BRL" });
        var expense = await client.CallJsonAsync("save_category", new { id = 0, name = "Housing", isExpense = true });

        return (wallet.GetProperty("id").GetInt64(), expense.GetProperty("id").GetInt64());
    }
}
