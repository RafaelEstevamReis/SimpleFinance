namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// Statement import. Unlike the HTTP surface, which parses and hands the rows back for a client to
/// store, this reads, scans and writes in one call: a statement that travels out to the caller and
/// back in again is the most expensive thing an agent can do with this service
/// </summary>
[McpServerToolType]
public class ImportTools(ManagerCache managers, AccountWriteLock locks, StagingCache staging) : AccountToolsBase(managers, locks)
{
    [McpServerTool(Name = "import_statement", Title = "Read a statement and write what is new", Destructive = false, OpenWorld = false)]
    [Description("""
        Parses an OFX or MT940 statement (base64, up to 512 KB) and scans it against what the wallet
        already holds: new rows, rows it already has, and rows the file repeats. With 'commit' false
        — the default — nothing is written and the batch is KEPT ON THE SERVER for 20 minutes under
        'stagingId': call commit_import with that handle to write it, so the statement never travels
        twice and no draft ever reaches the change log. With 'commit' true it writes straight away.
        A file you can reach with a shell should go up through 'POST /api/import/{ofx|mt940}/staged'
        instead — multipart upload, same handle back, and the bytes never pass through you.
        Matching is the bank's 'externalIdentifier' when the format carries one (exact) or a
        fingerprint of date, value and description (a guess). The two default categories are picked
        by the sign of each row and each must sit on its own side of 'isExpense'; a row left at
        category 0 cannot be written. Read 'warnings' before committing.
        """)]
    public StatementImportResult ImportStatement(ClaimsPrincipal? user,
        StatementFormat format,
        [Description("The statement file, base64 encoded")] string contentBase64,
        [Description("Wallet these movements belong to")] long walletId,
        [Description("Category for the rows that came in positive, 0 for none. Must not be an expense")] long defaultIncomeCategoryId = 0,
        [Description("Category for the rows that came in negative, 0 for none. Must be an expense")] long defaultExpenseCategoryId = 0,
        [Description("False stages the batch and reports; true writes the new rows now")] bool commit = false)
    {
        var bytes = StatementPipeline.Decode(contentBase64);
        var manager = Read(user);

        var rejection = StatementImport.Validate(manager, walletId, defaultIncomeCategoryId, defaultExpenseCategoryId);
        if (rejection is not null) throw new InvalidOperationException(rejection);

        var (rows, warnings) = StatementPipeline.Parse(format, bytes, walletId, defaultIncomeCategoryId, defaultExpenseCategoryId);
        var verdicts = StatementPipeline.Scan(manager, walletId, rows);

        if (rows.Any(o => o.CategoryId == 0))
        {
            warnings.Add("Some rows carry no category and cannot be written: send the default pair, or create those rows one by one after classifying them");
        }

        var saved = commit ? write(user, rows, verdicts) : 0;
        var stagingId = commit ? null : staging.Put(KeyOf(user), new StagedImport
        {
            WalletId = walletId,
            Rows = rows,
            Verdicts = verdicts,
        });

        return StatementPipeline.ResultOf(walletId, rows, verdicts, warnings, saved, stagingId);
    }

    [McpServerTool(Name = "commit_import", Title = "Write a staged statement", Destructive = false, OpenWorld = false)]
    [Description("""
        Writes the rows a staged import called new, without the file being sent again. The handle
        comes from import_statement or from the upload endpoint. 'skipIndexes' drops rows by the
        index they carry on the staged answer — that is how a row you decided against, or one the
        warnings flagged, stays out. The handle is spent by this call, and expires on its own after
        20 minutes; after either, read the statement again.
        """)]
    public StatementImportResult CommitImport(ClaimsPrincipal? user,
        [Description("The 'stagingId' of the import to write")] string stagingId,
        [Description("Indexes of staged rows to leave out, empty to write every new one")] int[]? skipIndexes = null)
    {
        var staged = staging.Take(KeyOf(user), stagingId);
        var skip = new HashSet<int>(skipIndexes ?? []);

        foreach (var row in staged.Verdicts.Where(o => skip.Contains(o.Index) && o.Verdict == DuplicateVerdict.New))
        {
            row.Verdict = DuplicateVerdict.Skipped;
        }

        var saved = write(user, staged.Rows, staged.Verdicts);

        return StatementPipeline.ResultOf(staged.WalletId, staged.Rows, staged.Verdicts, [], saved, null);
    }

