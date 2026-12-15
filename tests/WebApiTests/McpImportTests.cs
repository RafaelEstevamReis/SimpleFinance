namespace Simple.Finance.WebApi.Tests;

using ModelContextProtocol.Client;
using Simple.Finance.WebApi.Auth;
using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

/// <summary>
/// The import pipeline that reads, scans and writes on the server, the batch write that backs it,
/// and the one pile that counts a transfer wrong if nobody nets the pair
/// </summary>
[Collection(McpHostCollection.Name)]
public class McpImportTests(McpTestHost host)
{
    /// <summary>
    /// Three movements, one of them declaring DEBIT while carrying a positive amount — which is what
    /// some banks emit and what the import has to report instead of flipping
    /// </summary>
    private const string ofx = """
        <OFX><BANKMSGSRSV1><STMTTRNRS><STMTRS><BANKTRANLIST>
          <STMTTRN><TRNTYPE>DEBIT</TRNTYPE><DTPOSTED>20260510</DTPOSTED><TRNAMT>-120.00</TRNAMT><FITID>FIT-1</FITID><NAME>Market</NAME></STMTTRN>
          <STMTTRN><TRNTYPE>CREDIT</TRNTYPE><DTPOSTED>20260511</DTPOSTED><TRNAMT>1500.00</TRNAMT><FITID>FIT-2</FITID><NAME>Salary</NAME></STMTTRN>
          <STMTTRN><TRNTYPE>DEBIT</TRNTYPE><DTPOSTED>20260512</DTPOSTED><TRNAMT>214.52</TRNAMT><FITID>FIT-3</FITID><NAME>Power bill</NAME></STMTTRN>
        </BANKTRANLIST></STMTRS></STMTTRNRS></BANKMSGSRSV1></OFX>
        """;

