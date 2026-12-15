namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// What became of one row of a statement: what it says, what the scan concluded about it, and the
/// transaction it ended up as when the import was committed
/// </summary>
public record ImportedRow
{
    /// <summary>
    /// Position of the row in the file, so a row can be named without sending it back
    /// </summary>
    public int Index { get; set; }
    /// <summary>
    /// Date the bank posted it, UTC
    /// </summary>
    public DateTime Date { get; set; }
    /// <summary>
    /// What the bank called it, with its state prefixed as on any other line
    /// </summary>
    public string Text { get; set; } = string.Empty;
    /// <summary>
    /// Value carrying the sign the bank gave it
    /// </summary>
    public decimal Value { get; set; }
    /// <summary>
    /// Whether the wallet already holds this movement, the batch repeats it, or it is new
    /// </summary>
    public DuplicateVerdict Verdict { get; set; }
    /// <summary>
    /// How a match was made ('externalIdentifier' or 'fingerprint'), null when the row is new
    /// </summary>
    public string? MatchedBy { get; set; }
    /// <summary>
    /// The stored transaction this row is, or repeats: the one written by this import when it was
    /// committed, or the one that was already there. 0 when nothing was written and nothing matched
    /// </summary>
    public long TransactionId { get; set; }
}
