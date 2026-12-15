namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// A sum and the currency it is expressed in. Totals are always reported per currency because
/// nothing here converts anything: two currencies are never added into one number
/// </summary>
public record CurrencyTotal
{
    /// <summary>
    /// Currency of the wallets the rows sit in
    /// </summary>
    public string Currency { get; set; } = string.Empty;
    /// <summary>
    /// Sum of the rows of this currency, signed as they are: expenses negative, income positive
    /// </summary>
    public decimal Total { get; set; }
    /// <summary>
    /// How many rows were summed
    /// </summary>
    public int Count { get; set; }
}
