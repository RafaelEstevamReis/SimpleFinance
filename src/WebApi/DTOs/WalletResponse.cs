namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Wallet as it is read back: a place money sits, with the currency its balance is in
/// </summary>
public record WalletResponse
{
    /// <summary>
    /// Id to send as 'walletId' on a transaction or a balance call
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// Free slot for external applications, stored and returned as sent. 0 means unused
    /// </summary>
    public int ExternallType { get; set; }
    /// <summary>
    /// Name of the wallet, how the account is told apart on screen
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Free text about the wallet, empty when there is nothing to say
    /// </summary>
    public string Description { get; set; } = string.Empty;
    /// <summary>
    /// Currency of everything inside this wallet, and of its balance: never converted,
    /// never summed with another wallet's
    /// </summary>
    public string BaseCurrency { get; set; } = string.Empty;
    /// <summary>
    /// Soft delete flag, nothing filters by it, the client decides what to show
    /// </summary>
    public bool IsDeleted { get; set; }

    /// <summary>
    /// Mapping from the library's record
    /// </summary>
    public static WalletResponse From(Tables.Wallet wallet) => new()
    {
        Id = wallet.Id,
        ExternallType = wallet.ExternallType,
        Name = wallet.Name,
        Description = wallet.Description,
        BaseCurrency = wallet.BaseCurrency,
        IsDeleted = wallet.IsDeleted,
    };
}
