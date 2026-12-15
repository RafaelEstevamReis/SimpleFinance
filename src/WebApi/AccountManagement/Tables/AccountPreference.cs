namespace Simple.Finance.WebApi.AccountManagement.Tables;

/// <summary>
/// A single preference of an account, kept on the management database
/// so it survives independently of the finance data
/// </summary>
public record AccountPreference
{
    /// <summary>
    /// Row identity on the management database, assigned on insert; 0 means "not stored yet"
    /// </summary>
    [PrimaryKey]
    public long Id { get; set; }
    /// <summary>
    /// '{AccountKey}/{Name}', carrying the uniqueness of the pair on a single column.
    /// It is computed, never stored on the instance, so it cannot drift from the pair it describes.
    /// The '/' is a safe separator because a preference name can never contain one
    /// </summary>
    [Unique]
    public string Key
    {
        get
        {
           return KeyOf(AccountKey, Name);
        }
        set { _ = value; }
    }

    /// <summary>
    /// Account this preference belongs to, the same Key used to authenticate
    /// </summary>
    [Index("ixAccountPreference_Account")]
    public Guid AccountKey { get; set; }
    /// <summary>
    /// Name of the preference, unique inside the account and free of '/'
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// The stored text, opaque to this service: nothing here interprets it
    /// </summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// Builds the composite <see cref="Key"/> of a pair, so reads and deletes can address a
    /// preference without loading it first
    /// </summary>
    internal static string KeyOf(Guid accountKey, string name) => $"{accountKey:D}/{name}";
}
