namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// A brand new account. The Key is shown here and nowhere else, store it
/// </summary>
public record CreateAccountResponse
{
    /// <summary>
    /// The account Key, send it on every request to authenticate
    /// </summary>
    public Guid Key { get; set; }
    /// <summary>
    /// The name that was sent, empty when none was
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// When the account was created, UTC
    /// </summary>
    public DateTime Created { get; set; }
}
