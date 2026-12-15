namespace Simple.Finance.WebApi.Mcp;

using System;
using System.Collections.Concurrent;
using System.Threading;

/// <summary>
/// Serializes the writes of one account against each other.
/// The Manager is synchronous and not thread-safe, and an agent fires tool calls in parallel over
/// a single account, so the writes of that account are taken one at a time. Reads are not gated,
/// and neither are the REST controllers: this covers the caller that actually parallelizes
/// </summary>
public sealed class AccountWriteLock
{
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
