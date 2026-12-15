namespace Simple.Finance.WebApi.Mcp;

/// <summary>
/// Serialization of the MCP surface. The options configured on AddControllers do not reach the
/// MCP server: it marshals tool arguments and results with its own, so the same converters are
/// declared here. Without them dates would travel without their 'Z' — SQLite hands them back as
/// Unspecified — and every balance, due date and window the agent reasons about would shift
/// </summary>
internal static class McpJson
{
    /// <summary>
    /// Serialization options every MCP tool is marshalled with: web defaults plus the UTC date
    /// converters and enums as names. Frozen, so the same instance is shared by all tools
    /// </summary>
    public static JsonSerializerOptions Options { get; } = create();

    /// <summary>
    /// Built once: the web defaults plus the converters the MCP pipeline would otherwise lack
    /// </summary>
    private static JsonSerializerOptions create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new UtcDateTimeConverter());
        options.Converters.Add(new NullableUtcDateTimeConverter());
        // Statuses, types and enums of the search travel as names, as they do over HTTP
        options.Converters.Add(new JsonStringEnumConverter());
        // Freezing needs a resolver: the reflection one is what the tools are marshalled with
        options.MakeReadOnly(populateMissingResolver: true);

        return options;
    }
}
