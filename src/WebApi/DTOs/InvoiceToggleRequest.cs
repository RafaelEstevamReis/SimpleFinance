namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Mass toggle: the ids to write and the value to write on them.
/// Only the flag is written, every other field of those rows is left alone
/// </summary>
public record InvoiceToggleRequest
{
    /// <summary>
    /// Documents to write the flag on. Ids that do not exist are simply not written
    /// </summary>
    public long[] Ids { get; set; } = [];
    /// <summary>
    /// The value IsCancelled takes. Cancelling hides the document and preserves its Status
    /// </summary>
    public bool State { get; set; }
}
