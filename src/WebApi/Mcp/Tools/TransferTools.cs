namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// Money moving between two wallets, always as a linked pair of transactions
/// </summary>
[McpServerToolType]
public class TransferTools(ManagerCache managers, AccountWriteLock locks) : AccountToolsBase(managers, locks)
{
    [McpServerTool(Name = "create_transfer", Title = "Move money between two wallets", Destructive = false, OpenWorld = false)]
    [Description("""
        Writes both legs at once: negative on the source wallet, positive on the destination,
        cross-linked. Never express a transfer as two separate transactions. Send the categories
        as 0 when the movement is internal — paying a credit card invoice is exactly this case,
        and a categorised leg would count the expense twice and inflate income on the other side.
        When you do send categories, the source one must be an expense and the destination one
        must not. 'value' is always positive.
        """)]
    public TransferResponse CreateTransfer(ClaimsPrincipal? user,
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

    [McpServerTool(Name = "get_transfer", Title = "Both legs of a transfer", ReadOnly = true, OpenWorld = false)]
    [Description("The pair a transfer is made of, found by the id of either leg.")]
    public TransferResponse GetTransfer(ClaimsPrincipal? user, long id) => pairOf(Read(user), id);

    [McpServerTool(Name = "update_transfer", Title = "Edit both legs of a transfer", Destructive = false, OpenWorld = false)]
    [Description("""
        Rewrites both legs at once, found by the id of either one. This is the only way to edit a
        transfer: save_transaction refuses a leg, because writing one side alone would leave the
        pair disagreeing with itself. Send the values positive, each leg keeps its own sign.
        """)]
    public TransferResponse UpdateTransfer(ClaimsPrincipal? user,
        [Description("Id of either leg")] long id,
        decimal dueValue,
        decimal paidValue,
        DateTime dueDate,
        DateTime paymentDate,
        string description,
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
    private static TransferResponse pairOf(Manager manager, long oneLegId)
    {
        var (source, destination) = manager.GetTransferPair(transferLeg(manager, oneLegId));

        return new TransferResponse
        {
            Source = TransactionResponse.From(source),
            Destination = TransactionResponse.From(destination),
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
