namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// Renaming rows, and nothing else. It exists because every write underneath is a full
/// replacement: to fix a text through save_transaction or update_transfer the caller has to send
/// the values, the dates and the status back, and whatever it reconstructs wrong is written over
/// good data. Here the row is read and only its description changes
/// </summary>
[McpServerToolType]
public class RenameTools(ManagerCache managers, AccountWriteLock locks) : AccountToolsBase(managers, locks)
{
    /// <summary>
    /// Most rows a single rename touches. A rename is cheap, but it is still one write per row
    /// and the answer still lands in a context window
    /// </summary>
    private const int maxRows = 300;

    [McpServerTool(Name = "rename_transactions", Title = "Fix the text of rows", Destructive = false, OpenWorld = false)]
    [Description("""
        Writes a new description on each row and touches NOTHING else — no value, no date, no status.
        One text per id, literally, with nothing inferred: this is the tool when the texts are not a
        series, or when the label of relabel_series would guess wrong. A leg of a transfer renames BOTH
        legs, since a pair cannot hold two texts, and the answer names the sibling it wrote. Sending
        both legs of the same pair with different texts is refused before anything is written, and so
        is an id that matches no row.
        """)]
    public RenameResult RenameTransactions(ClaimsPrincipal? user,
        [Description("The rows and their new texts, at most 300")] RenameRequest[] rows)
        => rename(user, _ =>
        {
            if (rows.Length == 0) throw new ArgumentException("'rows' must carry at least one transaction");
            if (rows.Length > maxRows) throw new ArgumentException($"'rows' carries {rows.Length} rows and at most {maxRows} are renamed at once");

            return [.. rows.Select(row => (row.Id, text: row.Description))];
        });

    [McpServerTool(Name = "relabel_series", Title = "Rename a whole series at once", Destructive = false, OpenWorld = false)]
    [Description("""
        Renames a materialised series: you send the base text and the label form, and every row names
        itself from its OWN due date — 'Rent (Mar/2026)', 'Fridge (3/12)'. Nothing else is written.
        Numbered counts over the rows you sent, in date order, so a partial selection renumbers what it
        was given: send the whole series, or use Periodic, whose label does not depend on the selection.
        Same id rules as rename_transactions: a transfer renames both legs, and an unknown id is
        refused before any write. For texts that are not a series, use rename_transactions.
        """)]
    public RenameResult RelabelSeries(ClaimsPrincipal? user,
        [Description("Rows of the series, at most 300")] long[] ids,
        [Description("What the series is, without any counter: the label is appended")] string description,
        InstallmentLabel label = InstallmentLabel.Periodic,
        [Description("Culture of a Periodic label, such as 'pt-BR'. Empty renders it in English")] string labelCulture = "")
        => rename(user, manager =>
        {
            if (ids.Length == 0) throw new ArgumentException("'ids' must carry at least one transaction");
            if (ids.Length > maxRows) throw new ArgumentException($"'ids' carries {ids.Length} ids and at most {maxRows} are relabelled at once");

            var culture = SeriesLabel.CultureOf(labelCulture);
            // The counter has to follow the calendar and not the order the ids arrived in, or the
            // same series would be numbered differently by two callers who sent the same rows
            var rows = pairs(load(manager, ids.Distinct()))
                .OrderBy(o => o.DueDate)
                .ThenBy(o => o.Id)
                .ToArray();

            return [.. rows.Select((row, index) => (row.Id, text: SeriesLabel.Render(description, label, index, rows.Length, row.DueDate, culture)))];
        });

    /// <summary>
    /// The shared write: plan the texts, refuse everything refusable while nothing has been
    /// written, then write one row — or one pair — at a time
    /// </summary>
    private RenameResult rename(ClaimsPrincipal? user, Func<Manager, (long id, string text)[]> plan)
        => Write(user, manager =>
        {
            var wanted = plan(manager);
            foreach (var (id, text) in wanted)
            {
                if (string.IsNullOrEmpty(text)) throw new ArgumentException($"Transaction {id} was given an empty description");
            }

            // Every read happens before every write: an id that points at nothing must not leave
            // half of a batch renamed
            var rows = load(manager, wanted.Select(o => o.id)).ToDictionary(o => o.Id);
            var texts = new Dictionary<long, string>();
            var planned = new List<(Tables.Transac row, string text)>();

            foreach (var (id, text) in wanted)
            {
                var row = rows[id];
                // Both legs of a transfer are the same write: the pair is keyed by the lower id so
                // the second leg collapses into the first instead of being written twice
                var key = keyOf(row);

                if (texts.TryGetValue(key, out var already))
                {
                    if (already == text) continue;

                    var what = row.Type == Tables.Transac.TransactionType.WalletTransfer
                        ? $"Transaction {id} and the other leg of its transfer"
                        : $"Transaction {id}";

                    throw new InvalidOperationException($"{what} were given two different texts: '{already}' and '{text}'");
                }

                texts[key] = text;
                planned.Add((row, text));
            }

            var written = new List<RenamedRow>(planned.Count);
            var count = 0;
            foreach (var (row, text) in planned)
            {
                if (row.Type == Tables.Transac.TransactionType.WalletTransfer)
                {
                    // Read back and sent again: the library takes the magnitudes and signs each leg
                    // itself, so the pair keeps the money it had and only the text moves
                    manager.UpdateWalletTransfer(row.Id,
                                                 Math.Abs(row.DueValue),
                                                 Math.Abs(row.PaidValue),
                                                 row.DueDate,
                                                 row.PaymentDate,
                                                 text,
                                                 row.PaymentDetails,
                                                 row.Status);
                    count += 2;
                }
                else
                {
                    row.Description = text;
                    manager.CreateUpdateTransaction(row);
                    count++;
                }

                written.Add(new RenamedRow
                {
                    Id = row.Id,
                    SiblingId = row.Type == Tables.Transac.TransactionType.WalletTransfer ? row.TypeOtherId : 0,
                    Description = text,
                });
            }

            return new RenameResult
            {
                Requested = written.Count,
                Written = count,
                Rows = [.. written],
            };
        });

    /// <summary>
    /// The rows behind the ids, refusing the whole call when one of them points at nothing
    /// </summary>
    private static Tables.Transac[] load(Manager manager, IEnumerable<long> ids)
        => [.. ids.Distinct()
                  .Select(id => manager.GetTransactionById(id) ?? throw new InvalidOperationException($"Invalid Transaction Id: {id}"))];

    /// <summary>
    /// One row per transfer pair, keeping the first leg of each: relabelling a series by date must
    /// count twelve months and not twenty-four legs
    /// </summary>
    private static IEnumerable<Tables.Transac> pairs(IEnumerable<Tables.Transac> rows)
        => rows.GroupBy(keyOf).Select(group => group.First());

    /// <summary>
    /// What identifies the thing being renamed: a pair is keyed by its lower id, so either leg
    /// lands on the same key
    /// </summary>
    private static long keyOf(Tables.Transac row)
        => row.Type == Tables.Transac.TransactionType.WalletTransfer ? Math.Min(row.Id, row.TypeOtherId) : row.Id;
}
