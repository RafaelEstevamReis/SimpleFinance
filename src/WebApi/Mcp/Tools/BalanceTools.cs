namespace Simple.Finance.WebApi.Mcp.Tools;

using ModelContextProtocol.Server;
using Simple.Finance.WebApi.AccountManagement;
using Simple.Finance.WebApi.DTOs;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Security.Claims;

/// <summary>
/// The three balances. They answer different questions and are allowed to disagree
/// </summary>
[McpServerToolType]
public class BalanceTools(ManagerCache managers, AccountWriteLock locks) : AccountToolsBase(managers, locks)
{
    [McpServerTool(Name = "get_balances", Title = "Balance of every wallet", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Balance of every wallet, each one in its own currency — never sum two currencies.
        Without 'atDate' it is the committed balance: every paid row, whatever its date. That is
        the home-screen number, and on a credit card it is the whole debt, installments ahead
        included. With 'atDate' it is a projection: paid rows before that date plus what falls due
        until then. The projection deliberately ignores overdue rows, so never add them in by
        hand — list them separately with list_overdue.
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
        Paid rows of one wallet whose payment date has already passed: the number to reconcile
        against a bank statement. On a debit account it equals the committed balance. On a credit
        card it is NOT the debt — a card whose installments have not been charged yet reports
        zero — so never quote it as a card's balance.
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
