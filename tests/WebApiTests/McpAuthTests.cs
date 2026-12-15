namespace Simple.Finance.WebApi.Tests;

using Simple.Finance.WebApi.Auth;
using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

/// <summary>
/// The MCP endpoint fails closed, and the Key reaches it on either header
/// </summary>
[Collection(McpHostCollection.Name)]
public class McpAuthTests(McpTestHost host)
{
    [Fact]
    public async Task Endpoint_refuses_a_call_without_a_key()
    {
        using var http = host.Http();
        var response = await http.PostAsync(Mcp.McpSetup.Route, new StringContent("{}"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Endpoint_refuses_an_unknown_key()
    {
        using var http = host.Http();
        http.DefaultRequestHeaders.Add(ApiKeyDefaults.HeaderName, Guid.NewGuid().ToString("D"));

        var response = await http.PostAsync(Mcp.McpSetup.Route, new StringContent("{}"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Key_is_accepted_as_a_bearer_token()
    {
        var accountKey = host.NewAccount();

        await using var client = await host.ConnectWithBearerAsync(accountKey.ToString("D"));
        var reference = await client.CallJsonAsync("get_reference_data");

        Assert.Equal(0, reference.GetProperty("wallets").GetArrayLength());
    }

    [Fact]
    public async Task A_bearer_token_that_is_not_a_key_is_refused()
    {
        using var http = host.Http();
        http.DefaultRequestHeaders.Add("Authorization", "Bearer not-a-guid");

        var response = await http.PostAsync(Mcp.McpSetup.Route, new StringContent("{}"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Accounts_cannot_see_each_other()
    {
        var mine = host.NewAccount();
        var theirs = host.NewAccount();

        await using var myClient = await host.ConnectAsync(mine);
        await myClient.CallJsonAsync("save_wallet", new { id = 0, name = "Mine", baseCurrency = "BRL" });

        await using var theirClient = await host.ConnectAsync(theirs);
        var theirReference = await theirClient.CallJsonAsync("get_reference_data");

        Assert.Equal(0, theirReference.GetProperty("wallets").GetArrayLength());
    }
}
