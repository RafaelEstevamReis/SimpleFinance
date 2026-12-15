namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// Category by month over a year — the report that is half actual and half committed. It counts
/// what was paid and what is still ahead, and deliberately leaves out what is overdue: a due date
/// that passed with no money moving is treated as an event that did not happen
/// </summary>
public record CategoryMatrixResult
{
    /// <summary>
    /// The year the twelve columns belong to
    /// </summary>
    public int Year { get; set; }
    /// <summary>
    /// Wallet the matrix was narrowed to, 0 when it covers every wallet
    /// </summary>
    public long WalletId { get; set; }
    /// <summary>
    /// What was left out of every figure, spelled out so the numbers can be defended
    /// </summary>
    public string Excluded { get; set; } = string.Empty;
    /// <summary>
    /// One line per category and currency, biggest magnitude first inside each currency
    /// </summary>
    public CategoryMatrixRow[] Rows { get; set; } = [];
    /// <summary>
    /// The bottom line, one per currency
    /// </summary>
    public CategoryMatrixTotals[] Totals { get; set; } = [];
}
