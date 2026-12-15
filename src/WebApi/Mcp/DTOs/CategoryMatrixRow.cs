namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// One category across a year, in one currency: twelve monthly figures and their sum.
/// A category whose rows sit on wallets of two currencies appears once per currency
/// </summary>
public record CategoryMatrixRow
{
    /// <summary>
    /// The category these figures belong to, 0 for the rows that carry none
    /// </summary>
    public long CategoryId { get; set; }
    /// <summary>
    /// Name of the category, '(no category)' when the rows carry none
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// True when the category is an expense, which is also why its figures are negative
    /// </summary>
    public bool IsExpense { get; set; }
    /// <summary>
    /// Currency of every figure in this row, taken from the wallet each movement sits in
    /// </summary>
    public string Currency { get; set; } = string.Empty;
    /// <summary>
    /// Twelve figures, January first, signed as the rows are
    /// </summary>
    public decimal[] Months { get; set; } = [];
    /// <summary>
    /// Sum of the twelve
    /// </summary>
    public decimal Total { get; set; }
}
