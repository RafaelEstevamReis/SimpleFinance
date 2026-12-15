namespace Simple.Finance.WebApi.Mcp.DTOs;

/// <summary>
/// One wallet on the overview: what is committed to it now and what it is projected to hold at
/// the end of the window, both in its own currency
/// </summary>
public record OverviewWallet
{
    /// <summary>
    /// The wallet these two figures belong to
    /// </summary>
    public long WalletId { get; set; }
    /// <summary>
    /// Name of the wallet, carried so the figures can be shown without a second call
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Currency of both figures, which is the wallet's own and never converted
    /// </summary>
    public string Currency { get; set; } = string.Empty;
    /// <summary>
    /// Flagged as deleted. Nothing filters by it, so you decide whether to show the wallet
    /// </summary>
    public bool IsDeleted { get; set; }
    /// <summary>
    /// Every paid row, whatever its date: the home-screen number. On a credit card it is the whole
    /// committed debt, installments ahead included
    /// </summary>
    public decimal CommittedBalance { get; set; }
    /// <summary>
    /// What is left after everything falling due inside the window. Overdue rows are deliberately
    /// not in it — they are reported apart, on <see cref="OverviewResult.Overdue"/>
    /// </summary>
    public decimal ProjectedBalance { get; set; }
}
