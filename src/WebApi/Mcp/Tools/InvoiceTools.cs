namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// Invoices: commercial documents, never money. The money is the transactions that settle them
/// </summary>
[McpServerToolType]
public class InvoiceTools(ManagerCache managers, AccountWriteLock locks) : AccountToolsBase(managers, locks)
{
    [McpServerTool(Name = "search_invoices", Title = "Search invoices", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Documents on an 'issueDate' window — the accrual date, while a transaction's payment date is the
        cash one. The cuts compose with AND.
        """)]
    public InvoiceResponse[] SearchInvoices(ClaimsPrincipal? user,
        [Description("First issue date of the window, UTC, included")] DateTime start,
        [Description("Last issue date of the window, UTC, included")] DateTime end,
        [Description("Omit for anyone, 0 for the documents with no counterparty")] long? counterpartyId = null,
        Tables.Invoice.InvoiceStatus? status = null,
        [Description("Omit for both, false to hide cancelled documents")] bool? isCancelled = null)
        => [.. Read(user).GetInvoicesBy(counterpartyId, status, isCancelled, start, end).Select(InvoiceResponse.From)];

    [McpServerTool(Name = "get_invoice", Title = "A document with its lines and its money", ReadOnly = true, OpenWorld = false)]
    [Description("""
        One document with its lines and the transactions linked to it. Three totals that may disagree:
        the typed header, the computed lines, and the transactions — only the last is money, and nothing
        reconciles them.
        """)]
    public InvoiceDetailResult GetInvoice(ClaimsPrincipal? user, long id)
    {
        var manager = Read(user);
        var invoice = find(manager, id);
        var items = manager.GetInvoiceItems(id).ToArray();
        var transactions = manager.GetInvoiceTransactions(id).ToArray();

        return new InvoiceDetailResult
        {
            Invoice = InvoiceResponse.From(invoice),
            Items = [.. items.Select(InvoiceItemResponse.From)],
            Transactions = [.. transactions.Select(TransactionLine.From)],
            ItemsTotal = items.Sum(o => o.TotalValue),
            TransactionsTotal = transactions.Sum(o => o.EffectiveValue),
        };
    }

    [McpServerTool(Name = "save_invoice", Title = "Create or replace a document", Destructive = false, OpenWorld = false)]
    [Description("""
        Creates (id 0) or replaces a document. Here YOU send the sign: 'totalValue' negative to pay,
        positive to receive, never zero, and frozen after creation. A document has no wallet and no
        category and moves no money — create the transactions with 'invoiceId' too. 'number' may be
        empty on a Draft.
        """)]
    public InvoiceResponse SaveInvoice(ClaimsPrincipal? user,
        [Description("0 creates a new document, an existing id replaces it")] long id,
        string name,
        [Description("Signed: negative to pay, positive to receive. Never zero, frozen after creation")] decimal totalValue,
        [Description("When the document was issued, UTC: the accrual date every invoice search cuts on")] DateTime issueDate,
        [Description("When the document is owed, UTC")] DateTime dueDate,
        [Description("Currency code of the document. Nothing converts it")] string currency,
        [Description("Counterparty, 0 for none")] long counterpartyId = 0,
        string number = "",
        string? description = null,
        Tables.Invoice.InvoiceStatus status = Tables.Invoice.InvoiceStatus.Draft,
        [Description("Magnitude already contained in 'totalValue', never negative")] decimal taxes = 0,
        [Description("Magnitude already contained in 'totalValue', never negative")] decimal fees = 0,
        [Description("Magnitude already contained in 'totalValue', never negative")] decimal freight = 0,
        [Description("Magnitude already contained in 'totalValue', never negative")] decimal discount = 0,
        string? fiscalDocument = null,
        string? paymentTerms = null,
        string? reference = null,
        string? externalIdentifier = null,
        [Description("Hides the document and keeps its status")] bool isCancelled = false)
    {
        var invoice = new InvoiceRequest
        {
            CounterpartyId = counterpartyId,
            Number = number,
            FiscalDocument = fiscalDocument,
            Name = name,
            Description = description,
            IssueDate = issueDate,
            DueDate = dueDate,
            Currency = currency,
            TotalValue = totalValue,
            Taxes = taxes,
            Fees = fees,
            Freight = freight,
            Discount = discount,
            PaymentTerms = paymentTerms,
            Reference = reference,
            ExternalIdentifier = externalIdentifier,
            Status = status,
            IsCancelled = isCancelled,
        }.ToTable(id);

        Write(user, manager => manager.CreateUpdateInvoice(invoice));

        return InvoiceResponse.From(invoice);
    }

    [McpServerTool(Name = "save_invoice_items", Title = "Add or replace lines of a document", Destructive = false, OpenWorld = false)]
    [Description("""
        Writes lines in bulk (id 0 creates, an existing id replaces). Never send a line total: it is
        computed as quantity * unitValue - discount and signed by the document. Send 'unitValue'
        positive — it comes back carrying the document's sign, so a line of a payable reads -45 x 10.
        It must not be zero, a discount past the line is refused, and quantity 0 means a line removed.
        Applied in order.
        """)]
    public InvoiceItemResponse[] SaveInvoiceItems(ClaimsPrincipal? user, long invoiceId, InvoiceItemBulkRequest[] items)
        => Write(user, manager =>
        {
            find(manager, invoiceId);

            var rows = items.Select(o => o.ToTable(o.Id, invoiceId)).ToArray();
            manager.CreateUpdateBulkInvoiceItem(rows);

            return rows.Select(InvoiceItemResponse.From).ToArray();
        });

    [McpServerTool(Name = "delete_invoice_item", Title = "Delete one line of a document", Destructive = true, OpenWorld = false)]
    [Description("""
        Really deletes one line, with no way back — a line is edited, not audited. To record that it was
        reversed instead, set its quantity to 0.
        """)]
    public string DeleteInvoiceItem(ClaimsPrincipal? user, long invoiceId, long itemId)
        => Write(user, manager =>
        {
            var item = manager.GetInvoiceItemById(itemId);
            // An item of another document is not addressable through this document
            if (item is null || item.InvoiceId != invoiceId)
            {
                throw new InvalidOperationException($"Invoice {invoiceId} has no item {itemId}");
            }

            manager.DeleteInvoiceItem(itemId);

            return $"Item {itemId} of invoice {invoiceId} deleted";
        });

    [McpServerTool(Name = "set_invoices_cancelled", Title = "Hide or restore documents", Destructive = false, OpenWorld = false)]
    [Description("""
        Writes only 'isCancelled': it hides the documents and preserves the status they were on. There
        is no delete for a document, and the transactions that settled it are untouched.
        """)]
    public string SetInvoicesCancelled(ClaimsPrincipal? user, long[] ids, bool cancelled)
        => Write(user, manager =>
        {
            manager.SetInvoiceCancelled(ids, cancelled);

            return $"{ids.Length} invoice(s) set to isCancelled = {cancelled}";
        });

    /// <summary>
    /// The document, or the refusal the caller gets when the id points at nothing
    /// </summary>
    private static Tables.Invoice find(Manager manager, long id)
        => manager.GetInvoiceById(id) ?? throw new InvalidOperationException($"Invalid Invoice Id: {id}");
}
