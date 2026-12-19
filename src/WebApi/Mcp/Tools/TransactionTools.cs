namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// Transactions: the actual money movements, and the totals computed over them
/// </summary>
[McpServerToolType]
public class TransactionTools(ManagerCache managers, AccountWriteLock locks) : AccountToolsBase(managers, locks)
{
    /// <summary>
    /// Most rows a single search answers with. The HTTP API has no pagination on purpose, but a
    /// tool result is read into a context window, so a wide window is cut instead of flooding it
    /// </summary>
    private const int maxRows = 300;

    [McpServerTool(Name = "search_transactions", Title = "Search transactions", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Transactions on a window. 'dateType': DueDate is the bills view (any status), PaymentDate the
        cash view (paid only), EffectiveDate the timeline. The three ids compose with AND, and 0 selects
        the rows carrying none (categoryId 0 are the transfer legs). Rows come oldest first by the date
        'dateType' chose unless 'order' says otherwise. At most 300 rows; ask summarize_transactions
        for totals. UTC.
        """)]
    public TransactionSearchResult SearchTransactions(ClaimsPrincipal? user,
        Manager.SearchTransactionsDate dateType,
        [Description("First day of the window, UTC, included")] DateTime start,
        [Description("Last day of the window, UTC, included")] DateTime end,
        [Description("Omit for every wallet")] long? walletId = null,
        [Description("Omit for every category, 0 for the rows with none (transfer legs)")] long? categoryId = null,
        [Description("Omit for anyone, 0 for the rows with nobody on the other side")] long? counterpartyId = null,
        SearchOrder? order = null,
        int? limit = null)
    {
        var request = new TransactionSearchRequest
        {
            DateType = dateType,
            Start = start,
            End = end,
            WalletId = walletId,
            CategoryId = categoryId,
            CounterpartyId = counterpartyId,
            // A list read by an agent is read as a timeline: unordered rows would be whatever the
            // database happened to return, and a 'limit' over them would not even be reproducible
            Order = order ?? SearchOrder.Asc,
            Limit = limit,
        };
        var rejection = request.Rejection();
        if (rejection is not null) throw new InvalidOperationException(rejection);

        var manager = Read(user);
        var found = manager.GetTransactionsBy(walletId, categoryId, counterpartyId, dateType, start, end);

        return resultOf([.. request.Shape(found)]);
    }

    [McpServerTool(Name = "get_transaction", Title = "A single transaction", ReadOnly = true, OpenWorld = false)]
    [Description("""
        One transaction by id. The dates and the values are folded by what happened, each on its own:
        a row that has not happened (Unpaid, Reversed) carries only the due side; one that happened as
        agreed carries only the effective side; one that happened differently carries both. So a bill
        paid on time with interest answers 'effectiveDate' and 'dueValue' plus 'paidValue'.
        """)]
    public TransactionRecord GetTransaction(ClaimsPrincipal? user, long id)
        => TransactionRecord.From(find(Read(user), id));

    [McpServerTool(Name = "get_transactions", Title = "Several transactions by id", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Many rows by id, carrying ONLY the field groups you ask for — the cheap way to check what a
        batch of writes actually stored, instead of one get_transaction per row. 'fields' defaults to
        Description, Date, Value and Status; 'Description' is the text exactly as stored while 'Text'
        is the decorated line a search answers, so compare a write against 'description'. Unasked
        fields are absent from the JSON, not null. Ids that match nothing come back in 'missing'
        rather than failing the call. At most 300 ids, answered in the order sent.
        """)]
    public TransactionDetailResult GetTransactions(ClaimsPrincipal? user,
        [Description("Ids to read, at most 300. Duplicates are read once")] long[] ids,
        [Description("Field groups to include. Omit for Description, Date, Value and Status")] TransactionField[]? fields = null)
    {
        if (ids.Length == 0) throw new ArgumentException("'ids' must carry at least one transaction");
        if (ids.Length > maxRows) throw new ArgumentException($"'ids' carries {ids.Length} ids and at most {maxRows} are read at once");

        // A field asked for twice would write the same property twice; a field group is a set
        var wanted = fields is null || fields.Length == 0 ? TransactionDetail.Default : [.. fields.Distinct()];

        var manager = Read(user);
        var rows = new List<TransactionDetail>(ids.Length);
        var missing = new List<long>();

        foreach (var id in ids.Distinct())
        {
            var tx = manager.GetTransactionById(id);
            if (tx is null) missing.Add(id);
            else rows.Add(TransactionDetail.From(tx, wanted));
        }

        return new TransactionDetailResult
        {
            Found = rows.Count,
            Missing = [.. missing],
            Rows = [.. rows],
        };
    }

