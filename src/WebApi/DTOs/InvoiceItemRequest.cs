namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Item of an invoice: one descriptive line of the document.
/// It has no wallet, no category and no transaction of its own, the payment is of the document
/// </summary>
public record InvoiceItemRequest
{
    /// <summary>
    /// Required: it is the only field that always names the line
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Longer text of the line, null when there is none
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Zero is legal and means a removed or reversed line: the line stays on the document
    /// for the record, and its total collapses to zero
    /// </summary>
    public decimal Quantity { get; set; }
    /// <summary>
    /// Unit of the quantity, free text: kg, hour, piece, month
    /// </summary>
    public string? Unit { get; set; }
    /// <summary>
    /// Must not be zero. Send it positive: the sign comes from the document
    /// </summary>
    public decimal UnitValue { get; set; }
    /// <summary>
    /// Discount over the line, not over the unit, and never greater than
    /// <see cref="Quantity"/> * <see cref="UnitValue"/>. Taking the whole line is fine,
    /// the line total is then zero
    /// </summary>
    public decimal Discount { get; set; }

    /// <summary>
    /// Product or service code given by the issuer, as printed
    /// </summary>
    public string? Code { get; set; }
    /// <summary>
    /// Free slot for external applications: the library never reads it,
    /// it is stored and returned as sent
    /// </summary>
    public string? ExternalIdentifier { get; set; }

    /// <summary>
    /// The line total is deliberately not carried here: the library calculates it as
    /// Quantity * UnitValue - Discount and signs it by the document, so a sent value
    /// would be silently overwritten. It comes back on the response
    /// </summary>
    public Tables.InvoiceItem ToTable(long id, long invoiceId) => new()
    {
        Id = id,
        InvoiceId = invoiceId,
        Name = Name,
        Description = Description,
        Quantity = Quantity,
        Unit = Unit,
        UnitValue = UnitValue,
        Discount = Discount,
        Code = Code,
        ExternalIdentifier = ExternalIdentifier,
    };
}
