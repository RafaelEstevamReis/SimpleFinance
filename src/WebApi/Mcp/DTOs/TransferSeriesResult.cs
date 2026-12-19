namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// A monthly transfer series after it was materialised: real, independent pairs, one per month,
/// exactly as <see cref="InstallmentsResult"/> is for single transactions. There is no recurrence
/// rule anywhere in this service — the pairs ARE the series, so one month can be moved, settled
/// or renamed without touching the others
/// </summary>
public record TransferSeriesResult
{
    /// <summary>
    /// How many pairs were written
    /// </summary>
    public int Count { get; set; }
    /// <summary>
    /// What the whole series moves, positive: a transfer has no sign of its own, each leg does
    /// </summary>
    public decimal TotalValue { get; set; }
    /// <summary>
    /// Amount every month carries, except the one holding the remainder
    /// </summary>
    public decimal TransferValue { get; set; }
    /// <summary>
    /// Cents the division left over, 0 when it divided exactly. They were added to a single month
    /// rather than spread, so the series still sums to the total
    /// </summary>
    public decimal Remainder { get; set; }
    /// <summary>
    /// The months themselves, oldest first, one line per pair
    /// </summary>
    public TransferSeriesRow[] Pairs { get; set; } = [];
}
