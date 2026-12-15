namespace Simple.Finance.WebApi.AccountManagement.Tables;

/// <summary>
/// An account of this service. The Key is the credential AND the name of the
/// finance database file, whoever holds it has full access to that database
/// </summary>
public record Account
{
    /// <summary>
    /// The credential and, at the same time, the name of this account's finance database file.
    /// It is returned only once, when the account is created, and cannot be recovered later
    /// </summary>
    [PrimaryKey]
    public Guid Key { get; set; }
    /// <summary>
    /// Free text to tell the accounts apart, not a credential
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// UTC instant the account was created, never changes
    /// </summary>
    public DateTime Created { get; set; }
    /// <summary>
    /// UTC instant of the last authenticated request, stamped on every one of them
    /// </summary>
    public DateTime LastAccess { get; set; }
    /// <summary>
    /// Disabled accounts are rejected by the authentication, the database file is kept
    /// </summary>
    public bool IsEnabled { get; set; } = true;
}
