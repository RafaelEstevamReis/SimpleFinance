namespace Simple.Finance.WebApi.Tests;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Simple.Finance.WebApi.AccountManagement;
using Simple.Finance.WebApi.Auth;
using Simple.Finance.WebApi.DataConverters;
using Simple.Finance.WebApi.Filters;
using Simple.Finance.WebApi.Importing;
using Simple.Finance.WebApi.Mcp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

/// <summary>
/// The real service, on a loopback port: the same authentication, the same fallback policy and
/// the same MCP wiring Program.cs composes. Tests talk to it with a real MCP client, so what is
/// exercised is the transport, the authentication and the serialization, not a mock of them
/// </summary>
public sealed class McpTestHost : IAsyncDisposable
{
    private readonly WebApplication app;

    public string BaseUrl { get; }
    public ManagementDb Management { get; }

    public McpTestHost()
    {
        AppPaths.EnsureFolders();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();

        builder.Services.AddSingleton<ManagementDb>();
        builder.Services.AddMemoryCache();
        builder.Services.AddSingleton<ManagerCache>();
        builder.Services.AddSingleton<StagingCache>();

        builder.Services.AddAuthentication(ApiKeyDefaults.Scheme)
                        .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyDefaults.Scheme, null);
        builder.Services.AddAuthorization(cfg => cfg.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        // The controllers are here because the import door is one of them: the file goes up as an
        // upload and the MCP tool commits the handle, so the suite has to drive both halves
        builder.Services.AddControllers(cfg => cfg.Filters.Add<DomainExceptionFilter>())
                        // The entry assembly here is the test one, so the controllers have to be
                        // pointed at explicitly or every route answers 404
                        .AddApplicationPart(typeof(Controllers.ImportController).Assembly)
                        .AddJsonOptions(cfg =>
                        {
                            cfg.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter());
                            cfg.JsonSerializerOptions.Converters.Add(new NullableUtcDateTimeConverter());
                            cfg.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                        });

        builder.Services.AddFinanceMcp();

        app = builder.Build();
        Management = app.Services.GetRequiredService<ManagementDb>();
        Management.Initialize();

        app.UseCors();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.MapFinanceMcp();

        app.StartAsync().GetAwaiter().GetResult();

        BaseUrl = app.Services.GetRequiredService<IServer>()
                     .Features.Get<IServerAddressesFeature>()!
                     .Addresses.First();
    }

    /// <summary>
    /// A brand new account, isolated from every other one
    /// </summary>
    public Guid NewAccount() => Management.CreateAccount("test").Key;

    /// <summary>
    /// A client authenticated with the Key on the <see cref="ApiKeyDefaults.HeaderName"/> header
    /// </summary>
    public Task<McpClient> ConnectAsync(Guid accountKey)
        => connectAsync(new Dictionary<string, string> { [ApiKeyDefaults.HeaderName] = accountKey.ToString("D") });

    /// <summary>
    /// A client authenticated with the Key as a bearer token
    /// </summary>
    public Task<McpClient> ConnectWithBearerAsync(string token)
        => connectAsync(new Dictionary<string, string> { ["Authorization"] = $"Bearer {token}" });

    /// <summary>
    /// A client carrying no credential at all
    /// </summary>
    public Task<McpClient> ConnectAnonymouslyAsync() => connectAsync([]);

    public HttpClient Http() => new() { BaseAddress = new Uri(BaseUrl) };

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync();
        await app.DisposeAsync();
    }

    private Task<McpClient> connectAsync(Dictionary<string, string> headers)
        => McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri($"{BaseUrl}{McpSetup.Route}"),
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = headers,
        }));
}

/// <summary>
/// One host for the whole suite: the accounts are isolated by their Keys, and a host per test
/// would have several processes writing the same management database
/// </summary>
[CollectionDefinition(Name)]
public class McpHostCollection : ICollectionFixture<McpTestHost>
{
    public const string Name = "mcp-host";
}

public static class McpToolExtensions
{
    /// <summary>
    /// Calls a tool and parses its JSON payload, failing the test when the tool answered an error
    /// </summary>
    public static async Task<JsonElement> CallJsonAsync(this McpClient client, string tool, object? arguments = null)
    {
        var result = await client.CallToolAsync(tool, argumentsOf(arguments), cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(result.IsError is true, TextOf(result));

        return JsonDocument.Parse(TextOf(result)).RootElement.Clone();
    }

    /// <summary>
    /// Calls a tool whose answer is a sentence and not a JSON payload
    /// </summary>
    public static async Task<string> CallTextAsync(this McpClient client, string tool, object? arguments = null)
    {
        var result = await client.CallToolAsync(tool, argumentsOf(arguments), cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(result.IsError is true, TextOf(result));

        return TextOf(result);
    }

    /// <summary>
    /// Calls a tool expecting it to be refused, and answers the message the caller gets
    /// </summary>
    public static async Task<string> CallExpectingErrorAsync(this McpClient client, string tool, object? arguments = null)
    {
        var result = await client.CallToolAsync(tool, argumentsOf(arguments), cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(result.IsError is true, "Tool was expected to fail");

        return TextOf(result);
    }

    /// <summary>
    /// Raw text of a tool answer, which is the JSON of its result
    /// </summary>
    public static string TextOf(CallToolResult result)
        => string.Concat(result.Content.OfType<TextContentBlock>().Select(o => o.Text));

    private static IReadOnlyDictionary<string, object?>? argumentsOf(object? arguments)
    {
        if (arguments is null) return null;
        if (arguments is IReadOnlyDictionary<string, object?> ready) return ready;

        var json = JsonSerializer.SerializeToElement(arguments);

        return json.EnumerateObject().ToDictionary(o => o.Name, o => (object?)o.Value);
    }
}
