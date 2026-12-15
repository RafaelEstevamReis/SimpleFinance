namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Data to create a new account
/// </summary>
public record CreateAccountRequest
{
    /// <summary>
    /// Free text to tell the accounts apart, optional
    /// </summary>
    public string Name { get; set; } = string.Empty;
}
