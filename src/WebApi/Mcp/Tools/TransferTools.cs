namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// Money moving between two wallets, always as a linked pair of transactions
/// </summary>
[McpServerToolType]
public class TransferTools(ManagerCache managers, AccountWriteLock locks) : AccountToolsBase(managers, locks)
{
    [McpServerTool(Name = "create_transfer", Title = "Move money between two wallets", Destructive = false, OpenWorld = false)]
    [Description("""
        Writes both legs at once: negative on the source wallet, positive on the destination. Never
        express a transfer as two transactions. Send both categories as 0 for an internal move — paying
        a card invoice is exactly that, and a categorised leg counts the expense twice. Otherwise the
        source category must be an expense and the destination must not. 'value' is positive. One pair
        per month, for a year of them, is create_transfer_series.
        """)]
    public TransferPairResult CreateTransfer(ClaimsPrincipal? user,
        long sourceWalletId,
        long destinationWalletId,
        string description,
        [Description("Amount to move, always positive")] decimal value,
        [Description("When it is owed, UTC")] DateTime dueDate,
        [Description("When it moved, UTC. Ignored while not paid")] DateTime? paymentDate = null,
        bool paid = true,
        [Description("Category of the outgoing leg, 0 for an internal transfer. Must be an expense")] long sourceCategoryId = 0,
        [Description("Category of the incoming leg, 0 for an internal transfer. Must not be an expense")] long destinationCategoryId = 0,
        string? paymentDetails = null)
        => Write(user, manager =>
        {
            var (payId, _) = manager.CreateWalletTransfer(sourceWalletId,
                                                          sourceCategoryId,
                                                          destinationWalletId,
                                                          destinationCategoryId,
                                                          description,
                                                          value,
                                                          dueDate,
                                                          paymentDate ?? dueDate,
                                                          paid,
                                                          paymentDetails);

            // Read back: the pair only gets its Type and TypeOtherId after both legs are cross-linked
            return pairOf(manager, payId);
        });

    [McpServerTool(Name = "create_transfer_series", Title = "A monthly series of transfers", Destructive = false, OpenWorld = false)]
    [Description("""
        The sibling of create_installments, for money that moves between your own wallets: writes N
        monthly transfer PAIRS from 'firstDueDate', one per month. Which is which: create_installments
        writes single transactions on ONE wallet and demands a category; this one writes two legs on TWO
        wallets and takes no category for an internal move. Send EITHER 'totalValue' (split across the
        months) OR 'transferValue' — never both, never neither, positive. 'paid' false is the forecast
        of a bill not yet paid, true means the money already moved every one of those months. Labels are
        the same: Numbered '(3/12)' when the position informs, Periodic '(Mar/2026)' when the period
        does. Not transactional: pairs are written in order, so a refused one leaves the earlier ones
        written. Nothing is deduplicated — running it twice writes the year twice.
        """)]
    public TransferSeriesResult CreateTransferSeries(ClaimsPrincipal? user,
        long sourceWalletId,
        long destinationWalletId,
        [Description("What the series is, without any counter: the label is appended")] string description,
        [Description("Due date of the first pair, UTC. The others fall on the same day of the next months")] DateTime firstDueDate,
        [Description("How many monthly pairs to write")] int months,
        [Description("Whole value of the series, split across the months. Send this or 'transferValue'")] decimal? totalValue = null,
        [Description("Amount moved each month. Send this or 'totalValue'")] decimal? transferValue = null,
        [Description("Which month carries the cents a division leaves over")] RemainderOn remainderOn = RemainderOn.Last,
        [Description("True when the money already moved, false for a forecast still to be paid")] bool paid = false,
        InstallmentLabel label = InstallmentLabel.Numbered,
        [Description("Culture of a Periodic label, such as 'pt-BR'. Empty renders it in English")] string labelCulture = "",
        [Description("Category of the outgoing leg, 0 for an internal transfer. Must be an expense")] long sourceCategoryId = 0,
        [Description("Category of the incoming leg, 0 for an internal transfer. Must not be an expense")] long destinationCategoryId = 0,
        string? paymentDetails = null)
    {
        if (months < 1) throw new ArgumentException("'months' must be at least 1");
        if (totalValue.HasValue == transferValue.HasValue)
        {
            throw new ArgumentException("Send either 'totalValue' or 'transferValue', not both and not neither");
        }

        var culture = SeriesLabel.CultureOf(labelCulture);
        // A transfer carries no sign of its own: the legs do, so the series works on magnitudes
        var each = Math.Abs(transferValue ?? decimal.Floor(Math.Abs(totalValue!.Value) / months * 100m) / 100m);
        if (each == 0) throw new ArgumentException("Each transfer must be worth something");

        var remainder = totalValue.HasValue ? Math.Abs(totalValue.Value) - (each * months) : 0m;
        var remainderIndex = remainderOn == RemainderOn.First ? 0 : months - 1;

        return Write(user, manager =>
        {
            var pairs = new List<TransferSeriesRow>(months);
            for (var index = 0; index < months; index++)
            {
                var due = firstDueDate.AddMonths(index);
                var value = each + (index == remainderIndex ? remainder : 0m);
                var text = SeriesLabel.Render(description, label, index, months, due, culture);

                var (payId, receiveId) = manager.CreateWalletTransfer(sourceWalletId,
                                                                      sourceCategoryId,
                                                                      destinationWalletId,
                                                                      destinationCategoryId,
                                                                      text,
                                                                      value,
                                                                      due,
                                                                      due,
                                                                      paid,
                                                                      paymentDetails);

                pairs.Add(new TransferSeriesRow
                {
                    SourceId = payId,
                    DestinationId = receiveId,
                    Date = due,
                    Description = text,
                    Value = value,
                });
            }

            return new TransferSeriesResult
            {
                Count = pairs.Count,
                TotalValue = pairs.Sum(o => o.Value),
                TransferValue = each,
                Remainder = remainder,
                Pairs = [.. pairs],
            };
        });
    }

