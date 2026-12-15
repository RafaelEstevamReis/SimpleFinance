namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// A document with everything attached to it: its lines and the money that settles it.
/// The three totals are allowed to disagree and nothing here reconciles them
/// </summary>
public record InvoiceDetailResult
{
    /// <summary>
    /// The document itself. It is not money, only its linked transactions are
    /// </summary>
    public InvoiceResponse Invoice { get; set; } = new();
    /// <summary>
    /// The lines of the document, empty when it has none. Still not money
    /// </summary>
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
