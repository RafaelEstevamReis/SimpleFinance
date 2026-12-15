namespace Simple.Finance.WebApi.Importing;

/// <summary>
/// What every statement import needs before it parses anything, shared by the HTTP controller
/// and the MCP tool. The rules live here once: the importer picks the category by the sign the
/// bank gave the row, so a category on the wrong side would land on exactly the rows whose sign
/// the Manager then flips, and neither caller reaches the Manager to find that out
/// </summary>
internal static class StatementImport
{
    /// <summary>
    /// Largest statement accepted. Statements are text and small; this only stops abuse
    /// </summary>
    public const long MaxFileSize = 512 * 1024;

    /// <summary>
    /// What makes the import unanswerable, null when nothing does
    /// </summary>
    public static string? Validate(Manager manager, long walletId, long defaultIncomeCategoryId, long defaultExpenseCategoryId)
    {
        if (manager.GetWallets().All(o => o.Id != walletId)) return $"Invalid Wallet Id: {walletId}";

        var categories = manager.GetCategories().ToDictionary(o => o.Id);

        return checkCategory(categories, defaultExpenseCategoryId, "DefaultExpenseCategoryId", isExpense: true)
            ?? checkCategory(categories, defaultIncomeCategoryId, "DefaultIncomeCategoryId", isExpense: false);
    }

    /// <summary>
    /// Reads a statement as text. Bank files are commonly Windows-1252, so bytes that are
    /// not valid UTF-8 are decoded as Latin1 instead of becoming replacement characters
    /// </summary>
    public static string ReadText(byte[] bytes)
    {
        string text;
        try
        {
            text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (ArgumentException) // DecoderFallbackException: not UTF-8
        {
            text = Encoding.Latin1.GetString(bytes);
        }

        // A BOM survives GetString and would corrupt the first tag or field
        return text.Length > 0 && text[0] == '\uFEFF' ? text.Substring(1) : text;
    }

    /// <summary>
    /// Statement text split into the lines a line-oriented parser expects
    /// </summary>
    public static string[] ReadLines(byte[] bytes)
        => ReadText(bytes).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// Why a default category is unusable, null when it is fine. '0' means none, an unknown id
    /// is refused, and each category must sit on the side of the rows it will receive
    /// </summary>
    private static string? checkCategory(Dictionary<long, Tables.Category> categories, long categoryId, string field, bool isExpense)
    {
        if (categoryId == 0) return null;
        if (!categories.TryGetValue(categoryId, out var category)) return $"Invalid Category Id: {categoryId}";

        return category.IsExpense != isExpense
            ? $"'{field}' must {(isExpense ? "" : "not ")}be 'IsExpense'"
            : null;
    }
}
