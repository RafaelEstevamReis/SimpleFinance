namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// What a rename actually did. The two counts are deliberately both here: twelve ids of a
/// transfer series are twenty-four rows on disk, and a caller that only sees its own number
/// would never learn that
/// </summary>
public record RenameResult
{
    /// <summary>
    /// How many rows were named by the caller, after collapsing a pair whose two legs were sent
    /// </summary>
    public int Requested { get; set; }
    /// <summary>
    /// How many rows were written: a transfer counts two, since both legs carry the text
    /// </summary>
    public int Written { get; set; }
    /// <summary>
    /// The rows, in the order they were written
    /// </summary>
    public RenamedRow[] Rows { get; set; } = [];
}
