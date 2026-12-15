namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// A series after it was materialised: real, independent rows, one per installment. There is no
/// recurrence rule anywhere in this service — the rows ARE the series, which is why they show up
/// in the projection, the statement and the yearly report for free, and why one month can be
/// edited without touching the others
/// </summary>
public record InstallmentsResult
{
    /// <summary>
    /// How many rows were written
    /// </summary>
    public int Count { get; set; }
    /// <summary>
    /// What the whole series adds up to, signed by the category like every row of it
    /// </summary>
    public decimal TotalValue { get; set; }
    /// <summary>
    /// Value every row carries, except the one holding the remainder
    /// </summary>
    public decimal InstallmentValue { get; set; }
    /// <summary>
    /// Cents the division left over, 0 when it divided exactly. They were added to a single row
    /// rather than spread, so the series still sums to the total
    /// </summary>
    public decimal Remainder { get; set; }
    /// <summary>
    /// The rows themselves, in date order, with the series label already on their descriptions
    /// </summary>
    public TransactionResponse[] Rows { get; set; } = [];
}
