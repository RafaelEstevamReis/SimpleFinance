namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// One month of a transfer series: the two ids it was written as, and what they say. A pair is
/// one line and not two, because both legs carry the same date, the same text and the same
/// amount — only the sign differs, and that is the direction the two ids already encode
/// </summary>
public record TransferSeriesRow
{
    /// <summary>
    /// Leg on the source wallet, the one the money left
    /// </summary>
    public long SourceId { get; set; }
    /// <summary>
    /// Leg on the destination wallet, the one the money entered
    /// </summary>
    public long DestinationId { get; set; }
    /// <summary>
    /// When the pair is due, UTC
    /// </summary>
    public DateTime Date { get; set; }
    /// <summary>
    /// Description of both legs, with the series label already appended and no state prefix
    /// </summary>
    public string Description { get; set; } = string.Empty;
    /// <summary>
    /// Amount moved this month, positive: the source leg carries it negative, the destination
    /// leg positive
    /// </summary>
    public decimal Value { get; set; }
}
