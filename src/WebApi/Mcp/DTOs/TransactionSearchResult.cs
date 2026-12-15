namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// Rows of a search, with what the window actually held. Unlike the HTTP API, which answers
/// every row, a tool result is read into a context window, so a search that overflows the cap
/// is cut and says so instead of flooding the caller
/// </summary>
public record TransactionSearchResult
{
    /// <summary>
    /// How many rows matched the search before the cap
    /// </summary>
    public int Matched { get; set; }
    /// <summary>
    /// True when rows were left out, meaning the answer is not the whole window
    /// </summary>
    public bool Truncated { get; set; }
    /// <summary>
    /// What to do about a truncated answer, null when nothing was cut
    /// </summary>
    public string? Note { get; set; }
    /// <summary>
    /// The rows that were kept, at most the cap, in the order the search asked for
    /// </summary>
    public TransactionResponse[] Rows { get; set; } = [];
}
