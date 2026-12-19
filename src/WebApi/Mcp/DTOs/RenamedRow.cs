namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// One row after it was renamed. A transfer carries its sibling here because renaming one leg
/// writes both — the pair cannot hold two texts — and a row that was written without being asked
/// for has to be named, not implied
/// </summary>
public record RenamedRow
{
    /// <summary>
    /// The row that was asked for
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// The other leg of the transfer, written with the same text. 0 when the row is not a transfer
    /// </summary>
    public long SiblingId { get; set; }
    /// <summary>
    /// The text both of them now carry
    /// </summary>
    public string Description { get; set; } = string.Empty;
}
