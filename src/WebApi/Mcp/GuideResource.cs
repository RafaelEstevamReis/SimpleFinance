namespace Simple.Finance.WebApi.Mcp;

/// <summary>
/// The guide for agents running someone's finances, served section by section. It is this project's
/// AGENTS.md, embedded, so the text an agent reads is the text the repository keeps — a second,
/// hand-written copy would drift on the first edit.
/// It is split because the whole document is a large read: an agent pays for every character it
/// pulls into its context, so the index is cheap and each section is taken only when it is needed
/// </summary>
[McpServerResourceType]
public class GuideResource
{
    private static readonly Lazy<Dictionary<string, string>> sections = new(load);
    private static readonly Lazy<string> index = new(buildIndex);

    [McpServerResource(UriTemplate = "finance://guide", Name = "finance_guide", Title = "Running someone's finances", MimeType = "text/markdown")]
    [Description("""
        Index of the guide: what this service is, plus every section that can be read on its own at
        'finance://guide/{section}'. Read the section that covers what you are about to do — the
        credit card one before touching a card, the invoices one before registering a document, the
        traps one before reporting a number.
        """)]
    public static string Guide() => index.Value;

    [McpServerResource(UriTemplate = "finance://guide/{section}", Name = "finance_guide_section", Title = "One section of the guide", MimeType = "text/markdown")]
    [Description("One section of the guide, named by a slug listed in 'finance://guide'.")]
    public static string Section(string section)
        => sections.Value.TryGetValue(section ?? string.Empty, out var text)
            ? text
            : throw new InvalidOperationException($"Unknown guide section '{section}'. Read 'finance://guide' for the list");

    /// <summary>
    /// The document's own intro — everything before the first section — followed by where each
    /// section lives. A heading becomes a slug by dropping whatever follows its first ':', '—' or
    /// ',' and joining the remaining words with hyphens
    /// </summary>
    private static string buildIndex()
    {
        var text = document();
        var firstSection = text.IndexOf("\n## ", StringComparison.Ordinal);
        var intro = firstSection < 0 ? text : text.Substring(0, firstSection).TrimEnd();

        var lines = sections.Value.Keys.Select(slug => $"- `finance://guide/{slug}`");

        return $"{intro}\n\n## Sections\n\nEach one is read on its own:\n\n{string.Join("\n", lines)}\n";
    }

    /// <summary>
    /// Every '##' section of the document, keyed by its slug and carrying its own heading
    /// </summary>
    private static Dictionary<string, string> load()
    {
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var current = (slug: string.Empty, body: new StringBuilder());

        foreach (var line in document().Split('\n'))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                if (current.slug.Length > 0) found[current.slug] = current.body.ToString().TrimEnd();
                current = (slugOf(line.Substring(3)), new StringBuilder());
            }
            if (current.slug.Length > 0) current.body.Append(line).Append('\n');
        }
        if (current.slug.Length > 0) found[current.slug] = current.body.ToString().TrimEnd();

        return found;
    }

    private static string slugOf(string heading)
    {
        var cut = heading.Split(':', '—', ',')[0].Trim();
        var slug = new StringBuilder(cut.Length);

        foreach (var c in cut.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c)) slug.Append(c);
            else if (slug.Length > 0 && slug[slug.Length - 1] != '-') slug.Append('-');
        }

        return slug.ToString().Trim('-');
    }

    /// <summary>
    /// This project's AGENTS.md, embedded at build time
    /// </summary>
    private static string document()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var name = assembly.GetManifestResourceNames().First(o => o.EndsWith("AGENTS.md", StringComparison.Ordinal));

        using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd().Replace("\r\n", "\n");
    }
}
