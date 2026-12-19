namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// One whole movement, with each pair of fields folded to what actually happened. The REST
/// surface answers <see cref="WebApi.DTOs.TransactionResponse"/>, which always carries all six
/// date and value fields; an agent reads this one into a context window, and three of six are
/// a copy of another or a number nobody ever wrote.
/// <para>
/// The date and the value are the SAME decision taken twice, independently of each other:
/// </para>
/// <list type="bullet">
/// <item>it did not happen (Unpaid, or Reversed — a reversal is a movement that did not occur):
/// only the due side, because there is no second date and no second value to tell apart</item>
/// <item>it happened as agreed: only the effective side, which is what both sides say</item>
/// <item>it happened differently: both sides, because that difference is the information —
/// a bill paid late, an amount that came with interest</item>
/// </list>
/// So a row paid on its due date with interest carries 'effectiveDate' and the pair
/// 'dueValue'/'paidValue': the date agreed, the value did not. 'status' always travels, since
/// it is what says which of the three a reader is looking at
/// </summary>
public record TransactionRecord
{
    /// <summary>
    /// Id of the row, which every other tool takes
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// Wallet the money moved on, and whose currency the values are in
    /// </summary>
    public long WalletId { get; set; }
    /// <summary>
    /// Category the sign came from, 0 only on the legs of a transfer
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
    /// Simple or WalletTransfer: a leg is written through update_transfer and nothing else
    /// </summary>
    public Tables.Transac.TransactionType Type { get; set; }
    /// <summary>
    /// The other leg of a transfer, 0 otherwise
    /// </summary>
    public long TypeOtherId { get; set; }
    /// <summary>
    /// Unpaid, Paid or Reversed — and which pair of fields below is present
    /// </summary>
    public Tables.Transac.PaymentStatus Status { get; set; }
    /// <summary>
    /// Text the row is read by, series label included and no state prefix
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// When it is owed. Absent on a row that happened on the agreed date
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? DueDate { get; set; }
    /// <summary>
    /// When the money moved. Present only when it differs from the agreed date
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? PaymentDate { get; set; }
    /// <summary>
    /// The one date there is, when the money moved on the day it was due
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? EffectiveDate { get; set; }

    /// <summary>
    /// What is owed, signed by the category. Absent on a row that happened at the agreed amount
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? DueValue { get; set; }
    /// <summary>
    /// What actually moved. Present only when it differs from the agreed amount
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? PaidValue { get; set; }
    /// <summary>
    /// The one value there is, when what moved is what was owed
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? EffectiveValue { get; set; }

    /// <summary>
    /// Currency the row was paid in, empty when it inherits the wallet's
    /// </summary>
    public string PaymentCurrency { get; set; } = string.Empty;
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
    /// When the row was written, UTC
    /// </summary>
    public DateTime Created { get; set; }
    /// <summary>
    /// When the row was last touched, UTC
    /// </summary>
    public DateTime Changed { get; set; }

    /// <summary>
    /// The row with both axes folded by what happened to it
    /// </summary>
    public static TransactionRecord From(Tables.Transac tx)
    {
        // Reversed is not a third state here: the movement did not happen, so it has no second
        // date and no second value, exactly like a row still waiting to be paid
        var happened = tx.Status == Tables.Transac.PaymentStatus.Paid;

        var (dueDate, paymentDate, effectiveDate) = fold(happened, tx.DueDate, tx.PaymentDate);
        var (dueValue, paidValue, effectiveValue) = fold(happened, tx.DueValue, tx.PaidValue);

        return new TransactionRecord
        {
            Id = tx.Id,
            WalletId = tx.WalletId,
            CategoryId = tx.CategoryId,
            CounterpartyId = tx.CounterpartyId,
            InvoiceId = tx.InvoiceId,
            Type = tx.Type,
            TypeOtherId = tx.TypeOtherId,
            Status = tx.Status,
            Description = tx.Description,
            DueDate = dueDate,
            PaymentDate = paymentDate,
            EffectiveDate = effectiveDate,
            DueValue = dueValue,
            PaidValue = paidValue,
            EffectiveValue = effectiveValue,
            PaymentCurrency = tx.PaymentCurrency,
            PaymentDetails = tx.PaymentDetails,
            ExternalIdentifier = tx.ExternalIdentifier,
            Created = tx.Created,
            Changed = tx.Changed,
        };
    }

    /// <summary>
    /// One axis — the dates, or the values — folded to what it has to say: the plan alone while
    /// nothing happened, the single effective figure when both sides agree, and both sides when
    /// they do not. Written once and called twice, because deciding it twice is how the two
    /// axes end up disagreeing about the same row
    /// </summary>
    private static (T? due, T? paid, T? effective) fold<T>(bool happened, T due, T paid)
        where T : struct, IEquatable<T>
        => !happened ? (due, null, null)
         : due.Equals(paid) ? (null, null, paid)
         : (due, paid, null);
}
