namespace Simple.Finance.WebApi.Tests;

using ModelContextProtocol.Client;
using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

/// <summary>
/// What the tools answer: the rules of the library reaching the caller as a message, the dates
/// reaching it as UTC, and the totals this layer computes itself
/// </summary>
[Collection(McpHostCollection.Name)]
public class McpToolsTests(McpTestHost host)
{
    private static readonly DateTime past = new(2026, 3, 10, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task The_guide_is_indexed_and_read_one_section_at_a_time()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());

        var index = await readAsync(client, "finance://guide");

        // The index is cheap: the intro and where each section lives, not the whole document
        Assert.Contains("finance://guide/debit-and-credit-card", index);
        Assert.DoesNotContain("Never quote the cleared balance", index);

        // It is the project's own AGENTS.md, embedded: a missing resource would only show up here
        var card = await readAsync(client, "finance://guide/debit-and-credit-card");
        Assert.StartsWith("## Debit and credit card", card);
        Assert.Contains("its own wallet", card);
        Assert.DoesNotContain("## Invoices", card);
    }

    [Fact]
    public async Task An_unknown_guide_section_says_where_the_list_is()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());

        var failure = await Assert.ThrowsAsync<ModelContextProtocol.McpProtocolException>(
            () => readAsync(client, "finance://guide/credit-cards"));

        Assert.Contains("finance://guide", failure.Message);
    }

    private static async Task<string> readAsync(McpClient client, string uri)
    {
        var resource = await client.ReadResourceAsync(new Uri(uri), cancellationToken: TestContext.Current.CancellationToken);

        return string.Concat(resource.Contents.OfType<ModelContextProtocol.Protocol.TextResourceContents>().Select(o => o.Text));
    }

    [Fact]
    public async Task A_rejected_write_answers_the_librarys_own_message()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);

        var message = await client.CallExpectingErrorAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Nothing",
            dueDate = past,
            dueValue = 0m,
        });

        Assert.Contains("DueValue", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Dates_travel_as_explicit_utc()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);

        var created = await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Groceries",
            dueDate = past,
            dueValue = 150m,
        });

        var result = await client.CallToolAsync("get_transaction", new System.Collections.Generic.Dictionary<string, object?>
        {
            ["id"] = created.GetProperty("id").GetInt64(),
        }, cancellationToken: TestContext.Current.CancellationToken);

        // SQLite hands dates back as Unspecified: without the converters the 'Z' would be missing
        // and every window the agent reasons about would shift by the server's offset
        Assert.Contains("2026-03-10T00:00:00Z", McpToolExtensions.TextOf(result));
    }

    [Fact]
    public async Task A_search_comes_back_as_a_timeline_without_being_asked()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);

        foreach (var day in new[] { 20, 5, 12 })
        {
            await client.CallJsonAsync("save_transaction", new
            {
                id = 0,
                walletId,
                categoryId = expenseId,
                description = $"Bill {day}",
                dueDate = new DateTime(2026, 4, day, 0, 0, 0, DateTimeKind.Utc),
                dueValue = 10m * day,
            });
        }

        // No 'order' sent: the rows must still be a timeline, or a list an agent reads as one is
        // whatever the database happened to return
        var found = await client.CallJsonAsync("search_transactions", new
        {
            dateType = "DueDate",
            start = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc),
            end = new DateTime(2026, 4, 30, 0, 0, 0, DateTimeKind.Utc),
        });

        var dates = found.GetProperty("rows").EnumerateArray()
                         .Select(o => o.GetProperty("date").GetDateTime().ToUniversalTime().Day)
                         .ToArray();

        Assert.Equal([5, 12, 20], dates);
    }

    [Fact]
    public async Task A_single_read_answers_the_whole_record_and_not_a_line()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);

        var created = await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Rent",
            dueDate = past,
            dueValue = 800m,
        });

        var found = await client.CallJsonAsync("get_transaction", new { id = created.GetProperty("id").GetInt64() });

        // Lists answer lines; this one is the whole record. Nothing happened to it yet, so it has
        // one date and one value: the cash columns hold a copy of the plan and reporting them as
        // 'paid' would be a payment nobody made
        Assert.Equal("Rent", found.GetProperty("description").GetString());
        Assert.Equal("Unpaid", found.GetProperty("status").GetString());
        Assert.Equal(past, found.GetProperty("dueDate").GetDateTime().ToUniversalTime());
        Assert.Equal(-800m, found.GetProperty("dueValue").GetDecimal());
        Assert.False(found.TryGetProperty("paymentDate", out _));
        Assert.False(found.TryGetProperty("paidValue", out _));
        Assert.False(found.TryGetProperty("effectiveDate", out _));
        Assert.False(found.TryGetProperty("effectiveValue", out _));

        // The counterparty, the type and the audit stamps are what a line does not carry
        Assert.Equal("Simple", found.GetProperty("type").GetString());
        Assert.Equal(0, found.GetProperty("counterpartyId").GetInt64());
    }

    [Fact]
    public async Task The_date_and_the_value_fold_on_their_own()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);

        // Paid on the agreed day, at the agreed amount: one date, one value
        var onTime = await readAsync(client, await payAsync(client, walletId, expenseId, "Water", 100m));
        Assert.Equal(past, onTime.GetProperty("effectiveDate").GetDateTime().ToUniversalTime());
        Assert.Equal(-100m, onTime.GetProperty("effectiveValue").GetDecimal());
        Assert.False(onTime.TryGetProperty("dueDate", out _));
        Assert.False(onTime.TryGetProperty("paidValue", out _));

        // Paid on the agreed day, with interest: the date agreed and the value did not, and the
        // two axes are decided apart — this is the row that proves it
        var withInterest = await readAsync(client, (await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Power",
            dueDate = past,
            paymentDate = past,
            dueValue = 100m,
            paidValue = 112m,
            status = "Paid",
        })).GetProperty("id").GetInt64());

        Assert.Equal(past, withInterest.GetProperty("effectiveDate").GetDateTime().ToUniversalTime());
        Assert.False(withInterest.TryGetProperty("effectiveValue", out _));
        Assert.Equal(-100m, withInterest.GetProperty("dueValue").GetDecimal());
        Assert.Equal(-112m, withInterest.GetProperty("paidValue").GetDecimal());

        // Paid late at the agreed amount: the mirror case, folding the other axis
        var late = await readAsync(client, (await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Gas",
            dueDate = past,
            paymentDate = past.AddDays(4),
            dueValue = 90m,
            paidValue = 90m,
            status = "Paid",
        })).GetProperty("id").GetInt64());

        Assert.Equal(past, late.GetProperty("dueDate").GetDateTime().ToUniversalTime());
        Assert.Equal(past.AddDays(4), late.GetProperty("paymentDate").GetDateTime().ToUniversalTime());
        Assert.False(late.TryGetProperty("effectiveDate", out _));
        Assert.Equal(-90m, late.GetProperty("effectiveValue").GetDecimal());
    }

    [Fact]
    public async Task A_reversed_row_reads_as_a_movement_that_did_not_happen()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);
        var id = await payAsync(client, walletId, expenseId, "Wrong charge", 70m);

        await client.CallJsonAsync("reverse_transaction", new { id });
        var reversed = await readAsync(client, id);

        // It was paid once, and the reversal says it did not happen: no second date, no second value
        Assert.Equal("Reversed", reversed.GetProperty("status").GetString());
        Assert.Equal(past, reversed.GetProperty("dueDate").GetDateTime().ToUniversalTime());
        Assert.Equal(-70m, reversed.GetProperty("dueValue").GetDecimal());
        Assert.False(reversed.TryGetProperty("paymentDate", out _));
        Assert.False(reversed.TryGetProperty("effectiveValue", out _));
    }

    private static async Task<JsonElement> readAsync(McpClient client, long id)
        => await client.CallJsonAsync("get_transaction", new { id });

    [Fact]
    public async Task The_category_forces_the_sign_of_a_positive_value()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, incomeId) = await setupAsync(client);

        var expense = await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Groceries",
            dueDate = past,
            dueValue = 150m,
        });
        var income = await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = incomeId,
            description = "Salary",
            dueDate = past,
            dueValue = 1000m,
        });

        Assert.Equal(-150m, expense.GetProperty("value").GetDecimal());
        Assert.Equal(1000m, income.GetProperty("value").GetDecimal());
    }

    [Fact]
    public async Task Settling_on_the_due_date_keeps_the_expense_on_its_month()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);

        var bill = await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Rent",
            dueDate = past,
            dueValue = 800m,
        });

        var settled = await client.CallJsonAsync("settle_transaction", new
        {
            id = bill.GetProperty("id").GetInt64(),
            when = "OnDueDate",
        });

        Assert.Equal("[Pd] Rent", settled.GetProperty("text").GetString());
        Assert.Equal(past, settled.GetProperty("date").GetDateTime().ToUniversalTime());
        Assert.Equal(-800m, settled.GetProperty("value").GetDecimal());
    }

    [Fact]
    public async Task Settling_today_moves_the_cash_to_now()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);

        var bill = await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Water",
            dueDate = past,
            dueValue = 90m,
        });

        var settled = await client.CallJsonAsync("settle_transaction", new
        {
            id = bill.GetProperty("id").GetInt64(),
            when = "Today",
            paidValue = 95m,
        });

        Assert.True(settled.GetProperty("date").GetDateTime().ToUniversalTime() > past);
        Assert.Equal(-95m, settled.GetProperty("value").GetDecimal());

        // Cash moved today, the bill was due in March: the line shows the due date too, because the
        // effective date alone would hide which bill this is
        Assert.Equal(past, settled.GetProperty("dueDate").GetDateTime().ToUniversalTime());
    }

    [Fact]
    public async Task A_transfer_leg_cannot_be_written_as_a_transaction()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);
        var cardId = (await client.CallJsonAsync("save_wallet", new { id = 0, name = "Card", baseCurrency = "BRL" }))
            .GetProperty("id").GetInt64();

        var transfer = await client.CallJsonAsync("create_transfer", new
        {
            sourceWalletId = walletId,
            destinationWalletId = cardId,
            description = "Card invoice",
            value = 300m,
            dueDate = past,
        });
        var legId = transfer.GetProperty("source").GetProperty("id").GetInt64();

        var message = await client.CallExpectingErrorAsync("save_transaction", new
        {
            id = legId,
            walletId,
            categoryId = expenseId,
            description = "Card invoice",
            dueDate = past,
            dueValue = 300m,
        });

        Assert.Contains("update_transfer", message);
    }

    [Fact]
    public async Task Summaries_group_by_category_and_leave_out_what_is_not_spending()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, incomeId) = await setupAsync(client);
        var cardId = (await client.CallJsonAsync("save_wallet", new { id = 0, name = "Card", baseCurrency = "BRL" }))
            .GetProperty("id").GetInt64();

        await payAsync(client, walletId, expenseId, "Groceries 1", 150m);
        await payAsync(client, walletId, expenseId, "Groceries 2", 50m);
        await payAsync(client, walletId, incomeId, "Salary", 1000m);

        var reversed = await payAsync(client, walletId, expenseId, "Cancelled", 999m);
        await client.CallJsonAsync("save_transaction", new
        {
            id = reversed,
            walletId,
            categoryId = expenseId,
            description = "Cancelled",
            dueDate = past,
            dueValue = 999m,
            paidValue = 999m,
            paymentDate = past,
            status = "Reversed",
        });

        // A transfer is money moving between the person's own wallets, never spending
        await client.CallJsonAsync("create_transfer", new
        {
            sourceWalletId = walletId,
            destinationWalletId = cardId,
            description = "Card invoice",
            value = 300m,
            dueDate = past,
        });

        var summary = await client.CallJsonAsync("summarize_transactions", new
        {
            groupBy = "Category",
            start = past.AddDays(-1),
            end = past.AddDays(1),
        });

        var groups = summary.GetProperty("groups").EnumerateArray().ToArray();
        Assert.Equal(2, groups.Length);
        Assert.All(groups, group => Assert.Equal("BRL", group.GetProperty("currency").GetString()));

        var expenses = groups.Single(o => o.GetProperty("id").GetInt64() == expenseId);
        Assert.Equal(-200m, expenses.GetProperty("total").GetDecimal());
        Assert.Equal(2, expenses.GetProperty("count").GetInt32());

        var income = groups.Single(o => o.GetProperty("id").GetInt64() == incomeId);
        Assert.Equal(1000m, income.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task Overdue_rows_are_listed_apart_from_the_projection()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);

        await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Late bill",
            dueDate = past,
            dueValue = 120m,
        });
        await payAsync(client, walletId, expenseId, "Paid bill", 10m);

        var overdue = await client.CallJsonAsync("list_overdue");
        var rows = overdue.GetProperty("rows").EnumerateArray().ToArray();

        Assert.Single(rows);
        // No prefix at all is what an unpaid row looks like: the date is what makes it overdue
        Assert.Equal("Late bill", rows[0].GetProperty("text").GetString());

        // The projection ignores exactly those rows: only the paid one is in the balance
        var projected = await client.CallJsonAsync("get_balances", new { atDate = DateTime.UtcNow.AddDays(30) });
        var wallet = projected.EnumerateArray().Single(o => o.GetProperty("walletId").GetInt64() == walletId);

        Assert.Equal(-10m, wallet.GetProperty("balance").GetDecimal());
    }

    [Fact]
    public async Task An_invoice_moves_no_money_until_a_transaction_links_to_it()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);

        var invoice = await client.CallJsonAsync("save_invoice", new
        {
            id = 0,
            name = "Internet",
            totalValue = -100m,
            issueDate = past,
            dueDate = past,
            currency = "BRL",
        });
        var invoiceId = invoice.GetProperty("id").GetInt64();

        await client.CallJsonAsync("save_invoice_items", new
        {
            invoiceId,
            items = new[] { new { id = 0, name = "Plan", quantity = 1m, unitValue = 120m, discount = 20m } },
        });

        var beforeMoney = await client.CallJsonAsync("get_balances");
        Assert.Equal(0m, beforeMoney.EnumerateArray().Single(o => o.GetProperty("walletId").GetInt64() == walletId)
                                    .GetProperty("balance").GetDecimal());

        await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Internet",
            dueDate = past,
            paymentDate = past,
            dueValue = 100m,
            paidValue = 100m,
            status = "Paid",
            invoiceId,
        });

        var detail = await client.CallJsonAsync("get_invoice", new { id = invoiceId });

        // The line total is computed and signed by the document: 1 * 120 - 20, payable
        Assert.Equal(-100m, detail.GetProperty("itemsTotal").GetDecimal());
        Assert.Equal(-100m, detail.GetProperty("transactionsTotal").GetDecimal());
        Assert.Single(detail.GetProperty("transactions").EnumerateArray());
    }

    [Fact]
    public async Task Several_rows_answer_by_id_with_only_the_fields_asked_for()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);
        var bread = await payAsync(client, walletId, expenseId, "Bread", 10m);
        var milk = await payAsync(client, walletId, expenseId, "Milk", 20m);

        var answer = await client.CallJsonAsync("get_transactions", new { ids = new[] { milk, bread, 99999L } });

        Assert.Equal(2, answer.GetProperty("found").GetInt32());
        Assert.Equal([99999L], answer.GetProperty("missing").EnumerateArray().Select(o => o.GetInt64()).ToArray());

        // The order asked for is the order answered, and 'description' is the stored text with no prefix
        var rows = answer.GetProperty("rows").EnumerateArray().ToArray();
        Assert.Equal(milk, rows[0].GetProperty("id").GetInt64());
        Assert.Equal("Milk", rows[0].GetProperty("description").GetString());
        Assert.Equal("Paid", rows[0].GetProperty("status").GetString());
        // Whatever was not asked for is absent from the JSON, not null: that is the whole point
        Assert.False(rows[0].TryGetProperty("walletId", out _));
        Assert.False(rows[0].TryGetProperty("dueValue", out _));

        var narrow = await client.CallJsonAsync("get_transactions", new { ids = new[] { bread }, fields = new[] { "Text", "Due" } });
        var row = narrow.GetProperty("rows").EnumerateArray().Single();
        Assert.Equal("[Pd] Bread", row.GetProperty("text").GetString());
        Assert.Equal(-10m, row.GetProperty("dueValue").GetDecimal());
        Assert.False(row.TryGetProperty("description", out _));
        Assert.False(row.TryGetProperty("value", out _));
    }

    [Fact]
    public async Task A_row_that_was_not_paid_reports_no_cash()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);

        var id = (await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Insurance",
            dueDate = past,
            dueValue = 300m,
        })).GetProperty("id").GetInt64();

        var row = (await client.CallJsonAsync("get_transactions", new { ids = new[] { id }, fields = new[] { "Due", "Paid" } }))
            .GetProperty("rows").EnumerateArray().Single();

        // The group was asked for and it answers nothing, because there is nothing: the columns
        // behind it hold a copy of the due pair
        Assert.Equal(-300m, row.GetProperty("dueValue").GetDecimal());
        Assert.False(row.TryGetProperty("paymentDate", out _));
        Assert.False(row.TryGetProperty("paidValue", out _));
    }

    [Fact]
    public async Task Accented_text_travels_as_itself_and_not_as_escapes()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);
        var id = await payAsync(client, walletId, expenseId, "Pão de Queijo", 12m);

        var raw = await client.CallTextAsync("get_transactions", new { ids = new[] { id }, fields = new[] { "Description" } });

        // Portuguese pays six bytes per accent when the encoder escapes non-ASCII, on every answer
        Assert.Contains("Pão de Queijo", raw);
        Assert.DoesNotContain("\\u00", raw);
    }

    [Fact]
    public async Task Every_parameter_a_client_cannot_type_documents_itself()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());

        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Dates are marshalled by UtcDateTimeConverter, and the schema exporter cannot describe a
        // custom converter: those parameters reach the client with no 'type' at all. A client
        // renders its usage from this schema, so a typeless parameter with no description either
        // is invisible or has nothing to show — and a required one then surfaces only as a refused
        // call, which is exactly how the missing 'dueDate' of update_transfer was discovered
        var typeless = tools.SelectMany(tool => tool.JsonSchema.TryGetProperty("properties", out var properties)
                                                    ? properties.EnumerateObject().Select(property => (tool: tool.Name, property))
                                                    : [])
                            .Where(o => !o.property.Value.TryGetProperty("type", out _)
                                     && !o.property.Value.TryGetProperty("enum", out _))
                            .ToArray();

        // Windows, due dates and payment dates: the surface is full of them, so an empty list here
        // would mean the schema was not read at all and the assertion below proved nothing
        Assert.NotEmpty(typeless);

        var undocumented = typeless.Where(o => !o.property.Value.TryGetProperty("description", out var text)
                                            || string.IsNullOrWhiteSpace(text.GetString()))
                                   .Select(o => $"{o.tool}.{o.property.Name}")
                                   .ToArray();

        Assert.Empty(undocumented);
    }

    private static async Task<(long walletId, long expenseId, long incomeId)> setupAsync(McpClient client)
    {
        var wallet = await client.CallJsonAsync("save_wallet", new { id = 0, name = "Checking", baseCurrency = "BRL" });
        var expense = await client.CallJsonAsync("save_category", new { id = 0, name = "Groceries", isExpense = true });
        var income = await client.CallJsonAsync("save_category", new { id = 0, name = "Salary", isExpense = false });

        return (wallet.GetProperty("id").GetInt64(),
                expense.GetProperty("id").GetInt64(),
                income.GetProperty("id").GetInt64());
    }

    private static async Task<long> payAsync(McpClient client, long walletId, long categoryId, string description, decimal value)
    {
        var row = await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId,
            description,
            dueDate = past,
            paymentDate = past,
            dueValue = value,
            paidValue = value,
            status = "Paid",
        });

        return row.GetProperty("id").GetInt64();
    }
}