    [McpServerTool(Name = "parse_statement", Title = "Read a statement without touching the account", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Parses an OFX or MT940 statement into rows shaped like save_transaction and answers them,
        storing nothing and scanning nothing. Use it only when you must see or edit every row before
        it is written — import_statement does the same reading plus the duplicate scan and the write,
        without the rows travelling twice.
        """)]
    public StatementParseResult ParseStatement(ClaimsPrincipal? user,
        StatementFormat format,
        [Description("The statement file, base64 encoded")] string contentBase64,
        [Description("Wallet these movements belong to")] long walletId,
        [Description("Category for the rows that came in positive, 0 for none. Must not be an expense")] long defaultIncomeCategoryId = 0,
        [Description("Category for the rows that came in negative, 0 for none. Must be an expense")] long defaultExpenseCategoryId = 0)
    {
        var bytes = StatementPipeline.Decode(contentBase64);
        var manager = Read(user);

        var rejection = StatementImport.Validate(manager, walletId, defaultIncomeCategoryId, defaultExpenseCategoryId);
        if (rejection is not null) throw new InvalidOperationException(rejection);

        var (rows, _) = StatementPipeline.Parse(format, bytes, walletId, defaultIncomeCategoryId, defaultExpenseCategoryId);

        return new StatementParseResult
        {
            Count = rows.Length,
            Note = "Nothing was stored. import_statement does the same reading, the duplicate scan and the write in one call",
            Rows = [.. rows.Select(TransactionRequest.From)],
        };
    }

    [McpServerTool(Name = "find_duplicates", Title = "Which parsed rows are already in", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Sorts rows you already hold into new, already stored, and repeated inside the batch. It is
        the scan import_statement runs by itself, exposed for rows that did not come from a file —
        or that you edited after parsing. Values go in positive, as everywhere else; the scan signs
        them by their category before comparing. Dedupe with the dates you are going to save, not
        the ones the bank sent: the comparison window comes from the rows you pass.
        """)]
    public DuplicateScanResult FindDuplicates(ClaimsPrincipal? user,
        [Description("Wallet the rows would be created on")] long walletId,
        [Description("The rows to scan")] TransactionRequest[] rows)
    {
        var manager = Read(user);
        if (manager.GetWallets().All(o => o.Id != walletId)) throw new InvalidOperationException($"Invalid Wallet Id: {walletId}");

        var candidates = StatementPipeline.Signed(manager, [.. rows.Select(o => o.ToTable(0))]);
        var verdicts = StatementPipeline.Scan(manager, walletId, candidates);
        var (from, to) = StatementPipeline.Window(candidates);

        return new DuplicateScanResult
        {
            WalletId = walletId,
            Checked = rows.Length,
            NewCount = verdicts.Count(o => o.Verdict == DuplicateVerdict.New),
            StoredCount = verdicts.Count(o => o.Verdict == DuplicateVerdict.Stored),
            RepeatedInBatchCount = verdicts.Count(o => o.Verdict == DuplicateVerdict.RepeatedInBatch),
            ComparedFrom = from,
            ComparedTo = to,
            Rows = verdicts,
        };
    }

    /// <summary>
    /// Writes the rows the scan called new, in one connection, and stamps their ids back on the
    /// answer so the caller can act on them without searching for what it just created
    /// </summary>
    private int write(ClaimsPrincipal? user, Tables.Transac[] rows, ImportedRow[] verdicts)
    {
        var writing = verdicts.Where(o => o.Verdict == DuplicateVerdict.New).ToArray();
        if (writing.Length == 0) return 0;

        var toWrite = writing.Select(o => rows[o.Index]).ToArray();

        return Write(user, manager =>
        {
            manager.CreateUpdateBulkTransaction(toWrite);

            foreach (var row in writing) row.TransactionId = rows[row.Index].Id;

            return toWrite.Length;
        });
    }
}