    [Fact]
    public async Task A_statement_is_staged_on_the_server_and_committed_without_being_sent_again()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, incomeId) = await setupAsync(client);

        var staged = await client.CallJsonAsync("import_statement", new
        {
            format = "Ofx",
            contentBase64 = base64Of(ofx),
            walletId,
            defaultIncomeCategoryId = incomeId,
            defaultExpenseCategoryId = expenseId,
        });

        Assert.Equal(3, staged.GetProperty("parsed").GetInt32());
        Assert.Equal(3, staged.GetProperty("new").GetInt32());
        Assert.Equal(0, staged.GetProperty("saved").GetInt32());

        // The file does not travel twice: the handle is what writes it
        var stagingId = staged.GetProperty("stagingId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(stagingId));

        var committed = await client.CallJsonAsync("commit_import", new { stagingId, skipIndexes = new[] { 2 } });

        Assert.Equal(2, committed.GetProperty("saved").GetInt32());
        Assert.Equal(1, committed.GetProperty("skipped").GetInt32());
        Assert.Equal("Skipped", committed.GetProperty("rows").EnumerateArray().ElementAt(2).GetProperty("verdict").GetString());
        Assert.All(committed.GetProperty("rows").EnumerateArray().Where(o => o.GetProperty("verdict").GetString() == "New"),
                   row => Assert.True(row.GetProperty("transactionId").GetInt64() > 0));

        // Spent: the same handle cannot write the batch a second time
        var spent = await client.CallExpectingErrorAsync("commit_import", new { stagingId });
        Assert.Contains("Nothing staged", spent);

        var stored = await client.CallJsonAsync("search_transactions", new
        {
            dateType = "EffectiveDate",
            start = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc),
            end = new DateTime(2026, 5, 31, 0, 0, 0, DateTimeKind.Utc),
        });

        Assert.Equal(2, stored.GetProperty("matched").GetInt32());
        Assert.All(stored.GetProperty("rows").EnumerateArray(), row => Assert.StartsWith("[Pd] ", row.GetProperty("text").GetString()));
    }

    [Fact]
    public async Task A_second_pass_of_the_same_file_writes_nothing()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, incomeId) = await setupAsync(client);

        var request = new
        {
            format = "Ofx",
            contentBase64 = base64Of(ofx),
            walletId,
            defaultIncomeCategoryId = incomeId,
            defaultExpenseCategoryId = expenseId,
            commit = true,
        };

        var first = await client.CallJsonAsync("import_statement", request);
        var second = await client.CallJsonAsync("import_statement", request);

        Assert.Equal(3, first.GetProperty("saved").GetInt32());
        Assert.Null(first.GetProperty("stagingId").GetString());

        Assert.Equal(3, second.GetProperty("stored").GetInt32());
        Assert.Equal(0, second.GetProperty("saved").GetInt32());
        Assert.All(second.GetProperty("rows").EnumerateArray(),
                   row => Assert.Equal("externalIdentifier", row.GetProperty("matchedBy").GetString()));
    }

    [Fact]
    public async Task A_row_whose_declared_type_fights_its_sign_is_reported_and_not_flipped()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, incomeId) = await setupAsync(client);

        var staged = await client.CallJsonAsync("import_statement", new
        {
            format = "Ofx",
            contentBase64 = base64Of(ofx),
            walletId,
            defaultIncomeCategoryId = incomeId,
            defaultExpenseCategoryId = expenseId,
        });

        var warnings = staged.GetProperty("warnings").EnumerateArray().Select(o => o.GetString()).ToArray();
        var power = staged.GetProperty("rows").EnumerateArray().Single(o => o.GetProperty("text").GetString() !.StartsWith("Power bill"));

        // The bank said DEBIT and signed it positive: the sign wins, so the row landed on the income
        // side — and the caller is told, because only it can know which one is the truth
        Assert.Equal(214.52m, power.GetProperty("value").GetDecimal());
        Assert.Single(warnings);
        Assert.Contains("Power bill", warnings[0]);
    }

    [Fact]
    public async Task A_MT940_line_is_described_by_the_text_a_human_reads()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, incomeId) = await setupAsync(client);

        var mt940 = string.Join("\r\n",
            ":20:STATEMENT",
            ":25:12345678",
            ":28C:1/1",
            ":60F:C260510BRL0,00",
            ":61:2605100510D120,00NTRFNONREF//REF1",
            ":86:PAYMENT TO SUPPLIER INVOICE 4411",
            ":62F:C260510BRL120,00");

        var staged = await client.CallJsonAsync("import_statement", new
        {
            format = "Mt940",
            contentBase64 = base64Of(mt940),
            walletId,
            defaultIncomeCategoryId = incomeId,
            defaultExpenseCategoryId = expenseId,
        });

        var row = staged.GetProperty("rows").EnumerateArray().Single();

        // ':61:' only carries a 16-character reference; ':86:' is the description worth storing
        Assert.Equal("PAYMENT TO SUPPLIER INVOICE 4411", row.GetProperty("text").GetString());
        Assert.Equal(-120m, row.GetProperty("value").GetDecimal());
        Assert.Contains(staged.GetProperty("warnings").EnumerateArray(),
                        o => o.GetString() !.Contains("no transaction id"));
    }

    [Fact]
    public async Task A_batch_of_rows_is_written_in_one_call()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, incomeId) = await setupAsync(client);
        var date = new DateTime(2026, 7, 3, 0, 0, 0, DateTimeKind.Utc);

        var written = await client.CallJsonAsync("save_transactions", new
        {
            rows = new object[]
            {
                new { id = 0, walletId, categoryId = expenseId, description = "Market", dueDate = date, dueValue = 80m },
                new { id = 0, walletId, categoryId = incomeId, description = "Refund", dueDate = date, dueValue = 20m },
            },
        });

        var rows = written.GetProperty("rows").EnumerateArray().ToArray();

        Assert.Equal(2, written.GetProperty("updated").GetInt32());
        Assert.Equal([-80m, 20m], rows.Select(o => o.GetProperty("value").GetDecimal()).ToArray());
        Assert.All(rows, row => Assert.True(row.GetProperty("id").GetInt64() > 0));

        // An existing id replaces that row, in the same batch shape
        var again = await client.CallJsonAsync("save_transactions", new
        {
            rows = new object[]
            {
                new
                {
                    id = rows[0].GetProperty("id").GetInt64(),
                    walletId,
                    categoryId = expenseId,
                    description = "Market (fixed)",
                    dueDate = date,
                    dueValue = 95m,
                },
            },
        });

        Assert.Equal("Market (fixed)", again.GetProperty("rows").EnumerateArray().Single().GetProperty("text").GetString());
        Assert.Equal(-95m, again.GetProperty("rows").EnumerateArray().Single().GetProperty("value").GetDecimal());
    }

    [Fact]
    public async Task A_card_invoice_waiting_to_be_paid_counts_once_on_the_overview()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);
        var cardId = (await client.CallJsonAsync("save_wallet", new { id = 0, name = "Card", baseCurrency = "BRL" }))
            .GetProperty("id").GetInt64();

        var due = DateTime.UtcNow.Date.AddDays(7);
        await client.CallJsonAsync("create_transfer", new
        {
            sourceWalletId = walletId,
            destinationWalletId = cardId,
            value = 1641.42m,
            dueDate = due,
            description = "Card invoice Dec",
            paid = false,
        });
        await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Water",
            dueDate = due,
            dueValue = 90m,
        });

        var upcoming = (await client.CallJsonAsync("get_overview", new { aheadDays = 30 })).GetProperty("upcoming");
        var total = upcoming.GetProperty("totals").EnumerateArray().Single();

        // Both legs are pending and both are real, but summed across wallets they would net to zero
        // and announce two bills worth nothing: the leg that arrives is dropped, the one that is
        // paid stays, next to the ordinary bill
        Assert.Equal(2, upcoming.GetProperty("count").GetInt32());
        Assert.Equal(-1731.42m, total.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task A_row_typed_positive_is_recognised_as_one_the_wallet_already_holds()
    {
        await using var client = await host.ConnectAsync(host.NewAccount());
        var (walletId, expenseId, _) = await setupAsync(client);
        var posted = new DateTime(2026, 9, 14, 0, 0, 0, DateTimeKind.Utc);

        await client.CallJsonAsync("save_transaction", new
        {
            id = 0,
            walletId,
            categoryId = expenseId,
            description = "Mercado da semana",
            dueDate = posted,
            paymentDate = posted,
            dueValue = 388.45m,
            paidValue = 388.45m,
            status = "Paid",
        });

        // Values are sent positive and the category decides the sign, here as everywhere else: a
        // scan over what was sent would compare +388.45 against the stored -388.45 and miss it
        var scan = await client.CallJsonAsync("find_duplicates", new
        {
            walletId,
            rows = new[]
            {
                new
                {
                    walletId,
                    categoryId = expenseId,
                    description = "Mercado da semana",
                    dueDate = posted,
                    paymentDate = posted,
                    dueValue = 388.45m,
                    paidValue = 388.45m,
                    status = "Paid",
                },
            },
        });

        var row = scan.GetProperty("rows").EnumerateArray().Single();

        Assert.Equal("Stored", row.GetProperty("verdict").GetString());
        Assert.Equal("fingerprint", row.GetProperty("matchedBy").GetString());
        Assert.Equal(1, scan.GetProperty("storedCount").GetInt32());
    }

    [Fact]
    public async Task A_statement_uploaded_over_http_is_committed_by_its_handle()
    {
        var account = host.NewAccount();
        await using var client = await host.ConnectAsync(account);
        var (walletId, expenseId, incomeId) = await setupAsync(client);

        using var http = host.Http();
        http.DefaultRequestHeaders.Add(ApiKeyDefaults.HeaderName, account.ToString("D"));

        using var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(Encoding.UTF8.GetBytes(ofx)), "File", "statement.ofx" },
            { new StringContent(walletId.ToString()), "WalletId" },
            { new StringContent(incomeId.ToString()), "DefaultIncomeCategoryId" },
            { new StringContent(expenseId.ToString()), "DefaultExpenseCategoryId" },
        };

        var response = await http.PostAsync("/api/import/ofx/staged", form, TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode}: {body}");

        var staged = JsonDocument.Parse(body).RootElement;
        Assert.Equal(3, staged.GetProperty("parsed").GetInt32());
        Assert.Equal(3, staged.GetProperty("new").GetInt32());

        // The bytes never passed through a tool call, and the rows stay on the server until asked
        Assert.Equal(JsonValueKind.Null, staged.GetProperty("rows").ValueKind);
        Assert.Single(staged.GetProperty("warnings").EnumerateArray());

        var committed = await client.CallJsonAsync("commit_import", new
        {
            stagingId = staged.GetProperty("stagingId").GetString(),
        });

        Assert.Equal(3, committed.GetProperty("saved").GetInt32());

        var stored = await client.CallJsonAsync("search_transactions", new
        {
            dateType = "EffectiveDate",
            start = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc),
            end = new DateTime(2026, 5, 31, 0, 0, 0, DateTimeKind.Utc),
        });

        Assert.Equal(3, stored.GetProperty("matched").GetInt32());
    }

    private static string base64Of(string content) => Convert.ToBase64String(Encoding.UTF8.GetBytes(content));

    private static async Task<(long walletId, long expenseId, long incomeId)> setupAsync(McpClient client)
    {
        var wallet = await client.CallJsonAsync("save_wallet", new { id = 0, name = "Checking", baseCurrency = "BRL" });
        var expense = await client.CallJsonAsync("save_category", new { id = 0, name = "Living", isExpense = true });
        var income = await client.CallJsonAsync("save_category", new { id = 0, name = "Earnings", isExpense = false });

        return (wallet.GetProperty("id").GetInt64(), expense.GetProperty("id").GetInt64(), income.GetProperty("id").GetInt64());
    }
}
