namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// The account behind the current Key
/// </summary>
public record AccountResponse
{
    /// <summary>
    /// The Key that authenticated this call, echoed back
    /// </summary>
    public Guid Key { get; set; }
    /// <summary>
    /// Free text chosen when the account was created, may be empty
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// When the account was created, UTC
    /// </summary>
    public DateTime Created { get; set; }
    /// <summary>
    /// Last time this Key was used, UTC
    /// </summary>
    public DateTime LastAccess { get; set; }
}
