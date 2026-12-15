namespace Simple.Finance.WebApi;

/// <summary>
/// Identity of this service, reported by the OpenAPI document and by /api/hello
/// </summary>
internal static class ApiInfo
{
    /// <summary>
    /// Display name of this service, used as the OpenAPI document title and as the MCP server name
    /// </summary>
    public const string Title = "Simple.Finance API";

    /// <summary>
    /// Assembly version of this service
    /// </summary>
    public static string Version { get; } = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
}
