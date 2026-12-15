namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// One movement as a line of a list: when, what, how much — and nothing else. Status and type are
/// not fields here, they are a prefix on the text, the same convention the desktop client uses on
/// its grids: '[Pd] ' paid, '[Rv] ' reversed, nothing at all for a bill still to pay, and '◀ ' / '▶ '
/// for the two legs of a transfer (out of the wallet and into it).
/// The full record — both dates, both values, the counterparty, the audit stamps — is one
/// get_transaction away and belongs to an edit screen, not to a list
/// </summary>
public record TransactionLine
{
    /// <summary>
    /// Id of the movement, which is what every other tool takes
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// Effective date: when it was paid, or when it is due while it is not
    /// </summary>
    public DateTime Date { get; set; }
    /// <summary>
    /// The description with its state prefixed. A row with no prefix is unpaid: if its date has
    /// passed, it is overdue
    /// </summary>
    public string Text { get; set; } = string.Empty;
    /// <summary>
    /// Effective value, in the wallet's currency: what was paid, or what is owed while it is not.
    /// Expenses are negative because their category says so
    /// </summary>
    public decimal Value { get; set; }
    /// <summary>
    /// Wallet the movement sits on
    /// </summary>
    public long WalletId { get; set; }
    /// <summary>
    /// Category that forced its sign, 0 on the legs of a transfer
    /// </summary>
    public long CategoryId { get; set; }
    /// <summary>
    /// When it was agreed to happen, and only when that is not the date above: a bill paid late or
    /// early, an installment charged before its due day. Null when both dates are the same day,
    /// which is the ordinary case — so a write that moved only the due date still shows its work
    /// </summary>
    public DateTime? DueDate { get; set; }

    /// <summary>
    /// A row of the library turned into a line, prefix included
    /// </summary>
    public static TransactionLine From(Tables.Transac tx) => new()
    {
        Id = tx.Id,
        Date = tx.EffectiveDate,
        Text = prefixOf(tx) + tx.Description,
        Value = tx.EffectiveValue,
        WalletId = tx.WalletId,
        CategoryId = tx.CategoryId,
        DueDate = tx.DueDate.Date == tx.EffectiveDate.Date ? null : tx.DueDate,
    };

    /// <summary>
    /// What the row is, in two characters: the state of a simple movement, or the direction of a
    /// transfer leg, which has no state worth showing because the pair always moves together
    /// </summary>
    private static string prefixOf(Tables.Transac tx)
    {
        if (tx.Type == Tables.Transac.TransactionType.WalletTransfer) return tx.DueValue > 0 ? "▶ " : "◀ ";

        return tx.Status switch
        {
            Tables.Transac.PaymentStatus.Paid => "[Pd] ",
            Tables.Transac.PaymentStatus.Reversed => "[Rv] ",
            _ => string.Empty,
        };
    }
}
