namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// The first screen in one answer: where the money is now, where it is heading inside a window, and
/// what is waiting for a decision. Everything is per wallet and per currency, because no total ever
/// crosses currencies
/// </summary>
public record OverviewResult
{
    /// <summary>
    /// When this was computed, UTC. "Now" for every balance here is the UTC instant, which near
    /// midnight is not the person's day
    /// </summary>
    public DateTime Now { get; set; }
    /// <summary>
    /// End of the window the projection and the upcoming pile were computed over
    /// </summary>
    public DateTime Until { get; set; }
    /// <summary>
    /// Every wallet, deleted ones included, with its committed and projected balance
    /// </summary>
    public OverviewWallet[] Wallets { get; set; } = [];
    /// <summary>
    /// Unpaid rows whose due date has already passed. They are in NO balance above: the projection
    /// assumes they did not happen, so report this pile beside it and never folded into it
    /// </summary>
    public OverviewBucket Overdue { get; set; } = new();
    /// <summary>
    /// Unpaid rows falling due between now and the end of the window — the ones the projection does
    /// count
    /// </summary>
    public OverviewBucket Upcoming { get; set; } = new();
}
