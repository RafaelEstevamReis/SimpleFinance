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
        The first screen in one call: every wallet with its committed balance (every paid row,
        whatever its date — on a credit card this is the whole debt) and its projected balance at
        the end of the window, plus the two piles that need a decision. 'overdue' is unpaid and past
        due and is in NO balance here: the projection assumes those did not happen, so show that
        pile beside the numbers and never add it into them. 'upcoming' is what falls due inside the
        window, which is exactly what the projection does count. Totals are per currency, because
        nothing converts anything.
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

        var unpaid = manager.GetTransactions(Manager.SearchTransactionsDate.DueDate, beginning, until)
                            .Where(o => o.Status == Tables.Transac.PaymentStatus.Unpaid)
                            .ToArray();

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
        One wallet over a window, oldest first, with the balance after every row. The opening figure
        is the real balance the wallet carried into the window, which is what makes the running
        figure a Balance — a running total seeded at zero is only a Net, and a Net presented as a
        balance is wrong. Rows are placed by their effective date (paid rows by payment date, the
        rest by due date), so this is the timeline view. Reversed rows are listed for the record
        with 'counted' false: they move no balance. Send UTC dates.
        """)]
    public WalletStatementResult GetWalletStatement(ClaimsPrincipal? user, long walletId, DateTime start, DateTime end)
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
                Transaction = TransactionResponse.From(row),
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
        Twelve columns per category, built to be useful in March and not only in December: it counts
        what was paid AND what is still ahead unpaid, and leaves out what is overdue — a due date
        that passed with no money moving is treated as an event that did not happen. Transfers are
        out too (moving money between your own wallets is not spending), and so are reversed rows.
        Every line carries its currency and a category whose rows sit on two currencies appears
        twice: nothing is converted and no column mixes them.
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

    [McpServerTool(Name = "get_card_invoice", Title = "What a card charged in a closing window", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Everything a card wallet actually charged between two dates, and the amount that settles it.
        The window is the one the invoice COVERS — its closing window, not its due date — and only
        rows whose payment date falls in it are counted, which on a correctly fed card is every
        purchase of that period, future installments included only when their own month arrives.
        Settle it with an internal transfer of 'transferValue' from the paying wallet to the card,
        with NO category on either leg: the expense was already categorised at purchase, so a
        categorised payment counts the same money twice. Send UTC dates.
        """)]
    public CardInvoiceResult GetCardInvoice(ClaimsPrincipal? user, long walletId, DateTime start, DateTime end)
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
            Rows = [.. rows.Take(maxRows).Select(TransactionResponse.From)],
            Note = rows.Length > maxRows
                ? $"{rows.Length} rows are in the window and only the first {maxRows} are listed; the totals cover all of them"
                : null,
        };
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
