namespace Simple.Finance.WebApi.Mcp;

/// <summary>
/// Serializes the writes of one account against each other.
/// The Manager is synchronous and not thread-safe, and an agent fires tool calls in parallel over
/// a single account, so the writes of that account are taken one at a time. Reads are not gated,
/// and neither are the REST controllers: this covers the caller that actually parallelizes
/// </summary>
public sealed class AccountWriteLock
{
    /// <summary>
    /// One gate per account, created on first write and kept: an account is a database file,
    /// and there are few of them
    /// </summary>
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> gates = new();

    /// <summary>
    /// Takes the write gate of an account, released by disposing the returned token
    /// </summary>
    public IDisposable Enter(Guid accountKey)
    {
        var gate = gates.GetOrAdd(accountKey, _ => new SemaphoreSlim(1, 1));
        gate.Wait();

        return new Token(gate);
    }

    /// <summary>
    /// The hold on a gate, released when it is disposed
    /// </summary>
    private sealed class Token(SemaphoreSlim gate) : IDisposable
    {
        private SemaphoreSlim? gate = gate;

        public void Dispose()
        {
            // Disposing twice must not release a gate someone else is holding
            Interlocked.Exchange(ref gate, null)?.Release();
        }
    }
}
