namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Scenario as it is read back: a named set of hypothetical movements, no money of its own
/// </summary>
public record ScenarioResponse
{
    /// <summary>
    /// Id of the scenario, which its items hang from
    /// </summary>
    public long Id { get; set; }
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
    /// Mapping from the library's record
    /// </summary>
    public static ScenarioResponse From(Tables.Scenario scenario) => new()
    {
        Id = scenario.Id,
        Name = scenario.Name,
        Description = scenario.Description,
        IsActive = scenario.IsActive,
    };
}
