namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Counterparty to create or update: employer, landlord, market, a friend
/// </summary>
public record PersonRequest
{
    /// <summary>
    /// How the person or company is shown on a transaction, required and the only
    /// identification a counterparty has
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Soft delete flag, nothing filters by it, the client decides what to show
    /// </summary>
    public bool IsDeleted { get; set; }

    /// <summary>
    /// Mapping into the library's record, with the id of the row being written: 0 creates
    /// </summary>
    public Tables.Person ToTable(long id) => new()
    {
        Id = id,
        Name = Name,
        IsDeleted = IsDeleted,
    };
}
