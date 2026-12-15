namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// Rows parsed out of a statement file. Nothing was stored: they are candidates in the very
/// shape save_transaction takes
/// </summary>
public record StatementParseResult
{
    /// <summary>
    /// How many rows the file yielded, before any deduplication the client does
    /// </summary>
    public int Count { get; set; }
    /// <summary>
    /// How to use these rows, since the import deduplicates nothing
    /// </summary>
    public string Note { get; set; } = string.Empty;
    /// <summary>
    /// The candidates themselves, each ready to be posted unchanged, all already Paid
    /// </summary>
    public TransactionRequest[] Rows { get; set; } = [];
}
