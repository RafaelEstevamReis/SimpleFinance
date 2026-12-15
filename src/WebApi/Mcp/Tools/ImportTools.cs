namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// Statement import. Unlike the HTTP surface, which parses and hands the rows back for a client to
/// store, this reads, scans and writes in one call: a statement that travels out to the caller and
/// back in again is the most expensive thing an agent can do with this service
/// </summary>
[McpServerToolType]
public class ImportTools(ManagerCache managers, AccountWriteLock locks, StagingCache staging) : AccountToolsBase(managers, locks)
{
    /// <summary>
    /// How far around the batch stored movements are looked for
    /// </summary>
    private const int marginDays = 3;

    [McpServerTool(Name = "import_statement", Title = "Read a statement and write what is new", Destructive = false, OpenWorld = false)]
    [Description("""
        Parses an OFX or MT940 statement (base64, up to 512 KB) and scans it against what the wallet
        already holds: new rows, rows it already has, and rows the file repeats. With 'commit' false
        — the default — nothing is written and the batch is KEPT ON THE SERVER for 20 minutes under
        'stagingId': call commit_import with that handle to write it, so the statement never travels
        twice and no draft ever reaches the change log. With 'commit' true it writes straight away.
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
        var bytes = decode(contentBase64);
        var manager = Read(user);

        var rejection = StatementImport.Validate(manager, walletId, defaultIncomeCategoryId, defaultExpenseCategoryId);
        if (rejection is not null) throw new InvalidOperationException(rejection);

        var (rows, warnings) = parse(format, bytes, walletId, defaultIncomeCategoryId, defaultExpenseCategoryId);
        var verdicts = scan(manager, walletId, rows);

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

        return resultOf(walletId, rows, verdicts, warnings, saved, stagingId);
    }

    [McpServerTool(Name = "commit_import", Title = "Write a staged statement", Destructive = false, OpenWorld = false)]
    [Description("""
        Writes the rows a staged import called new, without the file being sent again. 'skipIndexes'
        drops rows by the index they carry on the staged answer — that is how a row you decided
        against, or one the warnings flagged, stays out. The handle is spent by this call, and
        expires on its own after 20 minutes; after either, read the statement again.
        """)]
    public StatementImportResult CommitImport(ClaimsPrincipal? user,
        [Description("The 'stagingId' of the import to write")] string stagingId,
        [Description("Indexes of staged rows to leave out, empty to write every new one")] int[]? skipIndexes = null)
    {
        var staged = staging.Take(KeyOf(user), stagingId);
        var skip = new HashSet<int>(skipIndexes ?? []);

        foreach (var row in staged.Verdicts.Where(o => skip.Contains(o.Index) && o.Verdict == DuplicateVerdict.New))
        {
            row.Verdict = DuplicateVerdict.RepeatedInBatch;
            row.MatchedBy = "skipped by the caller";
        }

        var saved = write(user, staged.Rows, staged.Verdicts);

        return resultOf(staged.WalletId, staged.Rows, staged.Verdicts, [], saved, null);
    }

    /// <summary>
    /// The same answer for a staged read and for a write, so a caller reads one shape either way
    /// </summary>
    private static StatementImportResult resultOf(long walletId,
                                                  Tables.Transac[] rows,
                                                  ImportedRow[] verdicts,
                                                  IEnumerable<string> warnings,
                                                  int saved,
                                                  string? stagingId) => new()
    {
        WalletId = walletId,
        StagingId = stagingId,
        Parsed = rows.Length,
        New = verdicts.Count(o => o.Verdict == DuplicateVerdict.New),
        Stored = verdicts.Count(o => o.Verdict == DuplicateVerdict.Stored),
        RepeatedInBatch = verdicts.Count(o => o.Verdict == DuplicateVerdict.RepeatedInBatch),
        Saved = saved,
        Warnings = [.. warnings],
        Rows = verdicts,
    };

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
        var bytes = decode(contentBase64);
        var manager = Read(user);

        var rejection = StatementImport.Validate(manager, walletId, defaultIncomeCategoryId, defaultExpenseCategoryId);
        if (rejection is not null) throw new InvalidOperationException(rejection);

        var (rows, _) = parse(format, bytes, walletId, defaultIncomeCategoryId, defaultExpenseCategoryId);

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
        or that you edited after parsing. Dedupe with the dates you are going to save, not the ones
        the bank sent: the comparison window comes from the rows you pass.
        """)]
    public DuplicateScanResult FindDuplicates(ClaimsPrincipal? user,
        [Description("Wallet the rows would be created on")] long walletId,
        [Description("The rows to scan")] TransactionRequest[] rows)
    {
        var manager = Read(user);
        if (manager.GetWallets().All(o => o.Id != walletId)) throw new InvalidOperationException($"Invalid Wallet Id: {walletId}");

        var candidates = rows.Select(o => o.ToTable(0)).ToArray();
        var verdicts = scan(manager, walletId, candidates);
        var (from, to) = windowOf(candidates);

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
    /// The file as bytes, refusing what is not base64, is empty, or is too big to be a statement
    /// </summary>
    private static byte[] decode(string contentBase64)
    {
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(contentBase64);
        }
        catch (FormatException)
        {
            throw new ArgumentException("'contentBase64' is not valid base64");
        }

        if (bytes.Length == 0) throw new ArgumentException("'contentBase64' is empty");
        if (bytes.Length > StatementImport.MaxFileSize)
        {
            throw new ArgumentException($"Statement is larger than {StatementImport.MaxFileSize} bytes");
        }

        return bytes;
    }

