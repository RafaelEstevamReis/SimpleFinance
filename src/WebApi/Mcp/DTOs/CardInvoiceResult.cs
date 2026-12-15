namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// What a credit card wallet charged over a closing window, and what paying it costs. The card's
/// purchases are already in its balance: this answers how much of that debt the next payment covers
/// </summary>
public record CardInvoiceResult
{
    /// <summary>
    /// The card wallet the window was read over
    /// </summary>
    public long WalletId { get; set; }
    /// <summary>
    /// Name of the wallet
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Currency of every figure here, which is the wallet's own
    /// </summary>
    public string Currency { get; set; } = string.Empty;
    /// <summary>
    /// First instant of the closing window, UTC. It is the window the invoice COVERS, not its due date
    /// </summary>
    public DateTime Start { get; set; }
    /// <summary>
    /// Last instant of the closing window, UTC
    /// </summary>
    public DateTime End { get; set; }
    /// <summary>
    /// Sum of what the card charged in the window, signed as the rows are: negative on a card
    /// </summary>
    public decimal Total { get; set; }
    /// <summary>
    /// The magnitude to move when settling it: a transfer carries a positive value, and this
    /// payment is an INTERNAL transfer, with no category on either leg
    /// </summary>
    public decimal TransferValue { get; set; }
    /// <summary>
    /// How many rows the window held
    /// </summary>
    public int Count { get; set; }
    /// <summary>
    /// The rows themselves, newest first, cut when the window holds too many
    /// </summary>
    public TransactionResponse[] Rows { get; set; } = [];
    /// <summary>
    /// What to do about a cut list, null when nothing was left out
    /// </summary>
    public string? Note { get; set; }
}
