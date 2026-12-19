namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// One transaction projected onto the fields the caller asked for. Every field but the id is
/// nullable and omitted when it was not asked for — a field that travels as 'null' costs the
/// same tokens as a field that travels with a value, which would defeat the whole point of
/// choosing them. The id is always there because it is what every other tool takes
/// </summary>
public record TransactionDetail
{
    /// <summary>
    /// What a read asks for when it does not say: the raw text, when it lands, how much, and
    /// what state it is in — the shape that answers "did my write store what I sent?"
    /// </summary>
    public static readonly TransactionField[] Default =
        [TransactionField.Description, TransactionField.Date, TransactionField.Value, TransactionField.Status];

    /// <summary>
    /// Id of the movement, always present
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// The description with its state prefixed, as a list answers it
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Text { get; set; }
    /// <summary>
    /// The description exactly as stored, with no prefix
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; set; }
    /// <summary>
    /// Effective date: when it was paid, or when it is due while it is not
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? Date { get; set; }
    /// <summary>
    /// Effective value, in the wallet's currency and signed by the category
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Value { get; set; }
    /// <summary>
    /// Unpaid, Paid or Reversed
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Tables.Transac.PaymentStatus? Status { get; set; }
    /// <summary>
    /// Simple or WalletTransfer: a transfer leg is written through update_transfer and nothing else
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Tables.Transac.TransactionType? Type { get; set; }
    /// <summary>
    /// When it is owed
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? DueDate { get; set; }
    /// <summary>
    /// What is owed, signed by the category
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? DueValue { get; set; }
    /// <summary>
    /// When it was paid, meaningful only while the row is Paid
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? PaymentDate { get; set; }
    /// <summary>
    /// What actually moved, meaningful only while the row is Paid
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? PaidValue { get; set; }
    /// <summary>
    /// Wallet the movement sits on
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? WalletId { get; set; }
    /// <summary>
    /// Category that forced the sign, 0 on the legs of a transfer
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? CategoryId { get; set; }
    /// <summary>
    /// Counterparty, 0 for none
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? CounterpartyId { get; set; }
    /// <summary>
    /// Document this movement settles, 0 for none
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? InvoiceId { get; set; }
    /// <summary>
    /// The other leg of the transfer, 0 when the row is not one
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? TypeOtherId { get; set; }
    /// <summary>
    /// Free text of the payment, absent when there is none
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PaymentDetails { get; set; }
    /// <summary>
    /// The bank's own id for the movement, absent when it was not imported
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ExternalIdentifier { get; set; }
    /// <summary>
    /// Currency the row was paid in, empty when it inherits the wallet's
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PaymentCurrency { get; set; }
    /// <summary>
    /// When the row was written, UTC
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? Created { get; set; }
    /// <summary>
    /// When the row was last touched, UTC
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? Changed { get; set; }

    /// <summary>
    /// The row carrying only the groups asked for
    /// </summary>
    public static TransactionDetail From(Tables.Transac tx, IReadOnlyCollection<TransactionField> fields)
    {
        var detail = new TransactionDetail { Id = tx.Id };

        foreach (var field in fields)
        {
            switch (field)
            {
                case TransactionField.Text: detail.Text = TransactionLine.From(tx).Text; break;
                case TransactionField.Description: detail.Description = tx.Description; break;
                case TransactionField.Date: detail.Date = tx.EffectiveDate; break;
                case TransactionField.Value: detail.Value = tx.EffectiveValue; break;
                case TransactionField.Status:
                    detail.Status = tx.Status;
                    detail.Type = tx.Type;
                    break;
                case TransactionField.Due:
                    detail.DueDate = tx.DueDate;
                    detail.DueValue = tx.DueValue;
                    break;
                case TransactionField.Paid:
                    // A row that was not paid has no cash to report: the columns hold the due pair
                    // copied over, and answering those as 'paid' is the phantom payment this
                    // surface refuses to show
                    if (tx.Status == Tables.Transac.PaymentStatus.Paid)
                    {
                        detail.PaymentDate = tx.PaymentDate;
                        detail.PaidValue = tx.PaidValue;
                    }
                    break;
                case TransactionField.Wallet: detail.WalletId = tx.WalletId; break;
                case TransactionField.Category: detail.CategoryId = tx.CategoryId; break;
                case TransactionField.Links:
                    detail.CounterpartyId = tx.CounterpartyId;
                    detail.InvoiceId = tx.InvoiceId;
                    detail.TypeOtherId = tx.TypeOtherId;
                    break;
                case TransactionField.Extra:
                    detail.PaymentDetails = tx.PaymentDetails;
                    detail.ExternalIdentifier = tx.ExternalIdentifier;
                    detail.PaymentCurrency = tx.PaymentCurrency;
                    break;
                case TransactionField.Stamps:
                    detail.Created = tx.Created;
                    detail.Changed = tx.Changed;
                    break;
                default: throw new InvalidOperationException($"Unknown field '{field}'");
            }
        }

        return detail;
    }
}
