namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// Everything needed to write a transaction: the wallets, the categories and the people,
/// in one answer instead of three calls
/// </summary>
public record ReferenceDataResult
{
    /// <summary>
    /// Every wallet of the account, each carrying the currency its transactions must match
    /// </summary>
    public WalletResponse[] Wallets { get; set; } = [];
    /// <summary>
    /// Every category, which is where the sign of a transaction comes from
    /// </summary>
    public CategoryResponse[] Categories { get; set; } = [];
    /// <summary>
    /// Every counterparty, optional on a transaction, empty when the person tracks nobody
    /// </summary>
    public PersonResponse[] Persons { get; set; } = [];
}