    [McpServerTool(Name = "list_overdue", Title = "What is overdue", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Unpaid rows whose due date has passed, newest first — exactly the rows the projection ignores.
        Report them beside a projected number, never inside it; each one needs a decision.
        """)]
    public TransactionSearchResult ListOverdue(ClaimsPrincipal? user,
        [Description("Omit for every wallet")] long? walletId = null)
    {
        var now = DateTime.UtcNow;
        var rows = Read(user).GetTransactionsBy(walletId, null, null, Manager.SearchTransactionsDate.DueDate, new DateTime(1900, 1, 1), now)
                             .Where(o => o.Status == Tables.Transac.PaymentStatus.Unpaid)
                             .OrderByDescending(o => o.DueDate)
                             .ThenByDescending(o => o.Id);

        return resultOf([.. rows]);
    }

    [McpServerTool(Name = "summarize_transactions", Title = "Totals by category, wallet, counterparty or month", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Totals per group computed on the server, so a year of rows never travels to be added up. Keeps
        the rows' own sign, one group per currency, always excluding reversed rows and — unless you ask
        — transfer legs.
        """)]
    public TransactionSummaryResult SummarizeTransactions(ClaimsPrincipal? user,
        SummaryGroupBy groupBy,
        [Description("First day of the window, UTC, included")] DateTime start,
        [Description("Last day of the window, UTC, included")] DateTime end,
        Manager.SearchTransactionsDate dateType = Manager.SearchTransactionsDate.EffectiveDate,
        [Description("Omit for every wallet")] long? walletId = null,
        [Description("Omit for every category")] long? categoryId = null,
        [Description("Omit for anyone")] long? counterpartyId = null,
        bool includeTransfers = false)
    {
        var manager = Read(user);
        var rows = manager.GetTransactionsBy(walletId, categoryId, counterpartyId, dateType, start, end)
                          .Where(o => o.Status != Tables.Transac.PaymentStatus.Reversed)
                          .Where(o => includeTransfers || o.Type != Tables.Transac.TransactionType.WalletTransfer)
                          .ToArray();

        var wallets = manager.GetWallets().ToDictionary(o => o.Id);
        var categories = groupBy == SummaryGroupBy.Category ? manager.GetCategories().ToDictionary(o => o.Id) : [];
        var persons = groupBy == SummaryGroupBy.Counterparty ? manager.GetAllPersons().ToDictionary(o => o.Id) : [];

        var groups = rows.GroupBy(row => keyOf(row, groupBy, wallets, categories, persons))
                         .Select(group => new SummaryGroup
                         {
                             Id = group.Key.id,
                             Label = group.Key.label,
                             Currency = group.Key.currency,
                             Total = group.Sum(o => o.EffectiveValue),
                             Count = group.Count(),
                         })
                         .OrderBy(o => o.Currency)
                         .ThenBy(o => groupBy == SummaryGroupBy.Month ? o.Label : null)
                         .ThenByDescending(o => Math.Abs(o.Total));

        return new TransactionSummaryResult
        {
            GroupBy = groupBy,
            DateType = dateType,
            Start = start,
            End = end,
            Rows = rows.Length,
            Excluded = includeTransfers ? "Reversed rows" : "Reversed rows and transfer legs",
            Groups = [.. groups],
        };
    }

