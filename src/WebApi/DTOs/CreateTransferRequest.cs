namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Money moving between two wallets. It writes two linked transactions,
/// negative on the source and positive on the destination
/// </summary>
public record CreateTransferRequest
{
    /// <summary>
    /// Wallet the money leaves: this is the leg written negative
    /// </summary>
    public long SourceWalletId { get; set; }
    /// <summary>
    /// Category of the outgoing leg, must be an expense. 0 for none
    /// </summary>
    public long SourceCategoryId { get; set; }
    /// <summary>
    /// Wallet the money arrives at: this is the leg written positive
    /// </summary>
    public long DestinationWalletId { get; set; }
    /// <summary>
    /// Category of the incoming leg, must not be an expense. 0 for none
    /// </summary>
    public long DestinationCategoryId { get; set; }

    /// <summary>
    /// Text written on both legs. 0 on both categories makes it an internal transfer,
    /// the way a credit card invoice is paid, and then this is all that explains the pair
    /// </summary>
    public string Description { get; set; } = string.Empty;
    /// <summary>
    /// Amount to move, always positive
    /// </summary>
    public decimal Value { get; set; }
    /// <summary>
    /// When the move is owed, UTC. Both legs carry it
    /// </summary>
    public DateTime DueDate { get; set; }
    /// <summary>
    /// When the money actually moved, UTC. Only meaningful once Paid
    /// </summary>
    public DateTime PaymentDate { get; set; }
    /// <summary>
    /// True settles both legs at once: a transfer is never half paid
    /// </summary>
    public bool Paid { get; set; }
    /// <summary>
    /// Free text about how it was paid, copied to both legs, null when there is none
    /// </summary>
    public string? PaymentDetails { get; set; }
}
