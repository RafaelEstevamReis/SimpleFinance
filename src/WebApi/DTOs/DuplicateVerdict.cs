namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// What a scan concluded about one parsed row
/// </summary>
public enum DuplicateVerdict
{
    /// <summary>
    /// Nothing like it is stored and nothing like it came earlier in the same file: safe to create
    /// </summary>
    New,
    /// <summary>
    /// The wallet already holds this movement. Creating it would be a second copy of one expense
    /// </summary>
    Stored,
    /// <summary>
    /// An earlier row of this same batch is the same movement — two statements with overlapping
    /// ranges carry the same rows twice
    /// </summary>
    RepeatedInBatch,
    /// <summary>
    /// The caller left it out of the commit. Nothing was concluded about the row: it was new and
    /// stays unwritten
    /// </summary>
    Skipped,
}
