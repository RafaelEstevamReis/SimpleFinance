namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// The verdict on one parsed row, carrying enough of it to be recognised without sending it back
/// </summary>
public record DuplicateScanRow
{
    /// <summary>
    /// Position of the row in the batch that was scanned, so the caller can drop it by index
    /// </summary>
    public int Index { get; set; }
    /// <summary>
    /// Description the bank gave the movement
    /// </summary>
    public string Description { get; set; } = string.Empty;
    /// <summary>
    /// Date the movement was posted, UTC
    /// </summary>
    public DateTime Date { get; set; }
    /// <summary>
    /// Value of the movement, carrying the sign the bank gave it
    /// </summary>
    public decimal Value { get; set; }
    /// <summary>
    /// The bank's own id for the movement, null when the format does not carry one
    /// </summary>
    public string? ExternalIdentifier { get; set; }
    /// <summary>
    /// What the scan concluded
    /// </summary>
    public DuplicateVerdict Verdict { get; set; }
    /// <summary>
    /// Transaction already stored that this row repeats, 0 when none does
    /// </summary>
    public long MatchedTransactionId { get; set; }
    /// <summary>
    /// How the match was made: the bank's id, which is exact, or the fingerprint
    /// (date, value and description), which is a guess and can be wrong on a repeated purchase
    /// </summary>
    public string? MatchedBy { get; set; }
}
