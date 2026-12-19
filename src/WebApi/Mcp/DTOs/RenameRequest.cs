namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// One row and the text it is to carry. There is no inference here on purpose: the sibling of
/// this shape computes the text from a label and a date, and this one exists for every case where
/// computing it would guess — a culture that renders months in another language, a counter over a
/// selection that is not the whole series, a text that is not a series at all
/// </summary>
public record RenameRequest
{
    /// <summary>
    /// Row to rename. A leg of a transfer renames the pair
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// The text the row is to carry, exactly as sent. Required, like every description
    /// </summary>
    public string Description { get; set; } = string.Empty;
}
