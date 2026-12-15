namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// One entry of a bulk write: a transaction plus the id it is writing over. It is a replacement
/// like the single write, so an existing id must carry every field it wants to keep
/// </summary>
public record TransactionBulkRequest : TransactionRequest
{
    /// <summary>
    /// 0 creates a new transaction, an existing id replaces that one
    /// </summary>
    public long Id { get; set; }
}
