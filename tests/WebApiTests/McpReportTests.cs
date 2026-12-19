namespace Simple.Finance.WebApi.Tests;

using ModelContextProtocol.Client;
using System;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// The readings that are computed here and nowhere else: the overview, the statement with its
/// running balance, the yearly matrix, a card's closing window, the pivot and the dedupe scan
/// </summary>
[Collection(McpHostCollection.Name)]
public class McpReportTests(McpTestHost host)
{
    [Fact]
    public async Task The_overview_projects_the_future_and_keeps_the_overdue_apart()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);
        var now = DateTime.UtcNow;

        await saveAsync(client, walletId, expenseId, "Settled", 100m, now.AddDays(-20), paid: true);
        await saveAsync(client, walletId, expenseId, "Late bill", 50m, now.AddDays(-5), paid: false);
        await saveAsync(client, walletId, expenseId, "Next bill", 70m, now.AddDays(10), paid: false);

        var overview = await client.CallJsonAsync("get_overview", new { aheadDays = 30 });
        var wallet = overview.GetProperty("wallets").EnumerateArray()
                             .Single(o => o.GetProperty("walletId").GetInt64() == walletId);

        Assert.Equal(-100m, wallet.GetProperty("committedBalance").GetDecimal());
        // The projection takes the bill ahead and ignores the one already late
        Assert.Equal(-170m, wallet.GetProperty("projectedBalance").GetDecimal());

        var overdue = overview.GetProperty("overdue");
        Assert.Equal(1, overdue.GetProperty("count").GetInt32());
        Assert.Equal(-50m, overdue.GetProperty("totals").EnumerateArray().Single().GetProperty("total").GetDecimal());

        var upcoming = overview.GetProperty("upcoming");
        Assert.Equal(1, upcoming.GetProperty("count").GetInt32());
        Assert.Equal("BRL", upcoming.GetProperty("totals").EnumerateArray().Single().GetProperty("currency").GetString());
    }

    [Fact]
    public async Task A_statement_opens_with_what_the_wallet_carried_in_and_skips_reversed_rows()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);

        var january = new DateTime(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc);
        var february = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc);

        await saveAsync(client, walletId, expenseId, "January rent", 100m, january, paid: true);
        await saveAsync(client, walletId, expenseId, "February groceries", 30m, february.AddDays(4), paid: true);
        var reversedId = await saveAsync(client, walletId, expenseId, "Cancelled", 999m, february.AddDays(5), paid: true);
        await client.CallJsonAsync("save_transaction", new
        {
            id = reversedId,
            walletId,
            categoryId = expenseId,
            description = "Cancelled",
            dueDate = february.AddDays(5),
            paymentDate = february.AddDays(5),
            dueValue = 999m,
            paidValue = 999m,
            status = "Reversed",
        });

        var statement = await client.CallJsonAsync("get_wallet_statement", new
        {
            walletId,
            start = february,
            end = february.AddMonths(1).AddTicks(-1),
        });

        Assert.Equal(-100m, statement.GetProperty("openingBalance").GetDecimal());
        Assert.Equal(-130m, statement.GetProperty("closingBalance").GetDecimal());

        var rows = statement.GetProperty("rows").EnumerateArray().ToArray();
        Assert.Equal(2, rows.Length);
        Assert.Equal(-130m, rows[0].GetProperty("runningBalance").GetDecimal());
        Assert.True(rows[0].GetProperty("counted").GetBoolean());
        // The reversed row is listed for the record and moves nothing
        Assert.False(rows[1].GetProperty("counted").GetBoolean());
        Assert.Equal(-130m, rows[1].GetProperty("runningBalance").GetDecimal());
    }

    [Fact]
    public async Task The_yearly_matrix_counts_the_future_and_drops_the_overdue()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);
        var cardId = (await client.CallJsonAsync("save_wallet", new { id = 0, name = "Card", baseCurrency = "BRL" }))
            .GetProperty("id").GetInt64();

        var now = DateTime.UtcNow;
        var year = now.Year;

        await saveAsync(client, walletId, expenseId, "Paid", 100m, now.AddHours(-6), paid: true);
        await saveAsync(client, walletId, expenseId, "Still ahead", 70m, now.AddHours(6), paid: false);
        await saveAsync(client, walletId, expenseId, "Overdue", 500m, now.AddHours(-6), paid: false);

        var reversedId = await saveAsync(client, walletId, expenseId, "Cancelled", 999m, now.AddHours(-6), paid: true);
        await client.CallJsonAsync("save_transaction", new
        {
            id = reversedId,
            walletId,
            categoryId = expenseId,
            description = "Cancelled",
            dueDate = now.AddHours(-6),
            paymentDate = now.AddHours(-6),
            dueValue = 999m,
            paidValue = 999m,
            status = "Reversed",
        });
        await client.CallJsonAsync("create_transfer", new
        {
            sourceWalletId = walletId,
            destinationWalletId = cardId,
            description = "Card invoice",
            value = 300m,
            dueDate = now.AddHours(-6),
        });

        var matrix = await client.CallJsonAsync("get_category_matrix", new { year });
        var row = matrix.GetProperty("rows").EnumerateArray().Single();

        // Paid plus the bill still ahead; the overdue one, the reversed one and the transfer are out
        Assert.Equal(-170m, row.GetProperty("total").GetDecimal());
        Assert.Equal("BRL", row.GetProperty("currency").GetString());
        Assert.Equal(-170m, matrix.GetProperty("totals").EnumerateArray().Single().GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task A_card_window_answers_the_debt_and_what_settles_it()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (_, expenseId) = await setupAsync(client);
        var cardId = (await client.CallJsonAsync("save_wallet", new { id = 0, name = "Card", baseCurrency = "BRL" }))
            .GetProperty("id").GetInt64();

        var march = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);

        await saveAsync(client, cardId, expenseId, "Groceries", 150m, march.AddDays(3), paid: true);
        await saveAsync(client, cardId, expenseId, "Fuel", 90m, march.AddDays(20), paid: true);
        await saveAsync(client, cardId, expenseId, "April purchase", 500m, march.AddMonths(1).AddDays(2), paid: true);

        var invoice = await client.CallJsonAsync("get_card_invoice", new
        {
            walletId = cardId,
            start = march,
            end = march.AddMonths(1).AddTicks(-1),
        });

        Assert.Equal(-240m, invoice.GetProperty("total").GetDecimal());
        // A transfer carries a positive value, and this one has no category on either leg
        Assert.Equal(240m, invoice.GetProperty("transferValue").GetDecimal());
        Assert.Equal(2, invoice.GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task The_pivot_sees_through_the_series_label_and_ignores_the_window()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);
        var otherId = (await client.CallJsonAsync("save_category", new { id = 0, name = "Food", isExpense = true }))
            .GetProperty("id").GetInt64();

        var source = await saveAsync(client, walletId, expenseId, "Rent (3/12)", 800m, new DateTime(2020, 3, 10, 0, 0, 0, DateTimeKind.Utc), paid: true);
        await saveAsync(client, walletId, expenseId, "Rent (Mar/2026)", 900m, new DateTime(2026, 3, 10, 0, 0, 0, DateTimeKind.Utc), paid: true);
        await saveAsync(client, walletId, expenseId, "Condo fee", 200m, new DateTime(2026, 3, 10, 0, 0, 0, DateTimeKind.Utc), paid: true);
        await saveAsync(client, walletId, otherId, "Rent", 10m, new DateTime(2026, 3, 10, 0, 0, 0, DateTimeKind.Utc), paid: true);

        var sameBill = await client.CallJsonAsync("find_similar", new { transactionId = source, by = "SameBill" });
        var rows = sameBill.GetProperty("rows").EnumerateArray().ToArray();

        // Six years apart, same bill wearing a different counter, and the row pivoted from is out
        Assert.Single(rows);
        Assert.Equal("[Pd] Rent (Mar/2026)", rows[0].GetProperty("text").GetString());

        var sameCategory = await client.CallJsonAsync("find_similar", new { transactionId = source, by = "SameCategory" });
        Assert.Equal(2, sameCategory.GetProperty("matched").GetInt32());
    }

    [Fact]
    public async Task The_scan_separates_what_is_stored_from_what_the_batch_repeats()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);
        var posted = new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc);

        await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Market",
            dueDate = posted,
            paymentDate = posted,
            dueValue = 120m,
            paidValue = 120m,
            status = "Paid",
            externalIdentifier = "FIT-1",
        });
        await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Pharmacy",
            dueDate = posted,
            paymentDate = posted,
            dueValue = 40m,
            paidValue = 40m,
            status = "Paid",
        });

        var row = (string description, decimal value, string? identifier) => new
        {
            walletId,
            categoryId = expenseId,
            description,
            dueDate = posted,
            paymentDate = posted,
            dueValue = value,
            paidValue = value,
            status = "Paid",
            externalIdentifier = identifier,
        };

        var scan = await client.CallJsonAsync("find_duplicates", new
        {
            walletId,
            rows = new[]
            {
                row("Market", -120m, "FIT-1"),     // the bank's own id: exact match
                row("Pharmacy", -40m, null),       // no id, but same day, value and description
                row("Bakery", -15m, "FIT-9"),      // genuinely new
                row("Bakery", -15m, "FIT-9"),      // the file repeating itself
            },
        });

        var verdicts = scan.GetProperty("rows").EnumerateArray()
                           .Select(o => o.GetProperty("verdict").GetString())
                           .ToArray();

        Assert.Equal(["Stored", "Stored", "New", "RepeatedInBatch"], verdicts);
        Assert.Equal("externalIdentifier", scan.GetProperty("rows").EnumerateArray().First().GetProperty("matchedBy").GetString());
        Assert.Equal("fingerprint", scan.GetProperty("rows").EnumerateArray().ElementAt(1).GetProperty("matchedBy").GetString());
        Assert.Equal(1, scan.GetProperty("newCount").GetInt32());
    }

    [Fact]
    public async Task The_flow_of_a_wallet_counts_both_sides_without_compensating_them()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);
        var incomeId = (await client.CallJsonAsync("save_category", new { id = 0, name = "Salary", isExpense = false }))
            .GetProperty("id").GetInt64();
        var savings = (await client.CallJsonAsync("save_wallet", new { id = 0, name = "Savings", baseCurrency = "BRL" }))
            .GetProperty("id").GetInt64();

        var day = new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc);
        await saveAsync(client, walletId, incomeId, "Salary", 100m, day, paid: true);
        await saveAsync(client, walletId, expenseId, "Market", 50m, day.AddDays(1), paid: true);

        await client.CallJsonAsync("create_transfer", new
        {
            sourceWalletId = walletId,
            destinationWalletId = savings,
            description = "Deposit",
            value = 30m,
            dueDate = day.AddDays(2),
            paid = true,
        });
        await client.CallJsonAsync("create_transfer", new
        {
            sourceWalletId = savings,
            destinationWalletId = walletId,
            description = "Withdrawal",
            value = 10m,
            dueDate = day.AddDays(3),
            paid = true,
        });

        // Paid outside the window, and owed inside it: neither one moved money in this window
        await saveAsync(client, walletId, incomeId, "Old salary", 900m, day.AddYears(-1), paid: true);
        await saveAsync(client, walletId, expenseId, "Bill to come", 700m, day.AddDays(4), paid: false);

        var flow = await client.CallJsonAsync("get_wallet_flow", new
        {
            walletId,
            start = day,
            end = day.AddDays(10),
        });

        // 100 in and 50 out stays 100 and 50, and the transfer legs are their own two figures
        Assert.Equal(100m, flow.GetProperty("simpleInflow").GetDecimal());
        Assert.Equal(50m, flow.GetProperty("simpleOutflow").GetDecimal());
        Assert.Equal(10m, flow.GetProperty("transferInflow").GetDecimal());
        Assert.Equal(30m, flow.GetProperty("transferOutflow").GetDecimal());
    }

    [Fact]
    public async Task A_reversed_row_moved_nothing_and_leaves_the_flow()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);
        var incomeId = (await client.CallJsonAsync("save_category", new { id = 0, name = "Salary", isExpense = false }))
            .GetProperty("id").GetInt64();

        var day = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc);
        await saveAsync(client, walletId, incomeId, "Salary", 200m, day, paid: true);
        var wrong = await saveAsync(client, walletId, expenseId, "Wrong charge", 80m, day, paid: true);

        var before = await client.CallJsonAsync("get_wallet_flow", new { walletId, start = day, end = day.AddDays(1) });
        Assert.Equal(80m, before.GetProperty("simpleOutflow").GetDecimal());

        await client.CallJsonAsync("reverse_transaction", new { id = wrong });

        var after = await client.CallJsonAsync("get_wallet_flow", new { walletId, start = day, end = day.AddDays(1) });
        Assert.Equal(0m, after.GetProperty("simpleOutflow").GetDecimal());
        Assert.Equal(200m, after.GetProperty("simpleInflow").GetDecimal());
    }

    [Fact]
    public async Task The_flow_of_a_wallet_that_does_not_exist_is_refused()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var day = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc);

        var message = await client.CallExpectingErrorAsync("get_wallet_flow",
            new { walletId = 9999L, start = day, end = day.AddDays(1) });

        Assert.Contains("Invalid Wallet Id", message);
    }

    private static async Task<(long walletId, long expenseId)> setupAsync(McpClient client)
    {
        var wallet = await client.CallJsonAsync("save_wallet", new { id = 0, name = "Checking", baseCurrency = "BRL" });
        var expense = await client.CallJsonAsync("save_category", new { id = 0, name = "Housing", isExpense = true });

        return (wallet.GetProperty("id").GetInt64(), expense.GetProperty("id").GetInt64());
    }

    private static async Task<long> saveAsync(McpClient client, long walletId, long categoryId, string description, decimal value, DateTime date, bool paid)
    {
        var row = await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId,
            description,
            dueDate = date,
            paymentDate = date,
            dueValue = value,
            paidValue = paid ? value : 0m,
            status = paid ? "Paid" : "Unpaid",
        });

        return row.GetProperty("id").GetInt64();
    }
}
