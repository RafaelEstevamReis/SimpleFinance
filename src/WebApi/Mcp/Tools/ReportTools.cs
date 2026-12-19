namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// The readings a person actually asks for: where the money is, how a month went, how a year went
/// and what a card is about to cost. Each one composes several library calls and sums them here,
/// so a year of rows never travels just to be added up
/// </summary>
[McpServerToolType]
public class ReportTools(ManagerCache managers, AccountWriteLock locks) : AccountToolsBase(managers, locks)
{
    /// <summary>
    /// Most rows a statement or a card window answers with. Past it the figures still describe the
    /// whole window, but the lines are cut
    /// </summary>
    private const int maxRows = 300;

    /// <summary>
    /// Far enough back that no real due date precedes it
    /// </summary>
    private static readonly DateTime beginning = new(1900, 1, 1);

    [McpServerTool(Name = "get_overview", Title = "Where the money is right now", ReadOnly = true, OpenWorld = false)]
    [Description("""
        The first screen in one call: committed and projected balance per wallet, plus the two piles
        that need a decision. 'overdue' is in NO balance here — the projection assumes those did not
        happen — so show it beside the numbers, never added. Totals are per currency.
        """)]
    public OverviewResult GetOverview(ClaimsPrincipal? user,
        [Description("How far ahead to project, in days")] int aheadDays = 30)
    {
        if (aheadDays < 0) throw new ArgumentException("'aheadDays' must not be negative");

        var manager = Read(user);
        var now = DateTime.UtcNow;
        var until = now.AddDays(aheadDays);

        var wallets = manager.GetWallets().ToArray();
        var currencyOf = wallets.ToDictionary(o => o.Id, o => o.BaseCurrency);
        var committed = manager.GetWalletsBalance().ToDictionary(o => o.WalletId, o => o.Balance);
        var projected = manager.GetWalletsBalance(until).ToDictionary(o => o.WalletId, o => o.Balance);

        var unpaid = netPairs(manager.GetTransactions(Manager.SearchTransactionsDate.DueDate, beginning, until)
                                     .Where(o => o.Status == Tables.Transac.PaymentStatus.Unpaid)
                                     .ToArray());

        return new OverviewResult
        {
            Now = now,
            Until = until,
            Wallets = [.. wallets.Select(wallet => new OverviewWallet
            {
                WalletId = wallet.Id,
                Name = wallet.Name,
                Currency = wallet.BaseCurrency,
                IsDeleted = wallet.IsDeleted,
                CommittedBalance = committed.GetValueOrDefault(wallet.Id, 0m),
                ProjectedBalance = projected.GetValueOrDefault(wallet.Id, 0m),
            })],
            Overdue = bucketOf(unpaid.Where(o => o.DueDate < now), currencyOf),
            Upcoming = bucketOf(unpaid.Where(o => o.DueDate >= now), currencyOf),
        };
    }

    [McpServerTool(Name = "get_wallet_statement", Title = "A wallet's statement with a running balance", ReadOnly = true, OpenWorld = false)]
    [Description("""
        One wallet over a window, oldest first, with the balance after each row and opened with the real
        balance carried in — that is what makes it a Balance and not a Net. Reversed rows are listed
        with 'counted' false. Unpaid rows, overdue included, DO move this running figure, so its closing
        balance may disagree with get_balances: a ledger counts what a projection ignores, by design.
        UTC.
        """)]
    public WalletStatementResult GetWalletStatement(ClaimsPrincipal? user,
        long walletId,
        [Description("First day of the window, UTC, included")] DateTime start,
        [Description("Last day of the window, UTC, included")] DateTime end)
    {
        var manager = Read(user);
        var wallet = manager.GetWallets().FirstOrDefault(o => o.Id == walletId)
            ?? throw new InvalidOperationException($"Invalid Wallet Id: {walletId}");

        // Seeded with the projection at the start of the window: for a window that already passed
        // that is exactly what was settled before it
        var opening = manager.GetWalletsBalance(start).FirstOrDefault(o => o.WalletId == walletId)?.Balance ?? 0m;

        var rows = manager.GetTransactionsBy(walletId, null, null, Manager.SearchTransactionsDate.EffectiveDate, start, end)
                          .OrderBy(o => o.EffectiveDate)
                          .ThenBy(o => o.Id)
                          .ToArray();

        var running = opening;
        var lines = new List<StatementRow>(Math.Min(rows.Length, maxRows));
        foreach (var row in rows.Take(maxRows))
        {
            var counted = row.Status != Tables.Transac.PaymentStatus.Reversed;
            if (counted) running += row.EffectiveValue;

            lines.Add(new StatementRow
            {
                Transaction = TransactionLine.From(row),
                RunningBalance = running,
                Counted = counted,
            });
        }

        return new WalletStatementResult
        {
            WalletId = wallet.Id,
            Name = wallet.Name,
            Currency = wallet.BaseCurrency,
            Start = start,
            End = end,
            OpeningBalance = opening,
            ClosingBalance = running,
            Matched = rows.Length,
            Truncated = rows.Length > maxRows,
            Note = rows.Length > maxRows
                ? $"{rows.Length} rows are in the window and only the first {maxRows} are here, so the closing balance is the one of the last row that travelled. Ask for a shorter window"
                : null,
            Rows = [.. lines],
        };
    }