    [McpServerTool(Name = "save_transaction", Title = "Create or replace a transaction", Destructive = false, OpenWorld = false)]
    [Description("""
        Creates (id 0) or REPLACES a transaction entirely: send back every field you want to keep.
        Values go positive, the category forces the sign and must not be 0. A card purchase goes on the
        card's own wallet, dated when it happened, already paid — one row per installment, or use
        create_installments. Money between your own wallets is create_transfer. Nothing is deduplicated.
        """)]
    public TransactionLine SaveTransaction(ClaimsPrincipal? user,
        [Description("0 creates a new transaction, an existing id replaces it")] long id,
        long walletId,
        [Description("Must not be 0; it forces the sign of the values")] long categoryId,
        [Description("What this movement is, required")] string description,
        [Description("When it is owed, UTC")] DateTime dueDate,
        [Description("Value owed, never zero, sent positive")] decimal dueValue,
        Tables.Transac.PaymentStatus status = Tables.Transac.PaymentStatus.Unpaid,
        [Description("When it was paid, UTC. Only meaningful when Status is Paid")] DateTime? paymentDate = null,
        [Description("What actually left or entered the wallet; may differ from 'dueValue'")] decimal paidValue = 0,
        [Description("Counterparty, 0 for none")] long counterpartyId = 0,
        [Description("Document this movement settles, 0 for none")] long invoiceId = 0,
        string? paymentDetails = null,
        [Description("The bank's own id for the movement, used to dedupe an import")] string? externalIdentifier = null,
        [Description("Must match the wallet's currency, empty inherits it")] string paymentCurrency = "")
    {
        var request = new TransactionRequest
        {
            WalletId = walletId,
            CategoryId = categoryId,
            CounterpartyId = counterpartyId,
            InvoiceId = invoiceId,
            Description = description,
            Status = status,
            DueDate = dueDate,
            PaymentDate = paymentDate ?? dueDate,
            DueValue = dueValue,
            PaidValue = paidValue,
            PaymentDetails = paymentDetails,
            ExternalIdentifier = externalIdentifier,
            PaymentCurrency = paymentCurrency,
        };

        return Write(user, manager =>
        {
            var tx = id == 0 ? request.ToTable(0) : request.ApplyTo(notATransfer(find(manager, id)));
            manager.CreateUpdateTransaction(tx);

            return TransactionLine.From(tx);
        });
    }

    [McpServerTool(Name = "save_transactions", Title = "Write many movements at once", Destructive = false, OpenWorld = false)]
    [Description("""
        Creates (id 0) or replaces many transactions in a single connection — a statement typed by
        hand, a month of receipts, a split bill. Same rules as save_transaction, row by row: values
        positive, the category forces the sign and must not be 0, and an existing id is a full
        replacement. It is not transactional: rows are applied in order, so an invalid one is
        refused and the ones before it stay written. Transfer legs are refused here as well.
        """)]
    public BulkUpdateResult SaveTransactions(ClaimsPrincipal? user, TransactionBulkRequest[] rows)
    {
        if (rows.Length == 0) throw new ArgumentException("'rows' must carry at least one transaction");

        return Write(user, manager =>
        {
            var written = rows.Select(row => row.Id == 0
                                          ? row.ToTable(0)
                                          : row.ApplyTo(notATransfer(find(manager, row.Id))))
                              .ToArray();

            manager.CreateUpdateBulkTransaction(written);

            return new BulkUpdateResult
            {
                Updated = written.Length,
                Applied = "whole rows",
                Rows = [.. written.Select(TransactionLine.From)],
            };
        });
    }

    [McpServerTool(Name = "settle_transaction", Title = "Mark a transaction as paid", Destructive = false, OpenWorld = false)]
    [Description("""
        Marks one row paid. 'OnDueDate' keeps the expense in the month it belongs to (reconciling after
        the fact), 'Today' moves the cash to now. 'paidValue' defaults to what was owed — send it only
        when a different amount moved.
        """)]
    public TransactionLine SettleTransaction(ClaimsPrincipal? user,
        long id,
        SettlementDate when = SettlementDate.OnDueDate,
        [Description("Amount that actually moved, positive. Omit to settle at the agreed value")] decimal? paidValue = null)
        => Write(user, manager =>
        {
            var tx = notATransfer(find(manager, id));

            tx.Status = Tables.Transac.PaymentStatus.Paid;
            tx.PaymentDate = when == SettlementDate.Today ? DateTime.UtcNow : tx.DueDate;
            // The sign is forced from the category either way, so the magnitude is what matters here
            tx.PaidValue = paidValue ?? tx.DueValue;

            manager.CreateUpdateTransaction(tx);

            return TransactionLine.From(tx);
        });

