namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// A line of an invoice as stored, with its total already calculated by the library
/// </summary>
public record InvoiceItemResponse
{
    /// <summary>
    /// Id of this line, the one a bulk upsert or a delete addresses
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// Document this line belongs to. A line never exists on its own
    /// </summary>
    public long InvoiceId { get; set; }

    /// <summary>
    /// What the line is, always filled
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Longer text of the line, null when there is none
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// How much was billed. Zero means a removed or reversed line, kept for the record
    /// </summary>
    public decimal Quantity { get; set; }
    /// <summary>
    /// Unit of the quantity as it was typed, null when none was given
    /// </summary>
    public string? Unit { get; set; }
    /// <summary>
    /// Price of one unit, stored positive: the direction lives on the document
    /// </summary>
    public decimal UnitValue { get; set; }
    /// <summary>
    /// Magnitude already contained in <see cref="TotalValue"/>
    /// </summary>
    public decimal Discount { get; set; }
    /// <summary>
    /// Total of the line as the library calculated it: Quantity * UnitValue - Discount,
    /// signed by the document. Zero when the discount takes the whole line,
    /// or when the quantity is zero
    /// </summary>
    public decimal TotalValue { get; set; }

    /// <summary>
    /// Product or service code given by the issuer, null when none was printed
    /// </summary>
    public string? Code { get; set; }
    /// <summary>
    /// The external application's own id for this line, null when there is none
    /// </summary>
    public string? ExternalIdentifier { get; set; }

    /// <summary>
    /// Maps the library record into what the client reads back
    /// </summary>
    public static InvoiceItemResponse From(Tables.InvoiceItem item) => new()
    {
        Id = item.Id,
        InvoiceId = item.InvoiceId,
        Name = item.Name,
        Description = item.Description,
        Quantity = item.Quantity,
        Unit = item.Unit,
        UnitValue = item.UnitValue,
        Discount = item.Discount,
        TotalValue = item.TotalValue,
        Code = item.Code,
        ExternalIdentifier = item.ExternalIdentifier,
    };
}