    /// <summary>
    /// The rows of a statement, plus what the file itself got wrong. The parser trusts the sign of
    /// the amount, which is what the OFX specification signs; a row whose declared type disagrees
    /// with it is reported rather than silently flipped, because the sign is what every balance uses
    /// </summary>
    private static (Tables.Transac[] rows, List<string> warnings) parse(StatementFormat format,
                                                                        byte[] bytes,
                                                                        long walletId,
                                                                        long incomeCategoryId,
                                                                        long expenseCategoryId)
    {
        var warnings = new List<string>();

        if (format == StatementFormat.Mt940)
        {
            var statement = MT940Parser.FromLines(StatementImport.ReadLines(bytes));
            var parsed = TransactionImporter.FromMT940(statement, walletId, incomeCategoryId, expenseCategoryId).ToArray();

            if (parsed.All(o => string.IsNullOrWhiteSpace(o.ExternalIdentifier)))
            {
                warnings.Add("MT940 carries no transaction id, so duplicates are matched by date, value and description only");
            }

            return (parsed, warnings);
        }

        var ofx = OfxFile.FromXML(StatementImport.ReadText(bytes))
            ?? throw new InvalidOperationException("File is not an OFX statement");

        var mismatched = ofx.GetAllAccountTransactions()
                            .Union(ofx.GetAllCreditTransactions())
                            .Where(o => (string.Equals(o.TransactionType, "DEBIT", StringComparison.OrdinalIgnoreCase) && o.Ammount > 0)
                                     || (string.Equals(o.TransactionType, "CREDIT", StringComparison.OrdinalIgnoreCase) && o.Ammount < 0))
                            .ToArray();

        foreach (var row in mismatched)
        {
            warnings.Add($"'{row.Name ?? row.Memo}' is declared {row.TransactionType} but carries {row.Ammount:0.##}: the sign was kept, check the side it landed on");
        }

        return ([.. TransactionImporter.FromOFX(ofx, walletId, incomeCategoryId, expenseCategoryId)], warnings);
    }

    /// <summary>
    /// The verdict on every row: the wallet's own movements around the batch are indexed by the
    /// bank's id and by a fingerprint, and the batch is then walked in order, so a row repeating an
    /// earlier one of the same file is told apart from one the wallet already holds
    /// </summary>
    private static ImportedRow[] scan(Manager manager, long walletId, Tables.Transac[] rows)
    {
        var (from, to) = windowOf(rows);

        var stored = manager.GetTransactionsBy(walletId, null, null, Manager.SearchTransactionsDate.EffectiveDate, from, to).ToArray();
        var storedByIdentifier = stored.Where(o => !string.IsNullOrWhiteSpace(o.ExternalIdentifier))
                                       .GroupBy(o => o.ExternalIdentifier!, StringComparer.OrdinalIgnoreCase)
                                       .ToDictionary(o => o.Key, o => o.First().Id, StringComparer.OrdinalIgnoreCase);
        var storedByFingerprint = stored.GroupBy(o => fingerprintOf(o.EffectiveDate, o.EffectiveValue, o.Description))
                                        .ToDictionary(o => o.Key, o => o.First().Id);

        var seenIdentifiers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenFingerprints = new HashSet<string>();
        var verdicts = new List<ImportedRow>(rows.Length);

        for (var index = 0; index < rows.Length; index++)
        {
            var row = rows[index];
            var identifier = string.IsNullOrWhiteSpace(row.ExternalIdentifier) ? null : row.ExternalIdentifier!.Trim();
            var fingerprint = fingerprintOf(row.EffectiveDate, row.EffectiveValue, row.Description);

            var verdict = new ImportedRow
            {
                Index = index,
                Date = row.EffectiveDate,
                Text = row.Description,
                Value = row.EffectiveValue,
                Verdict = DuplicateVerdict.New,
            };

            if (identifier is not null && storedByIdentifier.TryGetValue(identifier, out var byIdentifier))
            {
                verdict.Verdict = DuplicateVerdict.Stored;
                verdict.TransactionId = byIdentifier;
                verdict.MatchedBy = "externalIdentifier";
            }
            else if (storedByFingerprint.TryGetValue(fingerprint, out var byFingerprint))
            {
                verdict.Verdict = DuplicateVerdict.Stored;
                verdict.TransactionId = byFingerprint;
                verdict.MatchedBy = "fingerprint";
            }
            else if ((identifier is not null && !seenIdentifiers.Add(identifier)) | !seenFingerprints.Add(fingerprint))
            {
                verdict.Verdict = DuplicateVerdict.RepeatedInBatch;
                verdict.MatchedBy = identifier is not null ? "externalIdentifier" : "fingerprint";
            }

            verdicts.Add(verdict);
        }

        return [.. verdicts];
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

    /// <summary>
    /// Window of stored movements a batch is compared against, widened by a few days because a bank
    /// can post a movement later than the date it carries
    /// </summary>
    private static (DateTime from, DateTime to) windowOf(Tables.Transac[] rows)
    {
        if (rows.Length == 0) return (DateTime.UtcNow.Date, DateTime.UtcNow.Date.AddDays(1).AddTicks(-1));

        var from = rows.Min(o => o.EffectiveDate).Date.AddDays(-marginDays);
        var to = rows.Max(o => o.EffectiveDate).Date.AddDays(marginDays + 1).AddTicks(-1);

        return (from, to);
    }

    /// <summary>
    /// The second layer of the match, for formats that carry no id of their own: the same day, the
    /// same amount and the same description are the same movement
    /// </summary>
    private static string fingerprintOf(DateTime date, decimal value, string? description)
        => $"{date:yyyyMMdd}|{value:0.##}|{SeriesLabel.Strip(description).ToUpperInvariant()}";
}
