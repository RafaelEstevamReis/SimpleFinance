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
        The account behind this Key and the state of its database: file, size, wallets and last backup.
        Calling it creates the database on first use, so it doubles as the setup check — zero wallets
        means asking the person what they have.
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
        Every preference of the account: name/value pairs stored beside the account, never inside the
        finance data. This server keeps nothing between calls, so this is where a choice survives.
        """)]
    public PreferenceResponse[] GetPreferences(ClaimsPrincipal? user)
        => [.. management.GetPreferences(KeyOf(user)).Select(PreferenceResponse.From)];

    [McpServerTool(Name = "save_preference", Title = "Remember one setting", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("""
        Creates or replaces one preference. Name: 'a'-'z', '0'-'9' and '-', up to 50 characters; value
        up to 512. Keep ONE setting per name — a write replaces the whole value, so a JSON blob makes
        two unrelated edits clobber each other.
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
        Removes one preference by name. It touches no finance data, and a name that is not there is
        refused.
        """)]
    public string DeletePreference(ClaimsPrincipal? user, string name)
    {
        if (!PreferenceRules.IsValidName(name)) throw new InvalidOperationException(PreferenceRules.InvalidNameMessage);

        return management.RemovePreference(KeyOf(user), name)
            ? $"Preference '{name}' removed"
            : throw new InvalidOperationException($"Preference '{name}' does not exist");
    }
}
