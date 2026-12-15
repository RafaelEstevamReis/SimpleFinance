namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// A statement read, scanned against what the wallet already holds and — when asked — written, all
/// without the rows having to travel out and back in. Read it as three piles plus whatever the file
/// itself got wrong
/// </summary>
public record StatementImportResult
{
    /// <summary>
    /// Wallet the rows belong to
    /// </summary>
    public long WalletId { get; set; }
    /// <summary>
    /// Handle of the batch kept on the server, to be written by commit_import. Null when the call
    /// already wrote, or when this answer IS the write
    /// </summary>
    public string? StagingId { get; set; }
    /// <summary>
    /// How many rows the file held
    /// </summary>
    public int Parsed { get; set; }
    /// <summary>
    /// How many had no match: the ones worth writing
    /// </summary>
    public int New { get; set; }
    /// <summary>
    /// How many the wallet already held
    /// </summary>
    public int Stored { get; set; }
    /// <summary>
    /// How many repeated an earlier row of the same file
    /// </summary>
    public int RepeatedInBatch { get; set; }
    /// <summary>
    /// How many rows the caller left out of the commit through 'skipIndexes'
    /// </summary>
    public int Skipped { get; set; }
    /// <summary>
    /// How many transactions this call actually wrote. 0 on a dry run, which is the default
    /// </summary>
    public int Saved { get; set; }
    /// <summary>
    /// What the file itself does not add up to: a row whose type and sign disagree, a row with no
    /// description, a category left at 0. They are warnings and not refusals — read them before
    /// committing
    /// </summary>
    public string[] Warnings { get; set; } = [];
    /// <summary>
    /// One entry per row of the file, in order. Null when the caller asked only for the counts —
    /// an empty list would read as a statement with nothing in it
    /// </summary>
    public ImportedRow[]? Rows { get; set; }
}
