namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// A statement of one wallet over a window: the opening balance, the movements in order, and the
/// balance after each one. Because it is seeded with a real opening figure and holds a single
/// wallet, the running figure is a Balance — a running total seeded at zero would only be a Net
/// </summary>
public record WalletStatementResult
{
    /// <summary>
    /// The wallet this statement belongs to
    /// </summary>
    public long WalletId { get; set; }
    /// <summary>
    /// Name of the wallet
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Currency of every figure here, which is the wallet's own
    /// </summary>
    public string Currency { get; set; } = string.Empty;
    /// <summary>
    /// First instant of the window, UTC
    /// </summary>
    public DateTime Start { get; set; }
    /// <summary>
    /// Last instant of the window, UTC
    /// </summary>
    public DateTime End { get; set; }
    /// <summary>
    /// Balance the wallet carried into the window: what was settled before it started
    /// </summary>
    public decimal OpeningBalance { get; set; }
    /// <summary>
    /// Balance after the last row of the window
    /// </summary>
    public decimal ClosingBalance { get; set; }
    /// <summary>
    /// How many rows the window held before any cut
    /// </summary>
    public int Matched { get; set; }
    /// <summary>
    /// True when rows were left out, meaning the closing balance below is the one of the last row
    /// that travelled and not of the window
    /// </summary>
    public bool Truncated { get; set; }
    /// <summary>
    /// What to do about a truncated statement, null when nothing was cut
    /// </summary>
    public string? Note { get; set; }
    /// <summary>
    /// The movements, oldest first by effective date, with ties broken by id
    /// </summary>
    public StatementRow[] Rows { get; set; } = [];
}
