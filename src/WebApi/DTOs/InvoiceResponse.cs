namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// An invoice as stored: the document, never the money that settles it
/// </summary>
public record InvoiceResponse
{
    /// <summary>
    /// Id of the document, what the items and the linked transactions point at
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// Counterparty of the document, 0 when none was given
    /// </summary>
    public long CounterpartyId { get; set; }

    /// <summary>
    /// Number as printed, empty when there is none: a Draft has no number yet
    /// </summary>
    public string Number { get; set; } = string.Empty;
    /// <summary>
    /// Identification of the fiscal document, null when there is none
    /// </summary>
    public string? FiscalDocument { get; set; }
    /// <summary>
    /// What the document is, always filled
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Longer text of the document, null when there is none
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Date of the document, UTC, and the date searches window over
    /// </summary>
    public DateTime IssueDate { get; set; }
    /// <summary>
    /// When the document is owed, UTC. It schedules nothing: only a transaction pays
    /// </summary>
    public DateTime DueDate { get; set; }

    /// <summary>
    /// Currency code the document was issued in. It is a label, nothing converts it
    /// and no balance is computed from it
    /// </summary>
    public string Currency { get; set; } = string.Empty;
    /// <summary>
    /// Negative is payable, positive is receivable: the sign is the direction of the document
    /// </summary>
    public decimal TotalValue { get; set; }

    /// <summary>
    /// Magnitude already contained in <see cref="TotalValue"/>
    /// </summary>
    public decimal Taxes { get; set; }
    /// <summary>
    /// Magnitude already contained in <see cref="TotalValue"/>
    /// </summary>
    public decimal Fees { get; set; }
    /// <summary>
    /// Magnitude already contained in <see cref="TotalValue"/>
    /// </summary>
    public decimal Freight { get; set; }
    /// <summary>
    /// Magnitude already contained in <see cref="TotalValue"/>
    /// </summary>
    public decimal Discount { get; set; }
    /// <summary>
    /// Free text explaining how the total was reached, null when there is none
    /// </summary>
    public string? ValueDetails { get; set; }

    /// <summary>
    /// Payment conditions as agreed, free text, null when there is none
    /// </summary>
    public string? PaymentTerms { get; set; }
    /// <summary>
    /// Reference given by the counterparty, such as an order or a contract, null when none
    /// </summary>
    public string? Reference { get; set; }
    /// <summary>
    /// The external application's own id for this document, null when there is none
    /// </summary>
    public string? ExternalIdentifier { get; set; }

    /// <summary>
    /// Life cycle of the document. Cancellation is not one of its values, it is its own flag
    /// </summary>
    public Tables.Invoice.InvoiceStatus Status { get; set; }
    /// <summary>
    /// Hidden document. The Status it had is preserved
    /// </summary>
    public bool IsCancelled { get; set; }

    /// <summary>
    /// When the document was typed, UTC
    /// </summary>
    public DateTime Created { get; set; }
    /// <summary>
    /// When the document was last edited, UTC
    /// </summary>
    public DateTime Changed { get; set; }

    /// <summary>
    /// Maps the library record into what the client reads back
    /// </summary>
    public static InvoiceResponse From(Tables.Invoice invoice) => new()
    {
        Id = invoice.Id,
        CounterpartyId = invoice.CounterpartyId,
        Number = invoice.Number,
        FiscalDocument = invoice.FiscalDocument,
        Name = invoice.Name,
        Description = invoice.Description,
        IssueDate = invoice.IssueDate,
        DueDate = invoice.DueDate,
        Currency = invoice.Currency,
        TotalValue = invoice.TotalValue,
        Taxes = invoice.Taxes,
        Fees = invoice.Fees,
        Freight = invoice.Freight,
        Discount = invoice.Discount,
        ValueDetails = invoice.ValueDetails,
        PaymentTerms = invoice.PaymentTerms,
        Reference = invoice.Reference,
        ExternalIdentifier = invoice.ExternalIdentifier,
        Status = invoice.Status,
        IsCancelled = invoice.IsCancelled,
        Created = invoice.Created,
        Changed = invoice.Changed,
    };
}
