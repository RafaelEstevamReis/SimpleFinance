namespace Simple.Finance.WebApi.Mcp;

/// <summary>
/// A series identifies itself in the description — '(3/12)' on an installment, '(Mar/2026)' on a
/// standing monthly bill — so the label travels into every view with no extra column. The suffix
/// that makes a row readable on its own is the suffix that must be ignored when grouping rows
/// together: 'Rent (3/12)' and 'Rent (Mar/2026)' are the same bill wearing a counter
/// </summary>
internal static class SeriesLabel
{
    /// <summary>
    /// The description without its trailing series label, trimmed. A parenthesised suffix only
    /// counts as a label when it carries a '/', which is what both forms have and an ordinary
    /// parenthetical remark does not
    /// </summary>
    public static string Strip(string? description)
    {
        var text = (description ?? string.Empty).TrimEnd();
        if (text.Length == 0 || text[^1] != ')') return text;

        var open = text.LastIndexOf('(');
        if (open < 0) return text;

        var inside = text.Substring(open + 1, text.Length - open - 2);
        if (!inside.Contains('/')) return text;

        return text[..open].TrimEnd();
    }

    /// <summary>
    /// Whether two descriptions name the same thing once their series labels are gone
    /// </summary>
    public static bool SameSeries(string? left, string? right)
        => string.Equals(Strip(left), Strip(right), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The description a row of the series carries. The label is what makes the row readable on its
    /// own in every view, and the form follows the intent: a position when the series ends, a period
    /// when it just repeats. Shared by both series tools, so an installment and a monthly transfer
    /// name themselves the same way and <see cref="SameSeries"/> keeps matching them
    /// </summary>
    public static string Render(string description, InstallmentLabel label, int index, int count, DateTime due, CultureInfo culture)
        => label switch
        {
            InstallmentLabel.Numbered => $"{description} ({index + 1}/{count})",
            // Some cultures abbreviate with a dot ('fev./2026'); the label reads better without it
            InstallmentLabel.Periodic => $"{description} ({culture.TextInfo.ToTitleCase(due.ToString("MMM/yyyy", culture)).Replace(".", string.Empty)})",
            InstallmentLabel.None => description,
            _ => throw new InvalidOperationException($"Unknown label '{label}'"),
        };

    /// <summary>
    /// The culture a periodic label is rendered in. A person may keep a national and a foreign
    /// account, so this is per call and never a server-wide setting
    /// </summary>
    public static CultureInfo CultureOf(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return CultureInfo.InvariantCulture;

        try
        {
            return CultureInfo.GetCultureInfo(name);
        }
        catch (CultureNotFoundException)
        {
            throw new ArgumentException($"'{name}' is not a known culture");
        }
    }
}
