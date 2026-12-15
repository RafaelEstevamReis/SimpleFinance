namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// Which thread to follow out of one transaction when asking "and the others?"
/// </summary>
public enum SimilarBy
{
    /// <summary>
    /// The same bill across months: same category and the same description once the series label
    /// ('(3/12)', '(Mar/2026)') is stripped. This is where a trend is visible
    /// </summary>
    SameBill,
    /// <summary>
    /// Everything on the same category, whatever it was called
    /// </summary>
    SameCategory,
    /// <summary>
    /// Everything with the same counterparty, across categories and wallets: what one person or
    /// company has cost. Refused when the row has no counterparty
    /// </summary>
    SameCounterparty,
}
