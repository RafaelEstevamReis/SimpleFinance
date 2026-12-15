namespace Simple.Finance.WebApi.Mcp;

using ModelContextProtocol.Server;
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;

/// <summary>
/// The guide for agents running someone's finances, served as a resource.
/// It is this project's AGENTS.md, embedded so the text an agent reads is the same text the
/// repository keeps: a second, hand-written copy would drift from it on the first edit
/// </summary>
[McpServerResourceType]
public class GuideResource
{
    private static readonly Lazy<string> text = new(load);

    [McpServerResource(UriTemplate = "finance://guide", Name = "finance_guide", Title = "Running someone's finances", MimeType = "text/markdown")]
    [Description("""
        The full guide: the three dates, the three balances, how a credit card is modelled, what
        invoices do and do not do, the reporting recipes, and the traps that make an agent report
        a wrong number. Read it before planning anything non-trivial.
        """)]
    public static string Guide() => text.Value;

    private static string load()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var name = assembly.GetManifestResourceNames().First(o => o.EndsWith("AGENTS.md", StringComparison.Ordinal));

        using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }
}
