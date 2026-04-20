namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Serialises concurrent bureau-check requests for the same borrower.
/// <para>
/// A bureau call is non-idempotent: each hit burns a paid inquiry quota
/// and, for real bureaus, is reported as a credit enquiry on the
/// consumer's file. Two near-simultaneous requests for the same borrower
/// must therefore not both round-trip the provider — the first one wins
/// and the second one short-circuits on the just-written cached score.
/// </para>
/// <para>
/// The contract is intentionally scoped to "within the current process".
/// The default <see cref="IBureauCheckLock"/> implementation uses in-memory
/// per-borrower semaphores, which covers single-instance deployments and
/// the integration test harness. Multi-instance deployments should replace
/// it with a distributed lock (Redis, SQL advisory lock, etc.).
/// </para>
/// </summary>
public interface IBureauCheckLock
{
    /// <summary>
    /// Acquires an exclusive lease for <paramref name="borrowerId"/>.
    /// Callers must dispose the returned handle (preferably via
    /// <c>await using</c>) to release the lease.
    /// </summary>
    /// <param name="borrowerId">Borrower whose bureau-check flow to serialise.</param>
    /// <param name="cancellationToken">Cancels the acquisition wait.</param>
    Task<IAsyncDisposable> AcquireAsync(
        Guid borrowerId, CancellationToken cancellationToken = default);
}
