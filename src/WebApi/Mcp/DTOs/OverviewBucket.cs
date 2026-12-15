namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// A pile of unpaid rows the person has to decide about, summarized. Only counts and totals travel:
/// ask for the rows themselves when the person wants to act on them
/// </summary>
public record OverviewBucket
{
    /// <summary>
    /// How many unpaid rows are in the pile
    /// </summary>
    public int Count { get; set; }
    /// <summary>
    /// What they add up to, one entry per currency
    /// </summary>
    public CurrencyTotal[] Totals { get; set; } = [];
    /// <summary>
    /// Due date of the oldest row of the pile, null when it is empty
    /// </summary>
    public DateTime? FirstDueDate { get; set; }
    /// <summary>
    /// Due date of the newest row of the pile, null when it is empty
    /// </summary>
    public DateTime? LastDueDate { get; set; }
}
