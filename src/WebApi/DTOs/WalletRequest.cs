namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Wallet to create or update: an account, a card, cash, a broker
/// </summary>
public record WalletRequest
{
    /// <summary>
    /// Free slot for external applications: the library never reads or validates it,
    /// it is stored and returned as sent. 0 means unused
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
    /// Currency of everything inside this wallet. Transactions must match it
    /// </summary>
    public string BaseCurrency { get; set; } = string.Empty;
    /// <summary>
    /// Soft delete flag, nothing filters by it, the client decides what to show
    /// </summary>
    public bool IsDeleted { get; set; }

    /// <summary>
    /// The wallet as the library stores it, under the id being written: 0 creates a new one
    /// </summary>
    public Tables.Wallet ToTable(long id) => new()
    {
        Id = id,
        ExternallType = ExternallType,
        Name = Name,
        Description = Description,
        BaseCurrency = BaseCurrency,
        IsDeleted = IsDeleted,
    };
}
