namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// State of the finance database of an account
/// </summary>
public record AccountDatabaseResponse
{
    /// <summary>
    /// File name inside data/users, never the full path
    /// </summary>
    public string FileName { get; set; } = string.Empty;
    /// <summary>
    /// Size of the SQLite file on disk, in bytes
    /// </summary>
    public long SizeBytes { get; set; }
    /// <summary>
    /// Wallets already registered, proves the schema is ready
    /// </summary>
    public int WalletCount { get; set; }
    /// <summary>
    /// Newest backup file in data/users/bkp, null when none was taken yet
    /// </summary>
    public string? LastBackup { get; set; }
    /// <summary>
    /// Timestamp of that newest backup, UTC, null when none was taken yet
    /// </summary>
    public DateTime? LastBackupUtc { get; set; }
}
