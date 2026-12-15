namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// New value of a single preference
/// </summary>
public record PreferenceRequest
{
    /// <summary>
    /// Free text up to 512 characters, replacing the whole value of that name: a preference is
    /// one loose setting, not a blob holding several
    /// </summary>
    public string Value { get; set; } = string.Empty;
}
