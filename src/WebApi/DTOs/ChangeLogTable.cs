namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Tables that keep a change history
/// </summary>
public enum ChangeLogTable
{
    /// <summary>
    /// History of a wallet
    /// </summary>
    Wallet,
    /// <summary>
    /// History of a category. Its IsExpense is immutable, so it never appears as a change
    /// </summary>
    Category,
    /// <summary>
    /// History of a person
    /// </summary>
    Person,
    /// <summary>
    /// History of a transaction, stored by the library under the name 'Transac'
    /// </summary>
    Transaction,
}