    [McpServerTool(Name = "reverse_transaction", Title = "Undo a movement", Destructive = false, OpenWorld = false)]
    [Description("""
        Writes only 'status: Reversed', the one way to undo a movement since nothing is deleted. The row
        stays in searches but counts in no balance. A row already reversed, or a transfer leg, is
        refused.
        """)]
    public TransactionLine ReverseTransaction(ClaimsPrincipal? user, long id)
        => Write(user, manager =>
        {
            var tx = notATransfer(find(manager, id));
            if (tx.Status == Tables.Transac.PaymentStatus.Reversed)
            {
                throw new InvalidOperationException($"Transaction {id} is already reversed");
            }

            tx.Status = Tables.Transac.PaymentStatus.Reversed;
            manager.CreateUpdateTransaction(tx);

            return TransactionLine.From(tx);
        });

    [McpServerTool(Name = "create_installments", Title = "Materialise a series of movements", Destructive = false, OpenWorld = false)]
    [Description("""
        Writes a series as N real rows, one per month from 'firstDueDate'. Send EITHER 'totalValue'
        (split across them) OR 'installmentValue' — never both, never neither, positive. Leftover cents
        go to one row, first or last per 'remainderOn': that is the issuer's convention, so ask. 'paid'
        true for a card purchase (already committed: later rows are future-dated and paid, which keeps
        the debt on the card), false for a bill to be paid month by month. Label: Numbered '(3/12)' when
        the position informs, Periodic '(Mar/2026)' when the period does, rendered in 'labelCulture'.
        This writes single transactions on ONE wallet, so it needs a category; a series that moves money
        between two of your own wallets is create_transfer_series.
        """)]
    public InstallmentsResult CreateInstallments(ClaimsPrincipal? user,
        long walletId,
        [Description("Must not be 0; it forces the sign of every row")] long categoryId,
        [Description("What the series is, without any counter: the label is appended")] string description,
        [Description("Due date of the first row, UTC. The others fall on the same day of the next months")] DateTime firstDueDate,
        [Description("How many rows to write")] int installments,
        [Description("Whole value of the series, split across the rows. Send this or 'installmentValue'")] decimal? totalValue = null,
        [Description("Value of each row. Send this or 'totalValue'")] decimal? installmentValue = null,
        [Description("Which row carries the cents a division leaves over")] RemainderOn remainderOn = RemainderOn.Last,
        [Description("True for a card purchase (already committed), false for a bill to be paid later")] bool paid = false,
        InstallmentLabel label = InstallmentLabel.Numbered,
        [Description("Culture of a Periodic label, such as 'pt-BR'. Empty renders it in English")] string labelCulture = "",
        [Description("Counterparty of every row, 0 for none")] long counterpartyId = 0,
        [Description("Document every row settles, 0 for none")] long invoiceId = 0)
    {
        if (installments < 1) throw new ArgumentException("'installments' must be at least 1");
        if (totalValue.HasValue == installmentValue.HasValue)
        {
            throw new ArgumentException("Send either 'totalValue' or 'installmentValue', not both and not neither");
        }

        var culture = SeriesLabel.CultureOf(labelCulture);
        var each = installmentValue ?? decimal.Floor(Math.Abs(totalValue!.Value) / installments * 100m) / 100m;
        if (each == 0) throw new ArgumentException("Each installment must be worth something");

        var remainder = totalValue.HasValue ? Math.Abs(totalValue.Value) - (each * installments) : 0m;
        var remainderIndex = remainderOn == RemainderOn.First ? 0 : installments - 1;

        var rows = new List<Tables.Transac>(installments);
        for (var index = 0; index < installments; index++)
        {
            var due = firstDueDate.AddMonths(index);
            var value = each + (index == remainderIndex ? remainder : 0m);

            rows.Add(new TransactionRequest
            {
                WalletId = walletId,
                CategoryId = categoryId,
                CounterpartyId = counterpartyId,
                InvoiceId = invoiceId,
                Description = SeriesLabel.Render(description, label, index, installments, due, culture),
                Status = paid ? Tables.Transac.PaymentStatus.Paid : Tables.Transac.PaymentStatus.Unpaid,
                DueDate = due,
                PaymentDate = due,
                DueValue = value,
                PaidValue = paid ? value : 0m,
            }.ToTable(0));
        }

        return Write(user, manager =>
        {
            manager.CreateUpdateBulkTransaction(rows);

            return new InstallmentsResult
            {
                Count = rows.Count,
                TotalValue = rows.Sum(o => o.DueValue),
                InstallmentValue = rows[remainderIndex == 0 ? rows.Count - 1 : 0].DueValue,
                Remainder = remainder,
                Rows = [.. rows.Select(TransactionLine.From)],
            };
        });
    }

