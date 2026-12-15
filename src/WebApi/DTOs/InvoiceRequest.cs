namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Invoice to create or update: a commercial document, not money.
/// It carries no wallet and no category, those belong to the transactions that settle it
/// </summary>
public record InvoiceRequest
{
    /// <summary>
    /// Counterparty of the document, 0 for none
    /// </summary>
    public long CounterpartyId { get; set; }

    /// <summary>
    /// Document number as printed, free text and optional: numbering is arbitrary per issuer,
    /// any series is part of it, and a Draft has no number yet
    /// </summary>
    public string Number { get; set; } = string.Empty;
    /// <summary>
    /// Identification of the fiscal document, when there is one. One free text column,
    /// because no jurisdiction owns this API
    /// </summary>
    public string? FiscalDocument { get; set; }
    /// <summary>
    /// Required: it is the only field that always names the document
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Longer text of the document, null when there is none
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Date of the document, and the date the search window is applied over
    /// </summary>
    public DateTime IssueDate { get; set; }
    /// <summary>
    /// When the document is owed, UTC. It schedules nothing: only a transaction pays
    /// </summary>
    public DateTime DueDate { get; set; }

    /// <summary>
    /// Currency code of the document. Nothing converts it
    /// </summary>
    public string Currency { get; set; } = string.Empty;
    /// <summary>
    /// Value of the document, never zero, and the only place its direction lives:
    /// negative is payable, positive is receivable. There is no boolean for that.
    /// The sign is frozen after creation, so an update that flips it answers 400.
    /// It is typed, never calculated from the items and never reconciled against them
    /// </summary>
    public decimal TotalValue { get; set; }

    /// <summary>
    /// Non-negative magnitude already contained in <see cref="TotalValue"/>, informative only
    /// </summary>
    public decimal Taxes { get; set; }
    /// <summary>
    /// Non-negative magnitude already contained in <see cref="TotalValue"/>, informative only
    /// </summary>
    public decimal Fees { get; set; }
    /// <summary>
    /// Non-negative magnitude already contained in <see cref="TotalValue"/>, informative only
    /// </summary>
    public decimal Freight { get; set; }
    /// <summary>
    /// Non-negative magnitude already contained in <see cref="TotalValue"/>, informative only
    /// </summary>
    public decimal Discount { get; set; }
    /// <summary>
    /// Free text explaining how the total was reached, null when there is none
    /// </summary>
    public string? ValueDetails { get; set; }

    /// <summary>
    /// Payment conditions as agreed, free text such as '30 days' or 'on delivery'
    /// </summary>
    public string? PaymentTerms { get; set; }
    /// <summary>
    /// Reference given by the counterparty, such as an order or a contract
    /// </summary>
    public string? Reference { get; set; }
    /// <summary>
    /// Free slot for external applications: the library never reads it,
    /// it is stored and returned as sent
    /// </summary>
    public string? ExternalIdentifier { get; set; }

    /// <summary>
    /// Life cycle of the document. Cancellation is not a value here on purpose,
    /// it is its own flag so the status survives it
    /// </summary>
    public Tables.Invoice.InvoiceStatus Status { get; set; }
    /// <summary>
    /// Cancelled invoices are hidden, never deleted, and keep their Status.
    /// Use the dedicated endpoint to write it in bulk
    /// </summary>
    public bool IsCancelled { get; set; }

    /// <summary>
    /// Maps into the library record, the id coming from the route: 0 creates, anything else replaces
    /// </summary>
    public Tables.Invoice ToTable(long id) => new()
    {
        Id = id,
        CounterpartyId = CounterpartyId,
        Number = Number,
        FiscalDocument = FiscalDocument,
        Name = Name,
        Description = Description,
        IssueDate = IssueDate,
        DueDate = DueDate,
        Currency = Currency,
        TotalValue = TotalValue,
        Taxes = Taxes,
        Fees = Fees,
        Freight = Freight,
        Discount = Discount,
        ValueDetails = ValueDetails,
        PaymentTerms = PaymentTerms,
        Reference = Reference,
        ExternalIdentifier = ExternalIdentifier,
        Status = Status,
        IsCancelled = IsCancelled,
    };
}
