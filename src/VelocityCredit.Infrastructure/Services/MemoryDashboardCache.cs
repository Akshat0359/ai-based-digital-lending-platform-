using Microsoft.Extensions.Caching.Memory;
using VelocityCredit.Application.Abstractions;

namespace VelocityCredit.Infrastructure.Services;

/// <summary>
/// <see cref="IDashboardCache"/> implementation backed by
/// <see cref="IMemoryCache"/> for in-process cache storage.
/// </summary>
public sealed class MemoryDashboardCache : IDashboardCache
{
    private readonly IMemoryCache _cache;

    public MemoryDashboardCache(IMemoryCache cache)
    {
        _cache = cache;
    }

    public bool TryGet<T>(string key, out T? value) where T : class
    {
        if (_cache.TryGetValue<T>(key, out var cached) && cached is not null)
        {
            value = cached;
            return true;
        }

        value = null;
        return false;
    }

    public void Set<T>(string key, T value, TimeSpan ttl) where T : class
    {
        _cache.Set(key, value, ttl);
    }

    public void Remove(string key)
    {
        _cache.Remove(key);
    }
}
