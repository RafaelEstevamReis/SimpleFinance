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
        Transactions on a date window. 'dateType' picks which date rules it: DueDate is the bills
        view (any status), PaymentDate the cash view (paid rows only), EffectiveDate the timeline
        (paid by payment date, the rest by due date). The three ids are optional and compose with
        AND; 0 is a value and selects the rows carrying none of it, so categoryId 0 are the
        transfer legs. 'order' sorts by that same date and 'limit' keeps the first rows of it —
        a limit without an order is refused. Send UTC dates. Answers at most 300 rows: when more
        match, use a narrower window or summarize_transactions instead.
        """)]
    public TransactionSearchResult SearchTransactions(ClaimsPrincipal? user,
        Manager.SearchTransactionsDate dateType,
        DateTime start,
        DateTime end,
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
            Order = order,
            Limit = limit,
        };
        var rejection = request.Rejection();
        if (rejection is not null) throw new InvalidOperationException(rejection);

        var manager = Read(user);
        var found = manager.GetTransactionsBy(walletId, categoryId, counterpartyId, dateType, start, end);

        return resultOf([.. request.Shape(found)]);
    }

    [McpServerTool(Name = "get_transaction", Title = "A single transaction", ReadOnly = true, OpenWorld = false)]
    [Description("One transaction by id, with both dates, both values and the effective pair.")]
    public TransactionResponse GetTransaction(ClaimsPrincipal? user, long id)
        => TransactionResponse.From(find(Read(user), id));

    [McpServerTool(Name = "list_overdue", Title = "What is overdue", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Unpaid rows whose due date has already passed, newest first. These are exactly the rows
        the projection of get_balances ignores, so they are reported beside a projected number and
        never folded into it: each one needs a decision — pay it, chase it, or move its due date
        forward, which is what puts it back in the forecast.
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
        Adds up a window on the server and answers one line per group, so a year of rows never has
        to travel. Totals keep the rows' own sign (expenses negative, income positive) and every
        group carries its currency, because two currencies are never summed. Reversed rows are
        always excluded; transfer legs are excluded unless 'includeTransfers' is set, since moving
        money between your own wallets is not spending.
        """)]
    public TransactionSummaryResult SummarizeTransactions(ClaimsPrincipal? user,
        SummaryGroupBy groupBy,
        DateTime start,
        DateTime end,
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
        Creates a transaction when 'id' is 0, or replaces that one entirely — it is a replacement
        and not a patch, so send back every field you want to keep. Send values POSITIVE: the sign
        comes from the category, which must not be 0. A bill to pay later is Unpaid with its real
        due date; something already paid carries the same date and value on both pairs. A credit
        card purchase goes on the card's own wallet, dated when it happened, already Paid, one
        call per installment. Money moving between two of your wallets is not this tool — use
        create_transfer. Nothing is deduplicated: calling this twice creates two rows.
        """)]
    public TransactionResponse SaveTransaction(ClaimsPrincipal? user,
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

            return TransactionResponse.From(tx);
        });
    }

    [McpServerTool(Name = "settle_transaction", Title = "Mark a transaction as paid", Destructive = false, OpenWorld = false)]
    [Description("""
        Settles one row: status becomes Paid and the payment date is written. 'when' is the whole
        decision — OnDueDate keeps the expense on the month it belongs to (reconciling after the
        fact), Today moves the cash to now (actually paying it). 'paidValue' defaults to what was
        owed; send it only when a different amount moved (interest, discount, partial payment).
        """)]
    public TransactionResponse SettleTransaction(ClaimsPrincipal? user,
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

            return TransactionResponse.From(tx);
        });

    [McpServerTool(Name = "reverse_transaction", Title = "Undo a movement", Destructive = false, OpenWorld = false)]
    [Description("""
        Writes only 'status: Reversed', which is the one way to undo a movement: nothing is ever
        deleted here. A reversed row stops counting in every balance but STAYS in searches, so
        filter it out when listing. It is not a patch of the amount — if the figure was wrong, edit
        it; reversing says the movement did not happen. A row that is already reversed is refused,
        and a transfer leg is refused too: undo the pair through update_transfer.
        """)]
    public TransactionResponse ReverseTransaction(ClaimsPrincipal? user, long id)
        => Write(user, manager =>
        {
            var tx = notATransfer(find(manager, id));
            if (tx.Status == Tables.Transac.PaymentStatus.Reversed)
            {
                throw new InvalidOperationException($"Transaction {id} is already reversed");
            }

            tx.Status = Tables.Transac.PaymentStatus.Reversed;
            manager.CreateUpdateTransaction(tx);

            return TransactionResponse.From(tx);
        });

    [McpServerTool(Name = "create_installments", Title = "Materialise a series of movements", Destructive = false, OpenWorld = false)]
    [Description("""
        Writes a series as what it is: N real rows, one per month from 'firstDueDate', not a
        recurrence rule. Send EITHER 'totalValue' (split across the rows) OR 'installmentValue'
        (each row carries it) — never both, never neither — positive, since the category forces the
        sign. When a total does not divide exactly, the leftover cents go to a single row, first or
        last as 'remainderOn' says: that is the issuer's convention, so ask the person.
        'paid' is the other decision: a CARD purchase is already committed and goes in as paid, so
        its later installments are future-dated and paid — that is what keeps the debt on the card's
        balance. A parcelled bill that will be paid month by month goes in unpaid.
        The label travels in the description: Numbered '(3/12)' when the position is the information,
        Periodic '(Mar/2026)' when the period is — and it is rendered in 'labelCulture', so a
        person's foreign account reads in its own language.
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

        var culture = cultureOf(labelCulture);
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
                Description = labelOf(description, label, index, installments, due, culture),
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
                Rows = [.. rows.Select(TransactionResponse.From)],
            };
        });
    }

    [McpServerTool(Name = "bulk_update_transactions", Title = "Fix a whole selection at once", Destructive = false, OpenWorld = false)]
    [Description("""
        Rewrites only the fields you send, on every row of the selection — the opposite of
        save_transaction, which replaces the whole record. This is how a series whose price or due
        day moved is fixed without opening twelve screens. 'dueDay' moves each row inside its own
        month (clamped to the month's length, so 31 lands on the 28th in February). 'categoryId' may
        only move rows between categories of the SAME sign: turning an expense into income would
        flip every value in the selection. 'settle' pays the rows at their agreed value on their own
        due date, which keeps each expense in the month it belongs to. Transfer legs are refused.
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
                Rows = [.. rows.Select(TransactionResponse.From)],
            };
        });
    }

    /// <summary>
    /// The description a row of the series carries. The label is what makes the row readable on its
    /// own in every view, and the form follows the intent: a position when the series ends, a period
    /// when it just repeats
    /// </summary>
    private static string labelOf(string description, InstallmentLabel label, int index, int count, DateTime due, CultureInfo culture)
        => label switch
        {
            InstallmentLabel.Numbered => $"{description} ({index + 1}/{count})",
            // Some cultures abbreviate with a dot ('fev./2026'); the label reads better without it
            InstallmentLabel.Periodic => $"{description} ({culture.TextInfo.ToTitleCase(due.ToString("MMM/yyyy", culture)).Replace(".", string.Empty)})",
            InstallmentLabel.None => description,
            _ => throw new InvalidOperationException($"Unknown label '{label}'"),
        };

    /// <summary>
    /// The culture a periodic label is rendered in. A person may keep a national and a foreign
    /// account, so this is per call and never a server-wide setting
    /// </summary>
    private static CultureInfo cultureOf(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return CultureInfo.InvariantCulture;

        try
        {
            return CultureInfo.GetCultureInfo(name);
        }
        catch (CultureNotFoundException)
        {
            throw new ArgumentException($"'{name}' is not a known culture");
        }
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
        Everything like one row, with the date window deliberately dropped: a range is how you
        browse, and the moment the person asks "and the others?" the range is what stands in the
        way — they want the history of the thing, not of the month. 'SameBill' is the same category
        and the same description once the series label is stripped, so 'Rent (3/12)' and
        'Rent (Mar/2026)' are the same bill and a trend is visible; 'SameCategory' is everything on
        that category; 'SameCounterparty' is what one person or company has cost, across categories
        and wallets. The row you pivoted from is not in the answer. Add 'walletId' to narrow a
        pivot to one account.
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
        Rows = [.. rows.Take(maxRows).Select(TransactionResponse.From)],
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
