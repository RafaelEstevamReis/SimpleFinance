namespace Simple.Finance.WebApi.Tests;

using ModelContextProtocol.Client;
using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

/// <summary>
/// The writes that exist because a full replacement is the wrong tool for them: undoing a
/// movement, materialising a series, and fixing a whole selection at once
/// </summary>
[Collection(McpHostCollection.Name)]
public class McpWriteTests(McpTestHost host)
{
    private static readonly DateTime past = new(2026, 3, 10, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Reversing_stops_the_balance_and_cannot_be_done_twice()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);

        var id = (await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Wrong charge",
            dueDate = past,
            paymentDate = past,
            dueValue = 200m,
            paidValue = 200m,
            status = "Paid",
        })).GetProperty("id").GetInt64();

        var reversed = await client.CallJsonAsync("reverse_transaction", new { id });
        Assert.StartsWith("[Rv] ", reversed.GetProperty("text").GetString());

        var balance = await client.CallJsonAsync("get_balances");
        Assert.Equal(0m, balance.EnumerateArray().Single(o => o.GetProperty("walletId").GetInt64() == walletId)
                                .GetProperty("balance").GetDecimal());

        // It still shows up in a search, and reversing it again is refused
        var search = await client.CallJsonAsync("search_transactions", new
        {
            dateType = "EffectiveDate",
            start = past.AddDays(-1),
            end = past.AddDays(1),
        });
        Assert.Single(search.GetProperty("rows").EnumerateArray());

        var message = await client.CallExpectingErrorAsync("reverse_transaction", new { id });
        Assert.Contains("already reversed", message);
    }

    [Fact]
    public async Task A_total_is_split_with_the_leftover_cents_on_the_row_the_bank_charges_them()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);

        var last = await client.CallJsonAsync("create_installments", new
        {
            walletId,
            categoryId = expenseId,
            description = "Fridge",
            firstDueDate = past,
            installments = 3,
            totalValue = 100m,
            remainderOn = "Last",
            paid = true,
        });

        var values = last.GetProperty("rows").EnumerateArray().Select(o => o.GetProperty("value").GetDecimal()).ToArray();
        Assert.Equal([-33.33m, -33.33m, -33.34m], values);
        Assert.Equal(-100m, last.GetProperty("totalValue").GetDecimal());
        Assert.Equal("[Pd] Fridge (1/3)", last.GetProperty("rows").EnumerateArray().First().GetProperty("text").GetString());

        var first = await client.CallJsonAsync("create_installments", new
        {
            walletId,
            categoryId = expenseId,
            description = "Sofa",
            firstDueDate = past,
            installments = 3,
            totalValue = 100m,
            remainderOn = "First",
        });

        Assert.Equal([-33.34m, -33.33m, -33.33m],
            first.GetProperty("rows").EnumerateArray().Select(o => o.GetProperty("value").GetDecimal()).ToArray());
    }

    [Fact]
    public async Task A_card_series_lands_paid_on_future_months_and_the_debt_is_the_whole_total()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (_, expenseId) = await setupAsync(client);
        var cardId = (await client.CallJsonAsync("save_wallet", new { id = 0, name = "Card", baseCurrency = "BRL" }))
            .GetProperty("id").GetInt64();

        var firstDue = DateTime.UtcNow.Date.AddDays(5);
        var series = await client.CallJsonAsync("create_installments", new
        {
            walletId = cardId,
            categoryId = expenseId,
            description = "Laptop",
            firstDueDate = firstDue,
            installments = 3,
            installmentValue = 100m,
            paid = true,
        });

        var rows = series.GetProperty("rows").EnumerateArray().ToArray();
        Assert.All(rows, row => Assert.StartsWith("[Pd] ", row.GetProperty("text").GetString()));
        Assert.Equal(firstDue.AddMonths(2), rows[2].GetProperty("date").GetDateTime().ToUniversalTime());

        // Committed carries the whole contracted debt; nothing has cleared yet
        var committed = (await client.CallJsonAsync("get_balances")).EnumerateArray()
            .Single(o => o.GetProperty("walletId").GetInt64() == cardId).GetProperty("balance").GetDecimal();
        var cleared = (await client.CallJsonAsync("get_cleared_balance", new { walletId = cardId }))
            .GetProperty("balance").GetDecimal();

        Assert.Equal(-300m, committed);
        Assert.Equal(0m, cleared);
    }

    [Fact]
    public async Task A_periodic_label_is_rendered_in_the_culture_the_person_reads()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);

        var brazilian = await client.CallJsonAsync("create_installments", new
        {
            walletId,
            categoryId = expenseId,
            description = "Conta de Energia",
            firstDueDate = new DateTime(2026, 2, 10, 0, 0, 0, DateTimeKind.Utc),
            installments = 2,
            installmentValue = 90m,
            label = "Periodic",
            labelCulture = "pt-BR",
        });

        var descriptions = brazilian.GetProperty("rows").EnumerateArray()
                                    .Select(o => o.GetProperty("text").GetString())
                                    .ToArray();

        Assert.Equal(["Conta de Energia (Fev/2026)", "Conta de Energia (Mar/2026)"], descriptions);

        // The label is a suffix, so the series is still one bill to the pivot
        var sourceId = brazilian.GetProperty("rows").EnumerateArray().First().GetProperty("id").GetInt64();
        var similar = await client.CallJsonAsync("find_similar", new { transactionId = sourceId, by = "SameBill" });
        Assert.Equal(1, similar.GetProperty("matched").GetInt32());
    }

    [Fact]
    public async Task A_bulk_edit_moves_the_due_day_and_the_value_of_a_whole_series()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);

        var series = await client.CallJsonAsync("create_installments", new
        {
            walletId,
            categoryId = expenseId,
            description = "Gym",
            firstDueDate = new DateTime(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc),
            installments = 2,
            installmentValue = 80m,
        });
        var ids = series.GetProperty("rows").EnumerateArray().Select(o => o.GetProperty("id").GetInt64()).ToArray();

        var updated = await client.CallJsonAsync("bulk_update_transactions", new { ids, value = 95m, dueDay = 31 });
        var rows = updated.GetProperty("rows").EnumerateArray().ToArray();

        Assert.Equal(2, updated.GetProperty("updated").GetInt32());
        // Unpaid rows: the effective date IS the due date, so there is nothing extra to show
        Assert.All(rows, row => Assert.Equal(JsonValueKind.Null, row.GetProperty("dueDate").ValueKind));
        Assert.All(rows, row => Assert.Equal(-95m, row.GetProperty("value").GetDecimal()));
        Assert.Equal(new DateTime(2026, 1, 31, 0, 0, 0, DateTimeKind.Utc), rows[0].GetProperty("date").GetDateTime().ToUniversalTime());
        // February has no 31st: the due day lands on the last day the month has
        Assert.Equal(new DateTime(2026, 2, 28, 0, 0, 0, DateTimeKind.Utc), rows[1].GetProperty("date").GetDateTime().ToUniversalTime());

        var settled = await client.CallJsonAsync("bulk_update_transactions", new { ids, settle = true });

        Assert.All(settled.GetProperty("rows").EnumerateArray(), row =>
        {
            Assert.StartsWith("[Pd] ", row.GetProperty("text").GetString());
            Assert.Equal(-95m, row.GetProperty("value").GetDecimal());
        });
    }

    [Fact]
    public async Task A_bulk_edit_refuses_to_move_rows_across_the_sign()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);
        var incomeId = (await client.CallJsonAsync("save_category", new { id = 0, name = "Salary", isExpense = false }))
            .GetProperty("id").GetInt64();

        var id = (await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Gym",
            dueDate = past,
            dueValue = 80m,
        })).GetProperty("id").GetInt64();

        var message = await client.CallExpectingErrorAsync("bulk_update_transactions",
            new { ids = new[] { id }, categoryId = incomeId });

        Assert.Contains("IsExpense", message);
    }

    [Fact]
    public async Task Installments_refuse_an_ambiguous_amount()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);

        var message = await client.CallExpectingErrorAsync("create_installments", new
        {
            walletId,
            categoryId = expenseId,
            description = "Fridge",
            firstDueDate = past,
            installments = 3,
            totalValue = 100m,
            installmentValue = 40m,
        });

        Assert.Contains("not both", message);
    }

    [Fact]
    public async Task A_transfer_series_writes_one_linked_pair_per_month_and_splits_the_total()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, _) = await setupAsync(client);
        var savings = (await client.CallJsonAsync("save_wallet", new { id = 0, name = "Savings", baseCurrency = "BRL" }))
            .GetProperty("id").GetInt64();

        var series = await client.CallJsonAsync("create_transfer_series", new
        {
            sourceWalletId = walletId,
            destinationWalletId = savings,
            description = "Card forecast",
            firstDueDate = past,
            months = 3,
            totalValue = 100m,
            label = "Periodic",
            labelCulture = "pt-BR",
        });

        var pairs = series.GetProperty("pairs").EnumerateArray().ToArray();
        Assert.Equal(3, pairs.Length);
        // A transfer has no sign of its own: the series moves magnitudes and the legs carry the sign
        Assert.Equal([33.33m, 33.33m, 33.34m], pairs.Select(o => o.GetProperty("value").GetDecimal()).ToArray());
        Assert.Equal(100m, series.GetProperty("totalValue").GetDecimal());
        Assert.Equal("Card forecast (Mar/2026)", pairs[0].GetProperty("description").GetString());
        Assert.Equal(past.AddMonths(2), pairs[2].GetProperty("date").GetDateTime().ToUniversalTime());

        // Every month is a real pair, cross-linked, with the money leaving one wallet and entering the other
        var pair = await client.CallJsonAsync("get_transfer", new { id = pairs[0].GetProperty("destinationId").GetInt64() });
        Assert.Equal(pairs[0].GetProperty("sourceId").GetInt64(), pair.GetProperty("source").GetProperty("id").GetInt64());
        Assert.Equal(-33.33m, pair.GetProperty("source").GetProperty("value").GetDecimal());
        Assert.Equal(33.33m, pair.GetProperty("destination").GetProperty("value").GetDecimal());

        // A forecast is not money yet: nothing is paid, so no balance moved
        var legs = await client.CallJsonAsync("get_transactions", new
        {
            ids = pairs.Select(o => o.GetProperty("sourceId").GetInt64()).ToArray(),
            fields = new[] { "Status" },
        });
        Assert.All(legs.GetProperty("rows").EnumerateArray(),
                   row => Assert.Equal("Unpaid", row.GetProperty("status").GetString()));

        var balance = (await client.CallJsonAsync("get_balances")).EnumerateArray()
            .Single(o => o.GetProperty("walletId").GetInt64() == savings).GetProperty("balance").GetDecimal();
        Assert.Equal(0m, balance);
    }

    [Fact]
    public async Task A_transfer_series_refuses_an_ambiguous_amount()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, _) = await setupAsync(client);
        var savings = (await client.CallJsonAsync("save_wallet", new { id = 0, name = "Savings", baseCurrency = "BRL" }))
            .GetProperty("id").GetInt64();

        var message = await client.CallExpectingErrorAsync("create_transfer_series", new
        {
            sourceWalletId = walletId,
            destinationWalletId = savings,
            description = "Card forecast",
            firstDueDate = past,
            months = 3,
            totalValue = 100m,
            transferValue = 40m,
        });

        Assert.Contains("not both", message);
    }

    [Fact]
    public async Task A_rename_writes_the_text_and_leaves_the_money_alone()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId) = await setupAsync(client);

        var id = (await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Powr",
            dueDate = past,
            paymentDate = past.AddDays(3),
            dueValue = 100m,
            paidValue = 118m,
            status = "Paid",
        })).GetProperty("id").GetInt64();

        var renamed = await client.CallJsonAsync("rename_transactions",
            new { rows = new[] { new { id, description = "Power" } } });

        Assert.Equal(1, renamed.GetProperty("requested").GetInt32());
        Assert.Equal(1, renamed.GetProperty("written").GetInt32());
        Assert.Equal(0, renamed.GetProperty("rows").EnumerateArray().Single().GetProperty("siblingId").GetInt64());

        // Everything the caller did not send is still what it was: this is the write that does not
        // ask for the record back
        var row = await client.CallJsonAsync("get_transaction", new { id });
        Assert.Equal("Power", row.GetProperty("description").GetString());
        Assert.Equal("Paid", row.GetProperty("status").GetString());
        Assert.Equal(past, row.GetProperty("dueDate").GetDateTime().ToUniversalTime());
        Assert.Equal(past.AddDays(3), row.GetProperty("paymentDate").GetDateTime().ToUniversalTime());
        Assert.Equal(-100m, row.GetProperty("dueValue").GetDecimal());
        Assert.Equal(-118m, row.GetProperty("paidValue").GetDecimal());
    }

    [Fact]
    public async Task Renaming_one_leg_renames_the_pair_and_says_so()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, _) = await setupAsync(client);
        var savings = (await client.CallJsonAsync("save_wallet", new { id = 0, name = "Savings", baseCurrency = "BRL" }))
            .GetProperty("id").GetInt64();

        var pair = await client.CallJsonAsync("create_transfer", new
        {
            sourceWalletId = walletId,
            destinationWalletId = savings,
            description = "Dep",
            value = 500m,
            dueDate = past,
            paid = true,
        });
        var source = pair.GetProperty("source").GetProperty("id").GetInt64();
        var destination = pair.GetProperty("destination").GetProperty("id").GetInt64();

        var renamed = await client.CallJsonAsync("rename_transactions",
            new { rows = new[] { new { id = destination, description = "Deposit" } } });

        // One id was named and two rows were written, and the leg nobody asked for is named back
        Assert.Equal(1, renamed.GetProperty("requested").GetInt32());
        Assert.Equal(2, renamed.GetProperty("written").GetInt32());
        Assert.Equal(source, renamed.GetProperty("rows").EnumerateArray().Single().GetProperty("siblingId").GetInt64());

        var both = await client.CallJsonAsync("get_transfer", new { id = source });
        Assert.Equal("◀ Deposit", both.GetProperty("source").GetProperty("text").GetString());
        Assert.Equal("▶ Deposit", both.GetProperty("destination").GetProperty("text").GetString());
        // The pair still moves the same money, in the same direction
        Assert.Equal(-500m, both.GetProperty("source").GetProperty("value").GetDecimal());
        Assert.Equal(500m, both.GetProperty("destination").GetProperty("value").GetDecimal());

        // Both legs with the same text is one write, not two
        var again = await client.CallJsonAsync("rename_transactions", new
        {
            rows = new[]
            {
                new { id = source, description = "Savings deposit" },
                new { id = destination, description = "Savings deposit" },
            },
        });
        Assert.Equal(1, again.GetProperty("requested").GetInt32());
        Assert.Equal(2, again.GetProperty("written").GetInt32());

        // Two texts for one pair is refused, and nothing is written
        var message = await client.CallExpectingErrorAsync("rename_transactions", new
        {
            rows = new[]
            {
                new { id = source, description = "Out" },
                new { id = destination, description = "In" },
            },
        });
        Assert.Contains("two different texts", message);
        Assert.Equal("Savings deposit",
            (await client.CallJsonAsync("get_transaction", new { id = source })).GetProperty("description").GetString());
    }

    [Fact]
    public async Task A_series_relabels_itself_from_each_rows_own_date()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, _) = await setupAsync(client);
        var card = (await client.CallJsonAsync("save_wallet", new { id = 0, name = "Card", baseCurrency = "BRL" }))
            .GetProperty("id").GetInt64();

        var series = await client.CallJsonAsync("create_transfer_series", new
        {
            sourceWalletId = walletId,
            destinationWalletId = card,
            description = "Forecast",
            firstDueDate = past,
            months = 3,
            transferValue = 2000m,
        });

        // Sent out of order and by whichever leg: the counter still follows the calendar
        var ids = series.GetProperty("pairs").EnumerateArray()
                        .Select(o => o.GetProperty("destinationId").GetInt64())
                        .Reverse()
                        .ToArray();

        var relabelled = await client.CallJsonAsync("relabel_series", new
        {
            ids,
            description = "Card forecast",
            label = "Numbered",
        });

        Assert.Equal(3, relabelled.GetProperty("requested").GetInt32());
        Assert.Equal(6, relabelled.GetProperty("written").GetInt32());
        Assert.Equal(["Card forecast (1/3)", "Card forecast (2/3)", "Card forecast (3/3)"],
                     relabelled.GetProperty("rows").EnumerateArray()
                               .Select(o => o.GetProperty("description").GetString()!)
                               .ToArray());

        var texts = await client.CallJsonAsync("get_transactions", new
        {
            ids = series.GetProperty("pairs").EnumerateArray().Select(o => o.GetProperty("sourceId").GetInt64()).ToArray(),
            fields = new[] { "Description" },
        });
        Assert.Equal(["Card forecast (1/3)", "Card forecast (2/3)", "Card forecast (3/3)"],
                     texts.GetProperty("rows").EnumerateArray()
                          .Select(o => o.GetProperty("description").GetString()!)
                          .ToArray());
    }

    private static async Task<(long walletId, long expenseId)> setupAsync(McpClient client)
    {
        var wallet = await client.CallJsonAsync("save_wallet", new { id = 0, name = "Checking", baseCurrency = "BRL" });
        var expense = await client.CallJsonAsync("save_category", new { id = 0, name = "Housing", isExpense = true });

        return (wallet.GetProperty("id").GetInt64(), expense.GetProperty("id").GetInt64());
    }
}
