namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Scenario to create or update: a named set of hypothetical movements.
/// Scenarios never touch the real transactions
/// </summary>
public record ScenarioRequest
{
    /// <summary>
    /// Name of the scenario, how it is told apart from the other ones being composed
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Free text saying what the scenario assumes, null when there is nothing to say
    /// </summary>
    public string? Description { get; set; }
    /// <summary>
    /// Active scenarios are composed together by the projection, they are not exclusive
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// Mapping into the library's record, with the id of the row being written: 0 creates
    /// </summary>
    public Tables.Scenario ToTable(long id) => new()
    {
        Id = id,
        Name = Name,
        Description = Description,
        IsActive = IsActive,
    };
}