    [McpServerTool(Name = "bulk_update_transactions", Title = "Fix a whole selection at once", Destructive = false, OpenWorld = false)]
    [Description("""
        Patches only the fields you send, on every row of the selection — the opposite of
        save_transaction, which replaces. 'dueDay' moves each row inside its own month, clamped to the
        month's length. 'categoryId' may only move rows between categories of the SAME sign. 'settle'
        pays each row at its agreed value on its own due date. Transfer legs are refused.
        """)]
    public BulkUpdateResult BulkUpdateTransactions(ClaimsPrincipal? user,
        long[] ids,
        [Description("New value for every row, positive. Omit to leave values alone")] decimal? value = null,
        [Description("Day of the month the due date moves to, 1-31. Omit to leave dates alone")] int? dueDay = null,
        [Description("New category, which must sit on the same side of 'isExpense'. Omit to leave it")] long? categoryId = null,
        [Description("True settles every row at its agreed value on its own due date")] bool settle = false)
    {
        if (ids.Length == 0) throw new ArgumentException("'ids' must carry at least one transaction");
        if (dueDay is < 1 or > 31) throw new ArgumentException("'dueDay' must be between 1 and 31");
        if (value is null && dueDay is null && categoryId is null && !settle)
        {
            throw new ArgumentException("Nothing to change: send a value, a dueDay, a categoryId or settle");
        }

        return Write(user, manager =>
        {
            var categories = manager.GetCategories().ToDictionary(o => o.Id);
            var target = categoryId is null ? null
                : categories.TryGetValue(categoryId.Value, out var found) ? found
                : throw new InvalidOperationException($"Invalid Category Id: {categoryId}");

            var rows = new List<Tables.Transac>(ids.Length);
            foreach (var id in ids)
            {
                var tx = notATransfer(find(manager, id));

                if (target is not null)
                {
                    var current = categories.TryGetValue(tx.CategoryId, out var old) ? old : null;
                    if (current is not null && current.IsExpense != target.IsExpense)
                    {
                        throw new InvalidOperationException(
                            $"Transaction {id} cannot move to '{target.Name}': the categories are on opposite sides of 'IsExpense'");
                    }
                    tx.CategoryId = target.Id;
                }

                if (dueDay is not null) tx.DueDate = onDay(tx.DueDate, dueDay.Value);
                if (value is not null)
                {
                    tx.DueValue = value.Value;
                    if (tx.Status == Tables.Transac.PaymentStatus.Paid) tx.PaidValue = value.Value;
                }
                if (settle)
                {
                    tx.Status = Tables.Transac.PaymentStatus.Paid;
                    tx.PaymentDate = tx.DueDate;
                    tx.PaidValue = tx.DueValue;
                }

                rows.Add(tx);
            }

            manager.CreateUpdateBulkTransaction(rows);

            return new BulkUpdateResult
            {
                Updated = rows.Count,
                Applied = string.Join(", ", new[]
                {
                    value is null ? null : "value",
                    dueDay is null ? null : "dueDay",
                    categoryId is null ? null : "categoryId",
                    settle ? "settled" : null,
                }.Where(o => o is not null)),
                Rows = [.. rows.Select(TransactionLine.From)],
            };
        });
    }

    /// <summary>
    /// The same month, on another day. A day past the end of the month lands on its last one, so
    /// moving a series to the 31st does not skip February
    /// </summary>
    private static DateTime onDay(DateTime date, int day)
        => new(date.Year, date.Month, Math.Min(day, DateTime.DaysInMonth(date.Year, date.Month)),
               date.Hour, date.Minute, date.Second, date.Kind);

