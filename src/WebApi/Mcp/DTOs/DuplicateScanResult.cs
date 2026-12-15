namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// Three piles out of a parsed statement: what is new, what the wallet already holds, and what the
/// file repeats. Nothing is written by the scan — it decides nothing, it only stops the import from
/// creating the same expense twice, which nothing in the service will notice afterwards
/// </summary>
public record DuplicateScanResult
{
    /// <summary>
    /// The wallet the rows were compared against
    /// </summary>
    public long WalletId { get; set; }
    /// <summary>
    /// How many rows were scanned
    /// </summary>
    public int Checked { get; set; }
    /// <summary>
    /// How many have no match: those are the ones to create
    /// </summary>
    public int NewCount { get; set; }
    /// <summary>
    /// How many the wallet already holds
    /// </summary>
    public int StoredCount { get; set; }
    /// <summary>
    /// How many repeat an earlier row of the same batch
    /// </summary>
    public int RepeatedInBatchCount { get; set; }
    /// <summary>
    /// Window of stored movements the rows were compared against, widened by a few days around the
    /// batch because a bank can post a movement a day later than it dates it
    /// </summary>
    public DateTime ComparedFrom { get; set; }
    /// <summary>
    /// End of that window
    /// </summary>
    public DateTime ComparedTo { get; set; }
    /// <summary>
    /// One verdict per scanned row, in the order they were sent
    /// </summary>
    public DuplicateScanRow[] Rows { get; set; } = [];
}
