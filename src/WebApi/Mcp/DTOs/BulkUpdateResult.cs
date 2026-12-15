namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// The rows a bulk edit rewrote. Unlike a single save, which replaces the whole record, a bulk
/// edit only touches the fields that were sent — it is how a whole series whose price or due day
/// moved is fixed without opening twelve screens
/// </summary>
public record BulkUpdateResult
{
    /// <summary>
    /// How many rows were written
    /// </summary>
    public int Updated { get; set; }
    /// <summary>
    /// What changed on every one of them, named, so the edit can be told back to the person
    /// </summary>
    public string Applied { get; set; } = string.Empty;
    /// <summary>
    /// The rows as they were persisted, with the signs the categories forced
    /// </summary>
    public TransactionResponse[] Rows { get; set; } = [];
}
