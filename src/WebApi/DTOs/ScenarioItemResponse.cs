namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Item of a scenario as it is read back: a hypothetical movement, never money,
/// so it appears in projections and in no balance
/// </summary>
public record ScenarioItemResponse
{
    /// <summary>
    /// Id of the item, to address it under its scenario
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// Scenario that owns the item
    /// </summary>
    public long ScenarioId { get; set; }
    /// <summary>
    /// Wallet the hypothetical movement would land on
    /// </summary>
    public long WalletId { get; set; }
    /// <summary>
    /// Category that gave the value its sign, 0 when the sent sign was kept
    /// </summary>
    public long CategoryId { get; set; }
    /// <summary>
    /// UTC date the movement is assumed to happen on, the only date an item has
    /// </summary>
    public DateTime Date { get; set; }
    /// <summary>
    /// Value as stored, already signed: expenses negative, income positive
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
    /// Free slot for external applications, returned exactly as sent, null when unused
    /// </summary>
    public string? ExternalIdentifier { get; set; }

    /// <summary>
    /// Mapping from the library's record
    /// </summary>
    public static ScenarioItemResponse From(Tables.ScenarioItem item) => new()
    {
        Id = item.Id,
        ScenarioId = item.ScenarioId,
        WalletId = item.WalletId,
        CategoryId = item.CategoryId,
        Date = item.Date,
        Value = item.Value,
        Name = item.Name,
        IsEnabled = item.IsEnabled,
        ExternalIdentifier = item.ExternalIdentifier,
    };
}
