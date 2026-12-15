namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// Who this Key belongs to and where that account's money is kept. Reading it is what creates
/// and initializes the finance database when the account has never been touched
/// </summary>
public record AccountInfoResult
{
    /// <summary>
    /// The account behind the Key of this call. There is no way to list or recover accounts:
    /// whoever holds the Key is this account
    /// </summary>
    public AccountResponse Account { get; set; } = new();
    /// <summary>
    /// The finance database of this account: its file, its size and its last backup.
    /// One account is one isolated database and no other account can see it
    /// </summary>
    public AccountDatabaseResponse Database { get; set; } = new();
}
