namespace Simple.Finance.WebApi.AccountManagement;

/// <summary>
/// What a preference may be called and how big it may get, in one place: the HTTP controller and
/// the MCP tool both write to the same management database and must refuse the same things
/// </summary>
internal static class PreferenceRules
{
    /// <summary>
    /// A preference name is a setting and not a database: it stays short
    /// </summary>
    public const int MaxNameLength = 50;
    /// <summary>
    /// A preference value that grows with the data would start being refused one day
    /// </summary>
    public const int MaxValueLength = 512;

    /// <summary>
    /// What a rejected name is told, spelling out the whole rule rather than just failing
    /// </summary>
    public static readonly string InvalidNameMessage =
        $"Preference name must be at most {MaxNameLength} characters of 'a'-'z', '0'-'9' and '-'";

    /// <summary>
    /// What a rejected value is told
    /// </summary>
    public static readonly string InvalidValueMessage =
        $"Preference value must be at most {MaxValueLength} characters";

    /// <summary>
    /// Keeps the keys boring: lowercase, digits and hyphens, nothing else.
    /// '/' is deliberately out — it would need a catch-all route, it is mangled differently by
    /// proxies when encoded, and <see cref="ManagementDb"/> reserves it as the separator of the
    /// stored unique key. Do not add it back
    /// </summary>
    public static bool IsValidName(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        if (name.Length > MaxNameLength) return false;

        foreach (var c in name)
        {
            var allowed = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-';
            if (!allowed) return false;
        }
        return true;
    }

    /// <summary>
    /// What makes a write unanswerable, null when nothing does
    /// </summary>
    public static string? Rejection(string name, string value)
        => !IsValidName(name) ? InvalidNameMessage
         : value.Length > MaxValueLength ? InvalidValueMessage
         : null;
}
