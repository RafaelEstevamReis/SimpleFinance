namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// A group of fields a <see cref="TransactionDetail"/> may carry. Reading several rows by id was
/// left out of this surface for a long time because N whole records flood a context window; the
/// answer is not to refuse the read but to let the caller pay only for what it came for, so each
/// value here adds one coherent piece of the record and everything else stays out of the JSON
/// </summary>
public enum TransactionField
{
    /// <summary>
    /// 'text': the description with its state prefixed, the same decorated line a search answers.
    /// Ask for it when the answer is to be shown to a person
    /// </summary>
    Text,
    /// <summary>
    /// 'description': the text exactly as stored, with no prefix. This is what a write sent and
    /// what the next write has to send back, so it is the field to verify a write against
    /// </summary>
    Description,
    /// <summary>
    /// 'date': the effective date — paid when paid, due while it is not
    /// </summary>
    Date,
    /// <summary>
    /// 'value': the effective value, signed by the category, in the wallet's currency
    /// </summary>
    Value,
    /// <summary>
    /// 'status' and 'type': whether the row is Unpaid, Paid or Reversed, and whether it is a plain
    /// movement or a leg of a transfer — which decides the tool that may write it
    /// </summary>
    Status,
    /// <summary>
    /// 'dueDate' and 'dueValue': the plan, always, even when it equals the effective pair
    /// </summary>
    Due,
    /// <summary>
    /// 'paymentDate' and 'paidValue': the cash. Both are absent on a row that is not Paid — it
    /// has no cash, and the columns only hold a copy of the due pair
    /// </summary>
    Paid,
    /// <summary>
    /// 'walletId': where the money sits, which also decides the currency
    /// </summary>
    Wallet,
    /// <summary>
    /// 'categoryId': what forced the sign, 0 on the legs of a transfer
    /// </summary>
    Category,
    /// <summary>
    /// 'counterpartyId', 'invoiceId' and 'typeOtherId': who is on the other side, which document
    /// this settles, and the other leg of a transfer. 0 means none
    /// </summary>
    Links,
    /// <summary>
    /// 'paymentDetails', 'externalIdentifier' and 'paymentCurrency': the free text, the bank's own
    /// id and the currency override
    /// </summary>
    Extra,
    /// <summary>
    /// 'created' and 'changed': when the row was written and last touched, in UTC
    /// </summary>
    Stamps,
}
