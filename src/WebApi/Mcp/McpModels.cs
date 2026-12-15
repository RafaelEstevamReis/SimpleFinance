namespace Simple.Finance.WebApi.Mcp;

using Simple.Finance.WebApi.DTOs;
using System;

/// <summary>
/// Everything needed to write a transaction: the wallets, the categories and the people,
/// in one answer instead of three calls
/// </summary>
public record ReferenceDataResult
{
    public WalletResponse[] Wallets { get; set; } = [];
    public CategoryResponse[] Categories { get; set; } = [];
    public PersonResponse[] Persons { get; set; } = [];
}

/// <summary>
/// Rows of a search, with what the window actually held. Unlike the HTTP API, which answers
/// every row, a tool result is read into a context window, so a search that overflows the cap
/// is cut and says so instead of flooding the caller
/// </summary>
public record TransactionSearchResult
{
    /// <summary>
    /// How many rows matched the search before the cap
    /// </summary>
    public int Matched { get; set; }
    /// <summary>
    /// True when rows were left out, meaning the answer is not the whole window
    /// </summary>
    public bool Truncated { get; set; }
    /// <summary>
    /// What to do about a truncated answer, null when nothing was cut
    /// </summary>
    public string? Note { get; set; }
    public TransactionResponse[] Rows { get; set; } = [];
}

/// <summary>
/// How a summary groups its rows
/// </summary>
public enum SummaryGroupBy
{
    Category,
    Wallet,
    Counterparty,
    Month,
}

/// <summary>
/// One group of a summary. The currency is part of the group because two currencies are
/// never summed together, so a group is always a single currency
/// </summary>
public record SummaryGroup
{
    /// <summary>
    /// Id of the category, wallet or counterparty, 0 when the rows carry none.
    /// Always 0 when grouping by month
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// Name of the group: the record's name, or 'yyyy-MM' when grouping by month
    /// </summary>
    public string Label { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    /// <summary>
    /// Sum of the effective values of the group, signed as the rows are:
    /// expenses negative, income positive
    /// </summary>
    public decimal Total { get; set; }
    public int Count { get; set; }
}

/// <summary>
/// Totals computed on the server, so a year of rows does not have to travel to be added up
/// </summary>
public record TransactionSummaryResult
{
    public SummaryGroupBy GroupBy { get; set; }
    public Manager.SearchTransactionsDate DateType { get; set; }
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    /// <summary>
    /// How many rows were summed, after the exclusions
    /// </summary>
    public int Rows { get; set; }
    /// <summary>
    /// What was left out of the totals
    /// </summary>
    public string Excluded { get; set; } = string.Empty;
    /// <summary>
    /// Groups, largest magnitude first inside each currency
    /// </summary>
    public SummaryGroup[] Groups { get; set; } = [];
}

/// <summary>
/// A document with everything attached to it: its lines and the money that settles it.
/// The three totals are allowed to disagree and nothing here reconciles them
/// </summary>
public record InvoiceDetailResult
{
    public InvoiceResponse Invoice { get; set; } = new();
    public InvoiceItemResponse[] Items { get; set; } = [];
    /// <summary>
    /// Transactions linked to this document. They are the only number here that is money
    /// </summary>
    public TransactionResponse[] Transactions { get; set; } = [];
    /// <summary>
    /// Sum of the lines, computed here for convenience. The document's TotalValue is typed
    /// by whoever created it and is never reconciled against this
    /// </summary>
    public decimal ItemsTotal { get; set; }
    /// <summary>
    /// Sum of the effective values of the linked transactions
    /// </summary>
    public decimal TransactionsTotal { get; set; }
}

/// <summary>
/// Rows parsed out of a statement file. Nothing was stored: they are candidates in the very
/// shape save_transaction takes
/// </summary>
public record StatementParseResult
{
    public int Count { get; set; }
    /// <summary>
    /// How to use these rows, since the import deduplicates nothing
    /// </summary>
    public string Note { get; set; } = string.Empty;
    public TransactionRequest[] Rows { get; set; } = [];
}
