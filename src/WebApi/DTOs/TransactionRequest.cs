namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Transaction to create or update. Transfers between wallets are not created here,
/// they have their own endpoint
/// </summary>
public record TransactionRequest
{
    /// <summary>
    /// Wallet the money moves on, and the one whose currency the values must match
    /// </summary>
    public long WalletId { get; set; }
    /// <summary>
    /// Category, must not be zero. It forces the sign of the values
    /// </summary>
    public long CategoryId { get; set; }
    /// <summary>
    /// Counterparty, 0 for none
    /// </summary>
    public long CounterpartyId { get; set; }
    /// <summary>
    /// Document this movement settles, 0 for none.
    /// A transaction never belongs to two invoices
    /// </summary>
    public long InvoiceId { get; set; }

    /// <summary>
    /// UTC date the movement was planned for: the plan half, paired with DueValue
    /// </summary>
    public DateTime DueDate { get; set; }
    /// <summary>
    /// UTC date the money actually moved: the cash half, paired with PaidValue,
    /// only meaningful once Status is Paid
    /// </summary>
    public DateTime PaymentDate { get; set; }
    /// <summary>
    /// Text the row is read by, and where a series label such as '(3/12)' lives
    /// </summary>
    public string Description { get; set; } = string.Empty;
    /// <summary>
    /// Chooses which pair the balances use: Unpaid keeps the plan, Paid switches to the cash,
    /// Reversed stops counting anywhere while the row stays searchable
    /// </summary>
    public Tables.Transac.PaymentStatus Status { get; set; }

    /// <summary>
    /// Must match the wallet's BaseCurrency, empty to inherit it
    /// </summary>
    public string PaymentCurrency { get; set; } = string.Empty;
    /// <summary>
    /// Value owed, never zero. Send it positive: the sign comes from the category
    /// </summary>
    public decimal DueValue { get; set; }
    /// <summary>
    /// Value actually paid, only meaningful when Status is Paid
    /// </summary>
    public decimal PaidValue { get; set; }
    /// <summary>
    /// Free text about how it was paid, null when there is nothing to note
    /// </summary>
    public string? PaymentDetails { get; set; }
    /// <summary>
    /// The bank's own id for this movement
    /// </summary>
    public string? ExternalIdentifier { get; set; }

    /// <summary>
    /// A brand new row. The type is decided here: transfers have their own endpoint
    /// </summary>
    public Tables.Transac ToTable(long id) => ApplyTo(new Tables.Transac
    {
        Id = id,
        Type = Tables.Transac.TransactionType.Simple,
    });

    /// <summary>
    /// Writes the request over a row that already exists. Everything this API does not carry
    /// </summary>
    public Tables.Transac ApplyTo(Tables.Transac tx)
    {
        tx.WalletId = WalletId;
        tx.CategoryId = CategoryId;
        tx.CounterpartyId = CounterpartyId;
        tx.InvoiceId = InvoiceId;
        tx.DueDate = DueDate;
        tx.PaymentDate = PaymentDate;
        tx.Description = Description;
        tx.Status = Status;
        tx.PaymentCurrency = PaymentCurrency;
        tx.DueValue = DueValue;
        tx.PaidValue = PaidValue;
        tx.PaymentDetails = PaymentDetails;
        tx.ExternalIdentifier = ExternalIdentifier;

        return tx;
    }

    /// <summary>
    /// Carries a transaction parsed by an importer
    /// </summary>
    public static TransactionRequest From(Tables.Transac tx) => new()
    {
        WalletId = tx.WalletId,
        CategoryId = tx.CategoryId,
        CounterpartyId = tx.CounterpartyId,
        InvoiceId = tx.InvoiceId,
        DueDate = tx.DueDate,
        PaymentDate = tx.PaymentDate,
        Description = tx.Description,
        Status = tx.Status,
        PaymentCurrency = tx.PaymentCurrency,
        DueValue = tx.DueValue,
        PaidValue = tx.PaidValue,
        PaymentDetails = tx.PaymentDetails,
        ExternalIdentifier = tx.ExternalIdentifier,
    };
}
