namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// How a materialised series names itself. The label lives in the description so it travels into
/// every view with no extra column and no join, and the form is picked by intent, not by taste
/// </summary>
public enum InstallmentLabel
{
    /// <summary>
    /// '(3/12)' — a purchase split into a known number of installments, where the POSITION is the
    /// information: it says how much is left
    /// </summary>
    Numbered,
    /// <summary>
    /// '(Mar/2026)' — a standing bill that simply repeats, where there is no meaningful position
    /// and the PERIOD is what matters. '(3/12)' on an electricity bill tells the person nothing
    /// </summary>
    Periodic,
    /// <summary>
    /// No label: every row carries the description exactly as sent
    /// </summary>
    None,
}
