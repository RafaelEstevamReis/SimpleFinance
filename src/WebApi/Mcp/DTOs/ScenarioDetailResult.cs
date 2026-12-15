namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// A scenario with the hypothetical movements it holds. None of it is money: nothing here reaches
/// a balance, a report or the change log until someone writes the transactions for real
/// </summary>
public record ScenarioDetailResult
{
    /// <summary>
    /// The scenario itself. Being active does not exclude the others: active scenarios are
    /// projected together, so comparing two of them is projecting twice
    /// </summary>
    public ScenarioResponse Scenario { get; set; } = new();
    /// <summary>
    /// Its items, each one a hypothetical transaction: one wallet, one date, one value.
    /// A parcelling is N items, never a rule
    /// </summary>
    public ScenarioItemResponse[] Items { get; set; } = [];
    /// <summary>
    /// Sum of the items' values, which is only meaningful when they all sit on wallets of the
    /// same currency — nothing here converts anything
    /// </summary>
    public decimal ItemsTotal { get; set; }
}
