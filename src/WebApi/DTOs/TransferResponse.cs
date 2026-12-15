namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Both legs of a transfer
/// </summary>
public record TransferResponse
{
    /// <summary>
    /// Leg that left the source wallet, always negative
    /// </summary>
    public TransactionResponse Source { get; set; } = new();
    /// <summary>
    /// Leg that entered the destination wallet, always positive
    /// </summary>
    public TransactionResponse Destination { get; set; } = new();
}
