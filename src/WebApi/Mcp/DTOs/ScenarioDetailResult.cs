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
    /// How many items the scenario holds. It is counted even when the items themselves are not
    /// listed, because an empty list and a scenario nobody asked the items of read the same
    /// </summary>
    public int ItemCount { get; set; }
    /// <summary>
    /// Sum of the items' values, which is only meaningful when they all sit on wallets of the
    /// same currency — nothing here converts anything. Always the real total, listed or not
    /// </summary>
    public decimal ItemsTotal { get; set; }
    /// <summary>
    /// Its items, each one a hypothetical transaction: one wallet, one date, one value.
    /// A parcelling is N items, never a rule. Null on the list: ask for one scenario to get them
    /// </summary>
    public ScenarioItemResponse[]? Items { get; set; }
}
