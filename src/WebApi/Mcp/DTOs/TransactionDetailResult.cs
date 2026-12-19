namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// Rows read by id. An id that points at nothing is reported and not thrown: the ids of a read
/// are usually the ids a write just answered, and failing the whole call over one of them would
/// cost another round trip to learn which one it was
/// </summary>
public record TransactionDetailResult
{
    /// <summary>
    /// How many of the ids asked for were found
    /// </summary>
    public int Found { get; set; }
    /// <summary>
    /// Ids that matched no row, empty when every one of them did
    /// </summary>
    public long[] Missing { get; set; } = [];
    /// <summary>
    /// The rows, in the order the ids were sent, carrying only the fields asked for
    /// </summary>
    public TransactionDetail[] Rows { get; set; } = [];
}
