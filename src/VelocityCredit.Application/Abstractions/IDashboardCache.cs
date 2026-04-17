namespace VelocityCredit.Application.Abstractions;

/// <summary>
/// Lightweight in-memory cache abstraction used by admin dashboard handlers.
/// Keeps the Application layer free of a direct dependency on
/// <c>Microsoft.Extensions.Caching.Memory</c>.
/// </summary>
public interface IDashboardCache
{
    /// <summary>Attempts to retrieve a cached value.</summary>
    bool TryGet<T>(string key, out T? value) where T : class;

    /// <summary>Stores <paramref name="value"/> under <paramref name="key"/> for <paramref name="ttl"/>.</summary>
    void Set<T>(string key, T value, TimeSpan ttl) where T : class;

    /// <summary>Removes the entry for <paramref name="key"/>.</summary>
    void Remove(string key);
}
