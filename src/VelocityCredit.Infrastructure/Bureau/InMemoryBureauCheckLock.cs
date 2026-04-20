using System.Collections.Concurrent;
using VelocityCredit.Application.Abstractions;

namespace VelocityCredit.Infrastructure.Bureau;

/// <summary>
/// Process-local <see cref="IBureauCheckLock"/> backed by one
/// <see cref="SemaphoreSlim"/> per borrower id. Registered as a singleton
/// so every request-scoped handler sees the same gate dictionary.
/// </summary>
/// <remarks>
/// <para>
/// Entries are kept around after release. For a lending workload this is
/// bounded by the active-borrower set and the per-entry cost (a 24-byte
/// <see cref="SemaphoreSlim"/> plus its <see cref="System.Threading.Tasks"/>
/// overhead) is negligible, so eviction is deliberately omitted to avoid a
/// race between "last releaser" and "next acquirer" for the same borrower.
/// </para>
/// <para>
/// This implementation only serialises callers inside the current process.
/// A multi-instance deployment should swap this for a distributed lock
/// (Redis, SQL advisory lock, etc.) and rely on the same
/// <see cref="IBureauCheckLock"/> abstraction.
/// </para>
/// </remarks>
internal sealed class InMemoryBureauCheckLock : IBureauCheckLock
{
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _gates = new();

    public async Task<IAsyncDisposable> AcquireAsync(
        Guid borrowerId, CancellationToken cancellationToken = default)
    {
        var gate = _gates.GetOrAdd(borrowerId, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new Releaser(gate);
    }

    private sealed class Releaser : IAsyncDisposable
    {
        private readonly SemaphoreSlim _gate;
        private int _disposed;

        public Releaser(SemaphoreSlim gate) => _gate = gate;

        public ValueTask DisposeAsync()
        {
            // Ensure double-dispose is safe — the releaser is handed out
            // across awaits, so defence in depth matters.
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
                _gate.Release();
            return ValueTask.CompletedTask;
        }
    }
}
