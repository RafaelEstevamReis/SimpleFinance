namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// Gross movement of one wallet over a window: what came in and what went out, counted apart and
/// never compensated. 100 in and 50 out is 100 and 50 — netting them would erase the 100, which is
/// the very number a tax report is asking for.
/// <para>
/// Plain movements and transfer legs are separated because they are asked for separately; the
/// institution reports the sum of both, and adding them is the caller's to do
/// </para>
/// </summary>
public record WalletFlowResult
{
    /// <summary>
    /// Everything that entered the wallet on a plain transaction, as a positive magnitude
    /// </summary>
    public decimal SimpleInflow { get; set; }
    /// <summary>
    /// Everything that left the wallet on a plain transaction, as a positive magnitude
    /// </summary>
    public decimal SimpleOutflow { get; set; }
    /// <summary>
    /// Everything that entered the wallet on a transfer leg, as a positive magnitude
    /// </summary>
    public decimal TransferInflow { get; set; }
    /// <summary>
    /// Everything that left the wallet on a transfer leg, as a positive magnitude
    /// </summary>
    public decimal TransferOutflow { get; set; }
}
