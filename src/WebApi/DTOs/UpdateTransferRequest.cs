namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// New state of both legs of a transfer
/// </summary>
public record UpdateTransferRequest
{
    /// <summary>
    /// Amount planned to move, sent positive: each leg keeps its own sign,
    /// negative on the source and positive on the destination
    /// </summary>
    public decimal DueValue { get; set; }
    /// <summary>
    /// Amount that actually moved, only meaningful when Status is Paid, signed per leg
    /// </summary>
    public decimal PaidValue { get; set; }
    /// <summary>
    /// UTC date the move was planned for, written on both legs
    /// </summary>
    public DateTime DueDate { get; set; }
    /// <summary>
    /// UTC date the move happened on, written on both legs
    /// </summary>
    public DateTime PaymentDate { get; set; }
    /// <summary>
    /// Text written on both legs, so the pair reads the same on either wallet
    /// </summary>
    public string Description { get; set; } = string.Empty;
    /// <summary>
    /// Free text about how it was moved, null when there is nothing to note
    /// </summary>
    public string? PaymentDetails { get; set; }
    /// <summary>
    /// Status both legs take: a transfer is settled or reversed as a pair, never half of it
    /// </summary>
    public Tables.Transac.PaymentStatus Status { get; set; }
}
