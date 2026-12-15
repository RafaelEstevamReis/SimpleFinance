namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// The bottom line of the matrix for one currency: what every category adds up to, month by month
/// </summary>
public record CategoryMatrixTotals
{
    /// <summary>
    /// Currency of every figure in this line
    /// </summary>
    public string Currency { get; set; } = string.Empty;
    /// <summary>
    /// Twelve figures, January first: income and expenses netted, so this is the month's result
    /// and not its spending
    /// </summary>
    public decimal[] Months { get; set; } = [];
    /// <summary>
    /// Sum of the twelve
    /// </summary>
    public decimal Total { get; set; }
}
