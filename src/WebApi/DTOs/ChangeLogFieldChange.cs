namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// One field that changed on an event
/// </summary>
public record ChangeLogFieldChange
{
    /// <summary>
    /// Column of the library record that changed, as the library names it
    /// </summary>
    public string FieldName { get; set; } = string.Empty;
    /// <summary>
    /// Value before the change, exactly as stored.
    /// <see cref="ChangeLogEntryResponse.NoValue"/> means there was none
    /// </summary>
    public string OldValue { get; set; } = string.Empty;
    /// <summary>
    /// Value after the change, exactly as stored
    /// </summary>
    public string NewValue { get; set; } = string.Empty;
}
