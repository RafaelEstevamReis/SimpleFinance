namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// Change events of a window. As with a transaction search, the answer is read into a context
/// window, so one that overflows the cap is cut and says so instead of flooding the caller
/// </summary>
public record ChangeLogSearchResult
{
    /// <summary>
    /// How many events the window held before the cap
    /// </summary>
    public int Matched { get; set; }
    /// <summary>
    /// True when events were left out, meaning the answer is not the whole window
    /// </summary>
    public bool Truncated { get; set; }
    /// <summary>
    /// What to do about a truncated answer, null when nothing was cut
    /// </summary>
    public string? Note { get; set; }
    /// <summary>
    /// The events, oldest first, each one a single write with the fields it touched
    /// </summary>
    public ChangeLogEntryResponse[] Entries { get; set; } = [];
}