    [McpServerTool(Name = "get_category_matrix", Title = "Category by month over a year", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Category by month over a year: counts what was paid AND what is still ahead unpaid, drops
        overdue unpaid, transfer legs and reversed rows. One line per category and currency, since
        nothing is converted.
        """)]
    public CategoryMatrixResult GetCategoryMatrix(ClaimsPrincipal? user,
        int year,
        [Description("Omit for every wallet")] long? walletId = null)
    {
        var manager = Read(user);
        var now = DateTime.UtcNow;
        var start = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = start.AddYears(1).AddTicks(-1);

        var wallets = manager.GetWallets().ToDictionary(o => o.Id);
        var categories = manager.GetCategories().ToDictionary(o => o.Id);

        var rows = manager.GetTransactionsBy(walletId, null, null, Manager.SearchTransactionsDate.EffectiveDate, start, end)
                          .Where(o => o.Type != Tables.Transac.TransactionType.WalletTransfer)
                          .Where(o => o.Status != Tables.Transac.PaymentStatus.Reversed)
                          // Paid is history; unpaid only counts while it is still ahead
                          .Where(o => o.Status == Tables.Transac.PaymentStatus.Paid || o.DueDate > now)
                          .ToArray();

        var lines = rows.GroupBy(row => (row.CategoryId, currency: currencyOf(wallets, row)))
                        .Select(group =>
                        {
                            var months = new decimal[12];
                            foreach (var row in group) months[row.EffectiveDate.Month - 1] += row.EffectiveValue;

                            return new CategoryMatrixRow
                            {
                                CategoryId = group.Key.CategoryId,
                                Name = categories.TryGetValue(group.Key.CategoryId, out var category) ? category.Name : "(no category)",
                                IsExpense = category?.IsExpense ?? false,
                                Currency = group.Key.currency,
                                Months = months,
                                Total = months.Sum(),
                            };
                        })
                        .OrderBy(o => o.Currency)
                        .ThenByDescending(o => Math.Abs(o.Total))
                        .ToArray();

        var totals = lines.GroupBy(o => o.Currency)
                          .Select(group =>
                          {
                              var months = new decimal[12];
                              foreach (var line in group)
                              {
                                  for (var month = 0; month < 12; month++) months[month] += line.Months[month];
                              }

                              return new CategoryMatrixTotals { Currency = group.Key, Months = months, Total = months.Sum() };
                          })
                          .OrderBy(o => o.Currency);

        return new CategoryMatrixResult
        {
            Year = year,
            WalletId = walletId ?? 0,
            Excluded = "transfer legs, reversed rows and overdue unpaid rows",
            Rows = lines,
            Totals = [.. totals],
        };
    }

    [McpServerTool(Name = "get_wallet_flow", Title = "Gross movement of a wallet", ReadOnly = true, OpenWorld = false)]
    [Description("""
        What came IN and what went OUT of one wallet in a window, counted apart and never compensated:
        100 in and 50 out answers 100 and 50, not 50. The tax figure. Only rows that were actually paid
        count, on their payment date, at the amount that moved, and the direction is the sign of that
        amount. Plain movements and transfer legs are separated; the institution reports the sum of the
        two. All four figures are positive magnitudes, in the wallet's currency. UTC.
        """)]
    public WalletFlowResult GetWalletFlow(ClaimsPrincipal? user,
        [Description("The wallet to measure")] long walletId,
        [Description("First day of the window, UTC, included")] DateTime start,
        [Description("Last day of the window, UTC, included")] DateTime end)
    {
        var manager = Read(user);
        if (!manager.GetWallets().Any(o => o.Id == walletId)) throw new InvalidOperationException($"Invalid Wallet Id: {walletId}");

        // The cash cut is the library's: PaymentDate carries 'AND Status = Paid' in its own SQL,
        // so an unpaid row never shows up and a reversed one — which did not happen — is gone too
        var rows = manager.GetTransactionsBy(walletId, null, null, Manager.SearchTransactionsDate.PaymentDate, start, end);

        var flow = new WalletFlowResult();
        foreach (var row in rows)
        {
            var transfer = row.Type == Tables.Transac.TransactionType.WalletTransfer;
            // The direction is the sign of what moved, never the category: a transfer leg carries no
            // category at all on an internal move, and it is the half of the movement a statement
            // reports just like any other credit or debit
            if (row.PaidValue > 0)
            {
                if (transfer) flow.TransferInflow += row.PaidValue;
                else flow.SimpleInflow += row.PaidValue;
            }
            else if (row.PaidValue < 0)
            {
                if (transfer) flow.TransferOutflow -= row.PaidValue;
                else flow.SimpleOutflow -= row.PaidValue;
            }
        }

        return flow;
    }

    [McpServerTool(Name = "get_card_invoice", Title = "What a card charged in a closing window", ReadOnly = true, OpenWorld = false)]
    [Description("""
        What a card charged between two dates — the window the invoice COVERS, not its due date — and
        'transferValue', the amount that settles it. Pay it with a transfer carrying NO category on
        either leg. UTC.
        """)]
    public CardInvoiceResult GetCardInvoice(ClaimsPrincipal? user,
        [Description("The card's own wallet")] long walletId,
        [Description("First day the invoice covers, UTC, included")] DateTime start,
        [Description("Last day the invoice covers, UTC, included")] DateTime end)
    {
        var manager = Read(user);
        var wallet = manager.GetWallets().FirstOrDefault(o => o.Id == walletId)
            ?? throw new InvalidOperationException($"Invalid Wallet Id: {walletId}");

        var rows = manager.GetTransactionsBy(walletId, null, null, Manager.SearchTransactionsDate.PaymentDate, start, end)
                          .Where(o => o.Status == Tables.Transac.PaymentStatus.Paid)
                          .OrderByDescending(o => o.PaymentDate)
                          .ThenByDescending(o => o.Id)
                          .ToArray();

        var total = rows.Sum(o => o.PaidValue);

        return new CardInvoiceResult
        {
            WalletId = wallet.Id,
            Name = wallet.Name,
            Currency = wallet.BaseCurrency,
            Start = start,
            End = end,
            Total = total,
            TransferValue = Math.Abs(total),
            Count = rows.Length,
            Rows = [.. rows.Take(maxRows).Select(TransactionLine.From)],
            Note = rows.Length > maxRows
                ? $"{rows.Length} rows are in the window and only the first {maxRows} are listed; the totals cover all of them"
                : null,
        };
    }

    /// <summary>
    /// A card invoice waiting to be paid is a transfer, and a transfer is two rows: the money owed
    /// and the money arriving. Both are pending, both are real, and a per-wallet reading needs both —
    /// but a pile summed across wallets would net them to zero and announce two bills totalling
    /// nothing. So when a pile holds both legs of the same transfer, the inbound one is dropped and
    /// what is left is what will actually be paid. A leg whose other half is outside the pile stays
    /// </summary>
    private static Tables.Transac[] netPairs(Tables.Transac[] rows)
    {
        var ids = rows.Select(o => o.Id).ToHashSet();

        return [.. rows.Where(o => o.Type != Tables.Transac.TransactionType.WalletTransfer
                                || o.DueValue < 0
                                || !ids.Contains(o.TypeOtherId))];
    }

    /// <summary>
    /// A pile of unpaid rows summarized per currency, with the ends of its due range
    /// </summary>
    private static OverviewBucket bucketOf(IEnumerable<Tables.Transac> rows, Dictionary<long, string> currencyOf)
    {
        var pile = rows.ToArray();

        return new OverviewBucket
        {
            Count = pile.Length,
            Totals = [.. pile.GroupBy(o => currencyOf.GetValueOrDefault(o.WalletId, o.PaymentCurrency))
                             .Select(group => new CurrencyTotal
                             {
                                 Currency = group.Key,
                                 Total = group.Sum(o => o.DueValue),
                                 Count = group.Count(),
                             })
                             .OrderBy(o => o.Currency)],
            FirstDueDate = pile.Length == 0 ? null : pile.Min(o => o.DueDate),
            LastDueDate = pile.Length == 0 ? null : pile.Max(o => o.DueDate),
        };
    }

    /// <summary>
    /// The currency a row is expressed in, which is the wallet's and never the row's own field
    /// </summary>
    private static string currencyOf(Dictionary<long, Tables.Wallet> wallets, Tables.Transac row)
        => wallets.TryGetValue(row.WalletId, out var wallet) ? wallet.BaseCurrency : row.PaymentCurrency;
}
