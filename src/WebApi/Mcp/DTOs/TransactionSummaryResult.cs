namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// Totals computed on the server, so a year of rows does not have to travel to be added up
/// </summary>
public record TransactionSummaryResult
{
    /// <summary>
    /// The cut the totals were computed over: what each group stands for
    /// </summary>
    public SummaryGroupBy GroupBy { get; set; }
    /// <summary>
    /// Which date of the rows the window was applied to, and the one Month groups by
    /// </summary>
    public Manager.SearchTransactionsDate DateType { get; set; }
    /// <summary>
    /// UTC start of the window the totals cover, on the chosen date
    /// </summary>
    public DateTime Start { get; set; }
    /// <summary>
    /// UTC end of the window the totals cover, on the chosen date
    /// </summary>
    public DateTime End { get; set; }
    /// <summary>
    /// How many rows were summed, after the exclusions
    /// </summary>
    public int Rows { get; set; }
    /// <summary>
    /// What was left out of the totals
    /// </summary>
    public string Excluded { get; set; } = string.Empty;
    /// <summary>
    /// Groups, largest magnitude first inside each currency
    /// </summary>
    public SummaryGroup[] Groups { get; set; } = [];
}
