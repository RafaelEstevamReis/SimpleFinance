namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// One group of a summary. The currency is part of the group because two currencies are
/// never summed together, so a group is always a single currency
/// </summary>
public record SummaryGroup
{
    /// <summary>
    /// Id of the category, wallet or counterparty, 0 when the rows carry none.
    /// Always 0 when grouping by month
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// Name of the group: the record's name, or 'yyyy-MM' when grouping by month
    /// </summary>
    public string Label { get; set; } = string.Empty;
    /// <summary>
    /// Currency of this group, always the base currency of the wallet the rows sit in
    /// </summary>
    public string Currency { get; set; } = string.Empty;
    /// <summary>
    /// Sum of the effective values of the group, signed as the rows are:
    /// expenses negative, income positive
    /// </summary>
    public decimal Total { get; set; }
    /// <summary>
    /// How many transactions were summed into this group
    /// </summary>
    public int Count { get; set; }
}
