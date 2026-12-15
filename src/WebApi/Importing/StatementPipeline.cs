namespace Simple.Finance.WebApi.Importing;

/// <summary>
/// Reading a statement, scanning it against what a wallet already holds, and shaping the answer —
/// the part both surfaces share. The upload endpoint carries the bytes and the MCP tools carry the
/// decisions, and a rule written twice is a rule that drifts: the fingerprint that tells a duplicate
/// apart has to be the same one on both doors, or the same file answers differently depending on
/// which one it came through
/// </summary>
internal static class StatementPipeline
{
    /// <summary>
    /// How far around the batch stored movements are looked for. A bank can post a movement a few
    /// days after the date it carries
    /// </summary>
    private const int marginDays = 3;

    /// <summary>
    /// The file as bytes, refusing what is not base64, is empty, or is too big to be a statement
    /// </summary>
    public static byte[] Decode(string contentBase64)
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

        return Accept(bytes);
    }

    /// <summary>
    /// The upload as it will be parsed, refusing an empty file and one past the cap
    /// </summary>
    public static byte[] Accept(byte[] bytes)
    {
        if (bytes.Length == 0) throw new ArgumentException("Statement is empty");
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
    public static (Tables.Transac[] rows, List<string> warnings) Parse(StatementFormat format,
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
    public static ImportedRow[] Scan(Manager manager, long walletId, Tables.Transac[] rows)
    {
        var (from, to) = Window(rows);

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
    /// The rows as they will be stored. Callers send values positive and the category decides the
    /// sign on save, so a scan over what was sent would compare an expense typed as +120 against
    /// the -120 already in the wallet and call it new. Rows with no category keep what was sent,
    /// which is what a parsed statement carries
    /// </summary>
    public static Tables.Transac[] Signed(Manager manager, Tables.Transac[] rows)
    {
        var categories = manager.GetCategories().ToDictionary(o => o.Id);

        foreach (var row in rows)
        {
            if (!categories.TryGetValue(row.CategoryId, out var category)) continue;

            var sign = category.IsExpense ? -1 : 1;
            row.DueValue = Math.Abs(row.DueValue) * sign;
            row.PaidValue = Math.Abs(row.PaidValue) * sign;
        }

        return rows;
    }

    /// <summary>
    /// The same answer for a staged read and for a write, so a caller reads one shape either way
    /// </summary>
    public static StatementImportResult ResultOf(long walletId,
                                                 Tables.Transac[] rows,
                                                 ImportedRow[] verdicts,
                                                 IEnumerable<string> warnings,
                                                 int saved,
                                                 string? stagingId,
                                                 bool includeRows = true) => new()
                                                 {
                                                     WalletId = walletId,
                                                     StagingId = stagingId,
                                                     Parsed = rows.Length,
                                                     New = verdicts.Count(o => o.Verdict == DuplicateVerdict.New),
                                                     Stored = verdicts.Count(o => o.Verdict == DuplicateVerdict.Stored),
                                                     RepeatedInBatch = verdicts.Count(o => o.Verdict == DuplicateVerdict.RepeatedInBatch),
                                                     Skipped = verdicts.Count(o => o.Verdict == DuplicateVerdict.Skipped),
                                                     Saved = saved,
                                                     Warnings = [.. warnings],
                                                     Rows = includeRows ? verdicts : null,
                                                 };

    /// <summary>
    /// Window of stored movements a batch is compared against, widened by a few days because a bank
    /// can post a movement later than the date it carries
    /// </summary>
    public static (DateTime from, DateTime to) Window(Tables.Transac[] rows)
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