    [McpServerTool(Name = "find_similar", Title = "And the others like this one?", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Everything like one row, with the date window deliberately dropped. 'SameBill' is the same
        category and the same description once the series label ('(3/12)', '(Mar/2026)') is stripped;
        'SameCategory' is the whole category; 'SameCounterparty' is what one person or company cost. The
        row pivoted from is not in the answer.
        """)]
    public TransactionSearchResult FindSimilar(ClaimsPrincipal? user,
        [Description("The transaction to pivot off")] long transactionId,
        SimilarBy by = SimilarBy.SameBill,
        [Description("Omit for every wallet")] long? walletId = null)
    {
        var manager = Read(user);
        var source = find(manager, transactionId);

        if (by == SimilarBy.SameCounterparty && source.CounterpartyId == 0)
        {
            throw new InvalidOperationException($"Transaction {transactionId} has no counterparty to pivot on");
        }

        var categoryId = by == SimilarBy.SameCounterparty ? (long?)null : source.CategoryId;
        var counterpartyId = by == SimilarBy.SameCounterparty ? source.CounterpartyId : (long?)null;

        // No window: the whole history of the thing, which is the entire point of this pivot
        var rows = manager.GetTransactionsBy(walletId, categoryId, counterpartyId,
                                             Manager.SearchTransactionsDate.EffectiveDate,
                                             new DateTime(1900, 1, 1),
                                             DateTime.UtcNow.AddYears(50))
                          .Where(o => o.Id != source.Id)
                          .Where(o => by != SimilarBy.SameBill || SeriesLabel.SameSeries(o.Description, source.Description))
                          .OrderByDescending(o => o.EffectiveDate)
                          .ThenByDescending(o => o.Id);

        return resultOf([.. rows]);
    }

    /// <summary>
    /// The row, or the refusal the caller gets when the id points at nothing
    /// </summary>
    private static Tables.Transac find(Manager manager, long id)
        => manager.GetTransactionById(id) ?? throw new InvalidOperationException($"Invalid Transaction Id: {id}");

    /// <summary>
    /// A transfer is a linked pair and writing one leg alone would break it
    /// </summary>
    private static Tables.Transac notATransfer(Tables.Transac tx)
        => tx.Type == Tables.Transac.TransactionType.WalletTransfer
            ? throw new InvalidOperationException($"Transaction {tx.Id} is a wallet transfer, write it through update_transfer")
            : tx;

    /// <summary>
    /// Rows shaped into an answer: everything that matched is counted, only the first
    /// <see cref="maxRows"/> travel, and a cut says so instead of going silent
    /// </summary>
    private static TransactionSearchResult resultOf(Tables.Transac[] rows) => new()
    {
        Matched = rows.Length,
        Truncated = rows.Length > maxRows,
        Note = rows.Length > maxRows
            ? $"{rows.Length} rows matched and only the first {maxRows} are here. Narrow the window or the ids, or call summarize_transactions for totals"
            : null,
        Rows = [.. rows.Take(maxRows).Select(TransactionLine.From)],
    };

    /// <summary>
    /// What one row groups by. The currency is the wallet's, never the row's, so a group
    /// is always a single currency and two of them are never summed
    /// </summary>
    private static (long id, string label, string currency) keyOf(Tables.Transac row,
                                                                 SummaryGroupBy groupBy,
                                                                 Dictionary<long, Tables.Wallet> wallets,
                                                                 Dictionary<long, Tables.Category> categories,
                                                                 Dictionary<long, Tables.Person> persons)
    {
        // The currency is the wallet's, never the row's: a balance and a total are only
        // ever expressed in the currency of the wallet the money sits in
        var currency = wallets.TryGetValue(row.WalletId, out var wallet) ? wallet.BaseCurrency : row.PaymentCurrency;

        return groupBy switch
        {
            SummaryGroupBy.Category => (row.CategoryId, labelOf(categories, row.CategoryId, o => o.Name, "(no category)"), currency),
            SummaryGroupBy.Wallet => (row.WalletId, wallet?.Name ?? "(unknown wallet)", currency),
            SummaryGroupBy.Counterparty => (row.CounterpartyId, labelOf(persons, row.CounterpartyId, o => o.Name, "(nobody)"), currency),
            SummaryGroupBy.Month => (0, row.EffectiveDate.ToString("yyyy-MM"), currency),
            _ => throw new InvalidOperationException($"Unknown grouping '{groupBy}'"),
        };
    }

    /// <summary>
    /// Name of a group: the record's own, '(none)' when the rows carry no id, and the bare
    /// id when the record it points at is gone
    /// </summary>
    private static string labelOf<T>(Dictionary<long, T> known, long id, Func<T, string> name, string none)
        => id == 0 ? none : known.TryGetValue(id, out var found) ? name(found) : $"({id})";
}
