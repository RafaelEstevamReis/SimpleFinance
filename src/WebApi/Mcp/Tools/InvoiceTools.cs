namespace Simple.Finance.WebApi.Mcp.Tools;

using ModelContextProtocol.Server;
using Simple.Finance.WebApi.AccountManagement;
using Simple.Finance.WebApi.DTOs;
using System;
using System.ComponentModel;
using System.Linq;
using System.Security.Claims;

/// <summary>
/// Invoices: commercial documents, never money. The money is the transactions that settle them
/// </summary>
[McpServerToolType]
public class InvoiceTools(ManagerCache managers, AccountWriteLock locks) : AccountToolsBase(managers, locks)
{
    [McpServerTool(Name = "search_invoices", Title = "Search invoices", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Documents issued on a window, the window applying to 'issueDate' — the accrual date, while
        a transaction's payment date is the cash one. The cuts are optional and compose with AND.
        """)]
    public InvoiceResponse[] SearchInvoices(ClaimsPrincipal? user,
        DateTime start,
        DateTime end,
        [Description("Omit for anyone, 0 for the documents with no counterparty")] long? counterpartyId = null,
        Tables.Invoice.InvoiceStatus? status = null,
        [Description("Omit for both, false to hide cancelled documents")] bool? isCancelled = null)
        => [.. Read(user).GetInvoicesBy(counterpartyId, status, isCancelled, start, end).Select(InvoiceResponse.From)];

    [McpServerTool(Name = "get_invoice", Title = "A document with its lines and its money", ReadOnly = true, OpenWorld = false)]
    [Description("""
        One document, its lines and the transactions linked to it. Three totals come back and they
        are allowed to disagree: the header's 'totalValue' is typed by whoever created it, the
        items' total is computed per line, and the transactions' total is the only one that is
        money. Nothing reconciles them.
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
            Transactions = [.. transactions.Select(TransactionResponse.From)],
            ItemsTotal = items.Sum(o => o.TotalValue),
            TransactionsTotal = transactions.Sum(o => o.EffectiveValue),
        };
    }

    [McpServerTool(Name = "save_invoice", Title = "Create or replace a document", Destructive = false, OpenWorld = false)]
    [Description("""
        Creates a document when 'id' is 0, or replaces it entirely. Here — and only here — YOU send
        the sign: 'totalValue' negative is a document to pay, positive one to receive, zero is
        refused, and the sign is frozen after creation. A document has no wallet and no category,
        and registering one moves no money: create the transactions too, with 'invoiceId' pointing
        here, or no balance changes. 'number' may be empty, since a Draft has no number yet.
        """)]
    public InvoiceResponse SaveInvoice(ClaimsPrincipal? user,
        [Description("0 creates a new document, an existing id replaces it")] long id,
        string name,
        [Description("Signed: negative to pay, positive to receive. Never zero, frozen after creation")] decimal totalValue,
        DateTime issueDate,
        DateTime dueDate,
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
        Writes many lines at once: each entry with 'id' 0 is created, an existing id is replaced.
        Do not send a line total — the library computes it as quantity * unitValue - discount and
        signs it by the document, so a sent value would be discarded; read it back from the answer.
        'unitValue' must not be zero, a discount larger than the line is refused, and a quantity of
        zero is legal and means a line removed or reversed. Entries are applied in order, so an
        invalid one leaves the previous ones stored.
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
        Really deletes one line, with no way back. It is the only delete in this service: a line is
        edited and not audited, while the document itself can only ever be hidden. To record that a
        line was reversed rather than mistyped, set its quantity to 0 instead.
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
        Writes only 'isCancelled' on the documents given, leaving every other field alone. There is
        no way to delete a document: cancelling hides it and preserves the status it was on, which
        is why cancellation is a flag and not a status value. The transactions that settled it are
        untouched — cancel those by setting them Reversed.
        """)]
    public string SetInvoicesCancelled(ClaimsPrincipal? user, long[] ids, bool cancelled)
        => Write(user, manager =>
        {
            manager.SetInvoiceCancelled(ids, cancelled);

            return $"{ids.Length} invoice(s) set to isCancelled = {cancelled}";
        });

    private static Tables.Invoice find(Manager manager, long id)
        => manager.GetInvoiceById(id) ?? throw new InvalidOperationException($"Invalid Invoice Id: {id}");
}
