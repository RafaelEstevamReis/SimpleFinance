namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// A preference of the account, stored on the management database
/// </summary>
public record PreferenceResponse
{
    /// <summary>
    /// Name of the setting, unique per account: lowercase letters, digits and '-',
    /// up to 50 characters, such as 'ui-theme'
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Value as it was stored, free text, never parsed by the service
    /// </summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// Mapping from the management record, which lives beside the account and never inside
    /// the finance data
    /// </summary>
    public static PreferenceResponse From(AccountPreference preference) => new()
    {
        Name = preference.Name,
        Value = preference.Value,
    };
}
