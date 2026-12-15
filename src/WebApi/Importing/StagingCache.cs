namespace Simple.Finance.WebApi.Importing;

/// <summary>
/// Short-lived server-side memory for work in progress — today, a statement read and scanned while
/// the caller decides what to keep. Two reasons it is not the finance database: writing drafts and
/// undoing them would pollute the change log with the import process itself, and a statement that
/// travels out to the caller and back in again is the most expensive thing an agent can do here.
/// Entries are per account, expire on their own and are dropped as soon as they are used
/// </summary>
public class StagingCache(IMemoryCache cache)
{
    /// <summary>
    /// How long a staged batch waits for its commit. Long enough for a person to be asked, short
    /// enough that nothing stale is ever written
    /// </summary>
    public static readonly TimeSpan Expiration = TimeSpan.FromMinutes(20);

    /// <summary>
    /// Keeps a batch and answers the handle that commits it
    /// </summary>
    internal string Put(Guid accountKey, StagedImport staged)
    {
        var id = Guid.NewGuid().ToString("N").Substring(0, 12);
        cache.Set(keyOf(accountKey, id), staged, new MemoryCacheEntryOptions { SlidingExpiration = Expiration });

        return id;
    }

    /// <summary>
    /// Takes a batch out of the cache, so a handle commits once and only once. Refuses a handle of
    /// another account the same way it refuses an unknown one: the id alone proves nothing
    /// </summary>
    internal StagedImport Take(Guid accountKey, string id)
    {
        var key = keyOf(accountKey, id);
        if (!cache.TryGetValue<StagedImport>(key, out var staged) || staged is null)
        {
            throw new InvalidOperationException($"Nothing staged under '{id}'. It expired, it was already committed, or it belongs to another account — read the statement again");
        }

        cache.Remove(key);

        return staged;
    }

    private static string keyOf(Guid accountKey, string id) => $"staging:{accountKey:D}:{id}";
}
