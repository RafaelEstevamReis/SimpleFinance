namespace Simple.Finance.WebApi.Importing;

/// <summary>
/// A statement that was read and scanned but not written yet. It lives in memory, never in the
/// finance database: staging a draft as real rows and reversing the ones the person rejects would
/// leave the change log telling the story of the import instead of the story of the money
/// </summary>
internal record StagedImport
{
    /// <summary>
    /// Wallet the rows would be written to
    /// </summary>
    public long WalletId { get; set; }
    /// <summary>
    /// The rows as the importer built them, in file order
    /// </summary>
    public Tables.Transac[] Rows { get; set; } = [];
    /// <summary>
    /// What the duplicate scan concluded about each of them, in the same order
    /// </summary>
    public ImportedRow[] Verdicts { get; set; } = [];
}
