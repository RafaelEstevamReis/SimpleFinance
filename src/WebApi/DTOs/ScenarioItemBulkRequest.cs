namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Item of a bulk upsert, where each entry chooses between creating and updating
/// </summary>
public record ScenarioItemBulkRequest : ScenarioItemRequest
{
    /// <summary>
    /// 0 creates a new item, an existing id replaces that item
    /// </summary>
    public long Id { get; set; }
}
