namespace Simple.Finance.WebApi.Mcp;

/// <summary>
/// The MCP server: the same account, the same Manager and the same library rules as the REST
/// surface, exposed as tools for agents. It is deliberately not a mirror of the controllers —
/// a tool costs context on every call, so the surface is the operations an agent actually
/// performs, with the reporting cuts computed here instead of in the agent's head
/// </summary>
internal static class McpSetup
{
    /// <summary>
    /// Where the Streamable HTTP endpoint lives
    /// </summary>
    public const string Route = "/mcp";
    /// <summary>
    /// CORS policy of the MCP endpoint: no browser origin is allowed. MCP clients are not
    /// browsers, and the endpoint carries a credential that grants full access to one account
    /// </summary>
    public const string CorsPolicy = "McpNoBrowser";

    /// <summary>
    /// Registers the MCP server: the stateless Streamable HTTP transport — nothing is kept
    /// between calls, every tool starts from the request's account Key — the tool types with
    /// <see cref="McpJson.Options"/>, the guide resource, and a call filter turning the
    /// library's validation exceptions into tool errors, since
    /// <see cref="Filters.DomainExceptionFilter"/> only covers the MVC pipeline
    /// </summary>
    public static IServiceCollection AddFinanceMcp(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton<AccountWriteLock>();

        services.AddCors(options => options.AddPolicy(CorsPolicy, policy => policy.WithOrigins()));

        services.AddMcpServer(options =>
                {
                    options.ServerInfo = new Implementation { Name = ApiInfo.Title, Version = ApiInfo.Version };
                    options.ServerInstructions = McpInstructions.Text;
                })
                // Stateless is what the 2026-07-28 revision expects on the wire, and this server
                // has nothing to keep between calls: every tool starts from the account's Key
                .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
                .WithTools<AccountTools>(McpJson.Options)
                .WithTools<ReferenceTools>(McpJson.Options)
                .WithTools<BalanceTools>(McpJson.Options)
                .WithTools<ReportTools>(McpJson.Options)
                .WithTools<TransactionTools>(McpJson.Options)
                .WithTools<TransferTools>(McpJson.Options)
                .WithTools<RenameTools>(McpJson.Options)
                .WithTools<InvoiceTools>(McpJson.Options)
                .WithTools<ScenarioTools>(McpJson.Options)
                .WithTools<ChangeLogTools>(McpJson.Options)
                .WithTools<ImportTools>(McpJson.Options)
                .WithResources<GuideResource>()
                .WithRequestFilters(filters =>
                {
                    // The library validates by throwing, and those are the caller's errors, not
                    // server faults. DomainExceptionFilter does this for MVC and never sees an
                    // MCP call: without it the agent would get an opaque failure instead of the
                    // message naming the field it got wrong
                    filters.AddCallToolFilter(next => async (context, cancellationToken) =>
                    {
                        try
                        {
                            return await next(context, cancellationToken);
                        }
                        catch (Exception ex) when (isDomainError(ex))
                        {
                            return new CallToolResult
                            {
                                IsError = true,
                                Content = [new TextContentBlock { Text = ex.Message }],
                            };
                        }
                    });

                    // A resource read has no 'isError' to carry the reason, and anything that is
                    // not an McpException reaches the caller as 'An error occurred' — so the
                    // message, which is what says where the list of sections is, is rethrown as one
                    filters.AddReadResourceFilter(next => async (context, cancellationToken) =>
                    {
                        try
                        {
                            return await next(context, cancellationToken);
                        }
                        catch (Exception ex) when (isDomainError(ex))
                        {
                            throw new McpException(ex.Message);
                        }
                    });
                });

        return services;
    }

    /// <summary>
    /// Whether the failure is the caller's doing — a rule of the library or of a tool — and not a
    /// fault of the service
    /// </summary>
    private static bool isDomainError(Exception ex)
        => ex is ArgumentException or InvalidOperationException or NotImplementedException;

    /// <summary>
    /// Maps the endpoint. The authorization fallback policy covers it like every other route,
    /// so a call without a Key is rejected before any tool runs
    /// </summary>
    public static IEndpointConventionBuilder MapFinanceMcp(this IEndpointRouteBuilder endpoints)
        => endpoints.MapMcp(Route).RequireCors(CorsPolicy);
}
