namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// Statement import: reads a bank file and answers with the transactions it contains.
/// Nothing is written and nothing is deduplicated
/// </summary>
[McpServerToolType]
public class ImportTools(ManagerCache managers, AccountWriteLock locks) : AccountToolsBase(managers, locks)
{
    [McpServerTool(Name = "parse_statement", Title = "Read a bank statement into transactions", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Parses an OFX or MT940 statement and answers the rows it holds, in the very shape
        save_transaction takes. NOTHING IS STORED: if you do not call save_transaction for a row,
        it did not happen. Nothing is deduplicated either — every row carries the bank's own
        'externalIdentifier' (OFX only), so search the wallet over the statement's period first
        and drop the rows whose id is already there. The two default categories are picked by the
        sign the bank gave each row and each must sit on its own side of 'isExpense'; send 0 for
        both to leave the rows uncategorised, and then categorise them before saving, since a
        transaction with no category is refused. Content is the file itself, base64 encoded,
        up to 512 KB.
        """)]
    public StatementParseResult ParseStatement(ClaimsPrincipal? user,
        StatementFormat format,
        [Description("The statement file, base64 encoded")] string contentBase64,
        [Description("Wallet these movements belong to")] long walletId,
        [Description("Category for the rows that came in positive, 0 for none. Must not be an expense")] long defaultIncomeCategoryId = 0,
        [Description("Category for the rows that came in negative, 0 for none. Must be an expense")] long defaultExpenseCategoryId = 0)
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

        var manager = Read(user);
        var rejection = StatementImport.Validate(manager, walletId, defaultIncomeCategoryId, defaultExpenseCategoryId);
        if (rejection is not null) throw new InvalidOperationException(rejection);

        var rows = format switch
        {
            StatementFormat.Ofx => fromOfx(bytes, walletId, defaultIncomeCategoryId, defaultExpenseCategoryId),
            StatementFormat.Mt940 => fromMt940(bytes, walletId, defaultIncomeCategoryId, defaultExpenseCategoryId),
            _ => throw new InvalidOperationException($"Unknown statement format '{format}'"),
        };

        return new StatementParseResult
        {
            Count = rows.Length,
            Note = "Nothing was stored. Dedupe against what the wallet already holds, then call save_transaction for each row you keep",
            Rows = rows,
        };
    }

    [McpServerTool(Name = "find_duplicates", Title = "Which parsed rows are already in", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Sorts the rows of a parsed statement into three piles before anything is written: new, already
        stored, and repeated inside the batch itself (two statements with overlapping ranges carry the
        same movement twice). Nothing in this service deduplicates, and posting a row twice creates
        two expenses that no report will ever tell apart — so run this between parse_statement and
        save_transaction, and create only the rows that came back 'New'. The match is the bank's own
        'externalIdentifier' when the format carries one, which is exact; otherwise a fingerprint of
        date, value and description, which is a guess and will flag a genuinely repeated purchase —
        read the matched transaction before dropping a row on that basis alone.
        """)]
    public DuplicateScanResult FindDuplicates(ClaimsPrincipal? user,
        [Description("Wallet the rows would be created on")] long walletId,
        [Description("The rows parse_statement answered with")] TransactionRequest[] rows)
    {
        var manager = Read(user);
        if (manager.GetWallets().All(o => o.Id != walletId)) throw new InvalidOperationException($"Invalid Wallet Id: {walletId}");

        var dates = rows.Select(dateOf).ToArray();
        // Widened: a bank can post a movement a day or two after the date it carries
        var from = (dates.Length == 0 ? DateTime.UtcNow : dates.Min()).Date.AddDays(-marginDays);
        var to = (dates.Length == 0 ? DateTime.UtcNow : dates.Max()).Date.AddDays(marginDays + 1).AddTicks(-1);

        var stored = manager.GetTransactionsBy(walletId, null, null, Manager.SearchTransactionsDate.EffectiveDate, from, to).ToArray();
        var storedByIdentifier = stored.Where(o => !string.IsNullOrWhiteSpace(o.ExternalIdentifier))
                                       .GroupBy(o => o.ExternalIdentifier!, StringComparer.OrdinalIgnoreCase)
                                       .ToDictionary(o => o.Key, o => o.First().Id, StringComparer.OrdinalIgnoreCase);
        var storedByFingerprint = stored.GroupBy(o => fingerprintOf(o.EffectiveDate, o.EffectiveValue, o.Description))
                                        .ToDictionary(o => o.Key, o => o.First().Id);

        var seenIdentifiers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenFingerprints = new HashSet<string>();
        var verdicts = new List<DuplicateScanRow>(rows.Length);

        for (var index = 0; index < rows.Length; index++)
        {
            var row = rows[index];
            var date = dateOf(row);
            var value = row.Status == Tables.Transac.PaymentStatus.Paid ? row.PaidValue : row.DueValue;
            var identifier = string.IsNullOrWhiteSpace(row.ExternalIdentifier) ? null : row.ExternalIdentifier!.Trim();
            var fingerprint = fingerprintOf(date, value, row.Description);

            var verdict = new DuplicateScanRow
            {
                Index = index,
                Description = row.Description,
                Date = date,
                Value = value,
                ExternalIdentifier = identifier,
                Verdict = DuplicateVerdict.New,
            };

            if (identifier is not null && storedByIdentifier.TryGetValue(identifier, out var byIdentifier))
            {
                verdict.Verdict = DuplicateVerdict.Stored;
                verdict.MatchedTransactionId = byIdentifier;
                verdict.MatchedBy = "externalIdentifier";
            }
            else if (storedByFingerprint.TryGetValue(fingerprint, out var byFingerprint))
            {
                verdict.Verdict = DuplicateVerdict.Stored;
                verdict.MatchedTransactionId = byFingerprint;
                verdict.MatchedBy = "fingerprint";
            }
            else if ((identifier is not null && !seenIdentifiers.Add(identifier)) | !seenFingerprints.Add(fingerprint))
            {
                verdict.Verdict = DuplicateVerdict.RepeatedInBatch;
                verdict.MatchedBy = identifier is not null ? "externalIdentifier" : "fingerprint";
            }

            verdicts.Add(verdict);
        }

        return new DuplicateScanResult
        {
            WalletId = walletId,
            Checked = rows.Length,
            NewCount = verdicts.Count(o => o.Verdict == DuplicateVerdict.New),
            StoredCount = verdicts.Count(o => o.Verdict == DuplicateVerdict.Stored),
            RepeatedInBatchCount = verdicts.Count(o => o.Verdict == DuplicateVerdict.RepeatedInBatch),
            ComparedFrom = from,
            ComparedTo = to,
            Rows = [.. verdicts],
        };
    }

