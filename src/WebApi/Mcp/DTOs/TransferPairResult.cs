namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// The two legs a transfer is made of, as lines. They always move together: editing or settling one
/// alone would leave the pair disagreeing with itself, which is why the transaction tools refuse a leg
/// </summary>
public record TransferPairResult
{
    /// <summary>
    /// Leg that left the source wallet, always negative and prefixed '◀'
    /// </summary>
    public TransactionLine Source { get; set; } = new();
    /// <summary>
    /// Leg that entered the destination wallet, always positive and prefixed '▶'
    /// </summary>
    public TransactionLine Destination { get; set; } = new();
}
