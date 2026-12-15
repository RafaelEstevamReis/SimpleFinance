namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// One movement as it is read back, carrying the plan, the cash and the effective pair
/// the lists are meant to show
/// </summary>
public record TransactionResponse
{
    /// <summary>
    /// Id of the row, to read or replace it
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// Wallet the money moved on, and whose currency the values are in
    /// </summary>
    public long WalletId { get; set; }
    /// <summary>
    /// Category the sign came from, 0 only on the legs of a wallet transfer
    /// </summary>
    public long CategoryId { get; set; }
    /// <summary>
    /// Counterparty, 0 when nobody is on the other side
    /// </summary>
    public long CounterpartyId { get; set; }
    /// <summary>
    /// Document this movement settles, 0 when there is none
    /// </summary>
    public long InvoiceId { get; set; }

    /// <summary>
    /// Whether the row stands alone or is one leg of a transfer, which is what makes it
    /// uneditable through the transaction endpoints
    /// </summary>
    public Tables.Transac.TransactionType Type { get; set; }
    /// <summary>
    /// The other leg of a wallet transfer, 0 otherwise
    /// </summary>
    public long TypeOtherId { get; set; }
    /// <summary>
    /// Which pair the balances used: Unpaid the plan, Paid the cash,
    /// Reversed neither while the row still shows up in searches
    /// </summary>
    public Tables.Transac.PaymentStatus Status { get; set; }

    /// <summary>
    /// UTC date the movement was planned for, paired with DueValue
    /// </summary>
    public DateTime DueDate { get; set; }
    /// <summary>
    /// UTC date the money moved, paired with PaidValue, meaningless until it is Paid
    /// </summary>
    public DateTime PaymentDate { get; set; }
    /// <summary>
    /// PaymentDate when paid, DueDate otherwise
    /// </summary>
    public DateTime EffectiveDate { get; set; }

    /// <summary>
    /// Text the row is read by, series label included
    /// </summary>
    public string Description { get; set; } = string.Empty;
    /// <summary>
    /// Currency of this row, always the wallet's own: nothing here converts anything
    /// </summary>
    public string PaymentCurrency { get; set; } = string.Empty;
    /// <summary>
    /// Value owed, already signed by the category: expenses negative, income positive
    /// </summary>
    public decimal DueValue { get; set; }
    /// <summary>
    /// Value actually paid, signed the same way, 0 while the row is not paid
    /// </summary>
    public decimal PaidValue { get; set; }
    /// <summary>
    /// PaidValue when paid, DueValue otherwise
    /// </summary>
    public decimal EffectiveValue { get; set; }
    /// <summary>
    /// Free text about how it was paid, null when there is nothing to note
    /// </summary>
    public string? PaymentDetails { get; set; }
    /// <summary>
    /// The bank's own id for this movement, null when there is none
    /// </summary>
    public string? ExternalIdentifier { get; set; }

    /// <summary>
    /// UTC instant the row was born, stamped by the library and never sent by the client
    /// </summary>
    public DateTime Created { get; set; }
    /// <summary>
    /// UTC instant of the last write, stamped by the library: the 'what I touched' date
    /// </summary>
    public DateTime Changed { get; set; }

    /// <summary>
    /// Mapping from the library's record
    /// </summary>
    public static TransactionResponse From(Tables.Transac tx) => new()
    {
        Id = tx.Id,
        WalletId = tx.WalletId,
        CategoryId = tx.CategoryId,
        CounterpartyId = tx.CounterpartyId,
        InvoiceId = tx.InvoiceId,
        Type = tx.Type,
        TypeOtherId = tx.TypeOtherId,
        Status = tx.Status,
        DueDate = tx.DueDate,
        PaymentDate = tx.PaymentDate,
        EffectiveDate = tx.EffectiveDate,
        Description = tx.Description,
        PaymentCurrency = tx.PaymentCurrency,
        DueValue = tx.DueValue,
        PaidValue = tx.PaidValue,
        EffectiveValue = tx.EffectiveValue,
        PaymentDetails = tx.PaymentDetails,
        ExternalIdentifier = tx.ExternalIdentifier,
        Created = tx.Created,
        Changed = tx.Changed,
    };
}
