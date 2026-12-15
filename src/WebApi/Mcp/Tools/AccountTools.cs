namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// The account behind the Key and the settings kept beside it.
/// Creating an account is deliberately absent: a Key is born outside the channel that uses it
/// </summary>
[McpServerToolType]
public class AccountTools(ManagementDb management, ManagerCache managers, AccountWriteLock locks)
    : AccountToolsBase(managers, locks)
{
    [McpServerTool(Name = "get_account", Title = "Whose finances these are", ReadOnly = true, OpenWorld = false)]
    [Description("""
        The account this Key belongs to and the state of its database: file, size, how many wallets
        it holds and when it was last backed up. One account is one isolated database and no other
        account can see it. Calling this is what creates and initializes the database when the
        account has never been touched, so it doubles as the "am I set up?" check — a brand new
        account answers zero wallets, which means the person still has to be asked what they have.
        """)]
    public AccountInfoResult GetAccount(ClaimsPrincipal? user)
    {
        var accountKey = KeyOf(user);
        var account = management.GetAccount(accountKey)
            ?? throw new InvalidOperationException("Unknown Key");

        // Reading the wallets is what forces the Manager to exist and the schema to be ready
        var walletCount = Read(user).GetWallets().Count();

        var file = new FileInfo(AppPaths.UserDbFile(accountKey));
        var backups = new DirectoryInfo(AppPaths.UserBackupFolder(accountKey));
        var lastBackup = backups.Exists
            ? backups.GetFiles("*.gz").OrderByDescending(o => o.LastWriteTimeUtc).FirstOrDefault()
            : null;

        return new AccountInfoResult
        {
            Account = new AccountResponse
            {
                Key = account.Key,
                Name = account.Name,
                Created = account.Created,
                LastAccess = account.LastAccess,
            },
            Database = new AccountDatabaseResponse
            {
                FileName = file.Name,
                SizeBytes = file.Exists ? file.Length : 0,
                WalletCount = walletCount,
                LastBackup = lastBackup?.Name,
                LastBackupUtc = lastBackup?.LastWriteTimeUtc,
            },
        };
    }

    [McpServerTool(Name = "get_preferences", Title = "Settings kept for this account", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Every preference of the account: free name/value pairs stored beside the account and never
        inside the finance data. They are how a client — or you, between sessions, since this server
        keeps nothing — remembers a choice the person already made: which wallets to show, which
        window a report last used, how a category pair is named.
        """)]
    public PreferenceResponse[] GetPreferences(ClaimsPrincipal? user)
        => [.. management.GetPreferences(KeyOf(user)).Select(PreferenceResponse.From)];

    [McpServerTool(Name = "save_preference", Title = "Remember one setting", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("""
        Creates or replaces one preference. The name is one word of up to 50 characters using only
        'a'-'z', '0'-'9' and '-' ('ui-theme', 'report-lastrange'); the value is free text up to 512.
        Keep ONE setting per name: a write replaces the whole value, so packing a JSON object into a
        single name turns every change into read-edit-write and two unrelated edits clobber each
        other. Writing the same name twice replaces it, it never duplicates.
        """)]
    public PreferenceResponse SavePreference(ClaimsPrincipal? user,
        [Description("Lowercase letters, digits and '-', up to 50 characters")] string name,
        [Description("Free text up to 512 characters")] string value)
    {
        var rejection = PreferenceRules.Rejection(name, value ?? string.Empty);
        if (rejection is not null) throw new InvalidOperationException(rejection);

        management.SetPreference(KeyOf(user), name, value ?? string.Empty);

        return new PreferenceResponse { Name = name, Value = value ?? string.Empty };
    }

    [McpServerTool(Name = "delete_preference", Title = "Forget one setting", Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("""
        Removes one preference by name. It touches no finance data — a preference is a setting, not
        a record of money — and a name that is not there is refused rather than silently ignored.
        """)]
    public string DeletePreference(ClaimsPrincipal? user, string name)
    {
        if (!PreferenceRules.IsValidName(name)) throw new InvalidOperationException(PreferenceRules.InvalidNameMessage);

        return management.RemovePreference(KeyOf(user), name)
            ? $"Preference '{name}' removed"
            : throw new InvalidOperationException($"Preference '{name}' does not exist");
    }
}
