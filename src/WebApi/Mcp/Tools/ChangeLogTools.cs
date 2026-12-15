namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// The audit trail. It is written by the library on every write and there is no way to add,
/// edit or remove an entry — which is why both tools here are reads
/// </summary>
[McpServerToolType]
public class ChangeLogTools(ManagerCache managers, AccountWriteLock locks) : AccountToolsBase(managers, locks)
{
    /// <summary>
    /// Most entries a single search answers with. One edit of one row can be a dozen fields, so a
    /// wide window grows faster than a transaction search does
    /// </summary>
    private const int maxEntries = 200;

    [McpServerTool(Name = "search_changelog", Title = "What changed in a period", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Every write made in a window, oldest first, each entry carrying the fields it touched.
        This is auditing and not money: it answers "what did I touch yesterday?" and "when did this
        amount change?", never "how much do I have". 'isCreation' marks the row's birth and the
        literal string '[NL]' means there was no value. Timestamps have second granularity, so two
        writes inside the same second collapse into one entry. Wallets, categories, people and
        transactions are logged; invoices and scenarios are not. Send UTC dates.
        """)]
    public ChangeLogSearchResult SearchChangeLog(ClaimsPrincipal? user,
        DateTime start,
        DateTime end,
        [Description("Author of the change, when something stamps one. Omit for every author")] long? externalId = null)
    {
        var manager = Read(user);
        var rows = externalId is null
            ? manager.GetLogs(start, end)
            : manager.GetLogs(start, end, externalId.Value);

        var entries = ChangeLogEntryResponse.FromRows(rows);

        return new ChangeLogSearchResult
        {
            Matched = entries.Length,
            Truncated = entries.Length > maxEntries,
            Note = entries.Length > maxEntries
                ? $"{entries.Length} events matched and only the first {maxEntries} are here. Narrow the window"
                : null,
            Entries = [.. entries.Take(maxEntries)],
        };
    }

    [McpServerTool(Name = "get_record_history", Title = "Audit trail of one record", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Every write made to one wallet, category, person or transaction, oldest first, field by
        field. It is written by the library itself and cannot be edited. '[NL]' means there was no
        value, and timestamps have second granularity, so two writes inside the same second are
        one entry. Invoices and scenarios keep no history: their 'created' and 'changed' are the
        whole trace.
        """)]
    public ChangeLogEntryResponse[] GetRecordHistory(ClaimsPrincipal? user, ChangeLogTable table, long id)
    {
        var manager = Read(user);
        IEnumerable<Tables.TableLogRegistry> rows = table switch
        {
            ChangeLogTable.Wallet => manager.GetLogs<Tables.Wallet>(id),
            ChangeLogTable.Category => manager.GetLogs<Tables.Category>(id),
            ChangeLogTable.Person => manager.GetLogs<Tables.Person>(id),
            ChangeLogTable.Transaction => manager.GetLogs<Tables.Transac>(id),
            _ => throw new InvalidOperationException($"Unknown table '{table}'"),
        };

        return ChangeLogEntryResponse.FromRows(rows);
    }
}