    /// <summary>
    /// How far around the batch stored movements are looked for
    /// </summary>
    private const int marginDays = 3;

    /// <summary>
    /// The date a parsed row would land on: an imported row is paid, so both of its dates are the
    /// posted one
    /// </summary>
    private static DateTime dateOf(TransactionRequest row)
        => row.Status == Tables.Transac.PaymentStatus.Paid ? row.PaymentDate : row.DueDate;

    /// <summary>
    /// The second layer of the match, for formats that carry no id of their own: the same day, the
    /// same amount and the same description are the same movement
    /// </summary>
    private static string fingerprintOf(DateTime date, decimal value, string? description)
        => $"{date:yyyyMMdd}|{value:0.##}|{SeriesLabel.Strip(description).ToUpperInvariant()}";

    /// <summary>
    /// Rows of an OFX statement, bank or card, in the XML form and in the older SGML one
    /// </summary>
    private static TransactionRequest[] fromOfx(byte[] bytes, long walletId, long incomeCategoryId, long expenseCategoryId)
    {
        var ofx = OfxFile.FromXML(StatementImport.ReadText(bytes))
            ?? throw new InvalidOperationException("File is not an OFX statement");

        return [.. TransactionImporter.FromOFX(ofx, walletId, incomeCategoryId, expenseCategoryId).Select(TransactionRequest.From)];
    }

    /// <summary>
    /// Rows of an MT940 statement, where a 'D' mark is what makes a value negative
    /// </summary>
    private static TransactionRequest[] fromMt940(byte[] bytes, long walletId, long incomeCategoryId, long expenseCategoryId)
    {
        var statement = MT940Parser.FromLines(StatementImport.ReadLines(bytes));

        return [.. TransactionImporter.FromMT940(statement, walletId, incomeCategoryId, expenseCategoryId).Select(TransactionRequest.From)];
    }
}
