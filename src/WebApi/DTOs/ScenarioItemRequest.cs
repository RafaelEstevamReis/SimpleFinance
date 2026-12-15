namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Item of a scenario: one hypothetical movement on one wallet, at one date.
/// The sign comes from the category, so positive values are fine
/// </summary>
public record ScenarioItemRequest
{
    /// <summary>
    /// Wallet the hypothetical movement would land on, so a scenario is projected per wallet
    /// </summary>
    public long WalletId { get; set; }
    /// <summary>
    /// 0 leaves the item uncategorised, and then the sent sign is kept
    /// </summary>
    public long CategoryId { get; set; }
    /// <summary>
    /// UTC date the movement is assumed to happen on: a scenario item has one date,
    /// not the plan and cash pair a transaction carries
    /// </summary>
    public DateTime Date { get; set; }
    /// <summary>
    /// Must not be zero. The category decides whether it is stored negative or positive
    /// </summary>
    public decimal Value { get; set; }
    /// <summary>
    /// Label of the item, how it reads on the projection
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Disabled items stay on the scenario but are ignored by the projection
    /// </summary>
    public bool IsEnabled { get; set; }
    /// <summary>
    /// Free slot for external applications: the library never reads it,
    /// it is stored and returned as sent
    /// </summary>
    public string? ExternalIdentifier { get; set; }

    /// <summary>
    /// Mapping into the library's record, under the scenario that owns it: id 0 creates.
    /// It is never a transaction, so no balance ever sees it
    /// </summary>
    public Tables.ScenarioItem ToTable(long id, long scenarioId) => new()
    {
        Id = id,
        ScenarioId = scenarioId,
        WalletId = WalletId,
        CategoryId = CategoryId,
        Date = Date,
        Value = Value,
        Name = Name,
        IsEnabled = IsEnabled,
        ExternalIdentifier = ExternalIdentifier,
    };
}
