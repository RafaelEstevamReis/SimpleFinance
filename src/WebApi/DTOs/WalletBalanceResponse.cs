namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Balance of a wallet, always in the wallet's own BaseCurrency.
/// Balances of different currencies are never summed
/// </summary>
public record WalletBalanceResponse
{
    /// <summary>
    /// Wallet this figure belongs to
    /// </summary>
    public long WalletId { get; set; }
    /// <summary>
    /// Name of the wallet, carried so the figure can be shown without a second call
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Currency the balance is expressed in, which is the wallet's own and never converted
    /// </summary>
    public string BaseCurrency { get; set; } = string.Empty;
    /// <summary>
    /// Sum of the wallet's transactions, in BaseCurrency: the committed balance, or the
    /// projection when a date was asked for. 0 means the rows cancel out or there are none
    /// </summary>
    public decimal Balance { get; set; }
}
