namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Counterparty as it is read back: who sits on the other side of a transaction
/// </summary>
public record PersonResponse
{
    /// <summary>
    /// Id to send as 'counterpartyId' on a transaction, where 0 means nobody
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// How the person or company is shown on a transaction
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Soft delete flag, nothing filters by it, the client decides what to show
    /// </summary>
    public bool IsDeleted { get; set; }

    /// <summary>
    /// Mapping from the library's record
    /// </summary>
    public static PersonResponse From(Tables.Person person) => new()
    {
        Id = person.Id,
        Name = person.Name,
        IsDeleted = person.IsDeleted,
    };
}
