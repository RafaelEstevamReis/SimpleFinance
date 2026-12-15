namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// How a summary groups its rows
/// </summary>
public enum SummaryGroupBy
{
    /// <summary>
    /// One group per category: what the money was for, and where a budget is compared
    /// </summary>
    Category,
    /// <summary>
    /// One group per wallet: where the money moved, each in its own base currency
    /// </summary>
    Wallet,
    /// <summary>
    /// One group per counterparty, with the rows that carry nobody falling under id 0
    /// </summary>
    Counterparty,
    /// <summary>
    /// One group per 'yyyy-MM' of the chosen date, carrying no id
    /// </summary>
    Month,
}
