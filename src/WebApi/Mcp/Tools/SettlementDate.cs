namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// Which date a settlement lands on
/// </summary>
public enum SettlementDate
{
    /// <summary>
    /// The row's own due date: reconciling after the fact, the expense stays on its month
    /// </summary>
    OnDueDate,
    /// <summary>
    /// Now, in UTC: the money is leaving today
    /// </summary>
    Today,
}
