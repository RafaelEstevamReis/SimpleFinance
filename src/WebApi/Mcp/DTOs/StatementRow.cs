namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// One line of a wallet statement: the movement and the balance right after it
/// </summary>
public record StatementRow
{
    /// <summary>
    /// The movement itself, to be displayed by its effective date and effective value
    /// </summary>
    public TransactionResponse Transaction { get; set; } = new();
    /// <summary>
    /// Balance of the wallet after this row, in the wallet's currency. A reversed row leaves it
    /// unchanged, since reversed rows count in no balance
    /// </summary>
    public decimal RunningBalance { get; set; }
    /// <summary>
    /// False for a reversed row: it is shown for the record and strikes through, but no balance
    /// ever sees it
    /// </summary>
    public bool Counted { get; set; }
}