    [McpServerTool(Name = "get_transfer", Title = "Both legs of a transfer", ReadOnly = true, OpenWorld = false)]
    [Description("The pair a transfer is made of, found by the id of either leg.")]
    public TransferPairResult GetTransfer(ClaimsPrincipal? user, long id) => pairOf(Read(user), id);

    [McpServerTool(Name = "update_transfer", Title = "Edit both legs of a transfer", Destructive = false, OpenWorld = false)]
    [Description("""
        Rewrites both legs at once, by the id of either one. It is the only way to edit a transfer:
        save_transaction refuses a leg, because writing one side alone leaves the pair disagreeing.
        Values positive; each leg keeps its sign. It REPLACES: every field is written, so send the
        dates and values back even when only the text changes — get_transfer answers them.
        """)]
    public TransferPairResult UpdateTransfer(ClaimsPrincipal? user,
        [Description("Id of either leg")] long id,
        [Description("Amount owed, positive")] decimal dueValue,
        [Description("Amount that moved, positive. Ignored while not paid")] decimal paidValue,
        [Description("When it is owed, UTC")] DateTime dueDate,
        [Description("When it moved, UTC. Ignored while not paid")] DateTime paymentDate,
        [Description("Text of both legs, required")] string description,
        Tables.Transac.PaymentStatus status,
        string? paymentDetails = null)
        => Write(user, manager =>
        {
            transferLeg(manager, id);
            manager.UpdateWalletTransfer(id, dueValue, paidValue, dueDate, paymentDate, description, paymentDetails, status);

            return pairOf(manager, id);
        });

    /// <summary>
    /// Both legs of the transfer one leg belongs to, source first
    /// </summary>
    private static TransferPairResult pairOf(Manager manager, long oneLegId)
    {
        var (source, destination) = manager.GetTransferPair(transferLeg(manager, oneLegId));

        return new TransferPairResult
        {
            Source = TransactionLine.From(source),
            Destination = TransactionLine.From(destination),
        };
    }

    /// <summary>
    /// The row as a transfer leg, refusing anything that is not one: a plain transaction
    /// has no pair to write
    /// </summary>
    private static Tables.Transac transferLeg(Manager manager, long id)
    {
        var tx = manager.GetTransactionById(id);

        return tx is null || tx.Type != Tables.Transac.TransactionType.WalletTransfer
            ? throw new InvalidOperationException($"Transaction {id} is not a wallet transfer")
            : tx;
    }
}
