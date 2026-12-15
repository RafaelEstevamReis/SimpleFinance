namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// The three balances. They answer different questions and are allowed to disagree
/// </summary>
[McpServerToolType]
public class BalanceTools(ManagerCache managers, AccountWriteLock locks) : AccountToolsBase(managers, locks)
{
    [McpServerTool(Name = "get_balances", Title = "Balance of every wallet", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Balance of every wallet, each in its own currency — never sum two. Without 'atDate' it is the
        committed balance: every paid row, whatever its date, which on a card is the whole debt. With
        'atDate' it is a projection that adds what falls due until then and deliberately ignores overdue
        rows — list those apart with list_overdue and never add them in. finance://guide/balances.
        """)]
    public WalletBalanceResponse[] GetBalances(ClaimsPrincipal? user,
        [Description("UTC date to project to. Omit for the committed balance")] DateTime? atDate = null)
    {
        var manager = Read(user);

        var balances = (atDate is null ? manager.GetWalletsBalance() : manager.GetWalletsBalance(atDate.Value))
            .ToDictionary(o => o.WalletId, o => o.Balance);

        // Wallets without transactions are absent from the query, they are still worth reporting as zero
        return [.. manager.GetWallets().Select(wallet => new WalletBalanceResponse
        {
            WalletId = wallet.Id,
            Name = wallet.Name,
            BaseCurrency = wallet.BaseCurrency,
            Balance = balances.GetValueOrDefault(wallet.Id, 0m),
        })];
    }

    [McpServerTool(Name = "get_cleared_balance", Title = "What has actually cleared on a wallet", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Paid rows of one wallet whose payment date has already passed: the number to reconcile against a
        bank statement. NOT a card's debt — a card whose installments are not charged yet reports zero.
        """)]
    public WalletBalanceResponse GetClearedBalance(ClaimsPrincipal? user, long walletId)
    {
        var manager = Read(user);
        var wallet = manager.GetWallets().FirstOrDefault(o => o.Id == walletId)
            ?? throw new InvalidOperationException($"Invalid Wallet Id: {walletId}");

        return new WalletBalanceResponse
        {
            WalletId = wallet.Id,
            Name = wallet.Name,
            BaseCurrency = wallet.BaseCurrency,
            Balance = manager.GetWalletBalance(walletId),
        };
    }
}
