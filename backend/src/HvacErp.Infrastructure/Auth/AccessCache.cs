using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace HvacErp.Infrastructure.Auth;

/// <summary>Settings of <see cref="AccessCache"/>, bound from the <c>Auth</c> section.</summary>
public sealed class AccessCacheOptions
{
    /// <summary>Configuration section.</summary>
    public const string Section = "Auth";

    /// <summary>Longest accepted <see cref="AccessCacheSeconds"/>.</summary>
    public const int MaxSeconds = 60;

    /// <summary>
    /// How long a resolved sign-in is reused for the same user, tenant and store, in seconds; 0 turns
    /// the cache off. Changes made through this API instance apply at once; another instance sees them
    /// within this many seconds.
    /// </summary>
    public int AccessCacheSeconds { get; set; } = 5;
}

/// <summary>
/// Remembers <see cref="TenantAccessResolver"/> answers for a few seconds per user and selection, so a
/// burst of requests from one screen does not repeat the membership queries. Any saved change to a
/// user, membership, store access, store or tenant clears it (<see cref="AccessChangeInterceptor"/>),
/// so revoking access is never delayed on the instance that made the change.
/// </summary>
public sealed class AccessCache(IOptions<AccessCacheOptions> options, TimeProvider time)
{
    // Past this many entries, expired ones are swept; if that is not enough, everything goes.
    internal const int MaxEntries = 10_000;

    private readonly ConcurrentDictionary<AccessKey, Entry> _entries = new();
    private readonly TimeSpan _ttl = TimeSpan.FromSeconds(Math.Clamp(options.Value.AccessCacheSeconds, 0, AccessCacheOptions.MaxSeconds));
    private long _generation;

    /// <summary>
    /// The current generation. Read it before querying the database and pass it to
    /// <see cref="Set"/>: an answer computed while access changed is then never stored.
    /// </summary>
    public long Generation => Interlocked.Read(ref _generation);

    /// <summary>Whether caching is on.</summary>
    public bool Enabled => _ttl > TimeSpan.Zero;

    /// <summary>A still-valid answer for <paramref name="key"/>, if there is one.</summary>
    public bool TryGet(AccessKey key, out ResolvedAccess access)
    {
        if (_entries.TryGetValue(key, out var entry) && entry.Generation == Generation && entry.Expires > time.GetUtcNow())
        {
            access = entry.Access;
            return true;
        }

        access = null!;
        return false;
    }

    /// <summary>Stores <paramref name="access"/> unless caching is off or access changed since <paramref name="generation"/>.</summary>
    public void Set(long generation, AccessKey key, ResolvedAccess access)
    {
        if (!Enabled || generation != Generation)
        {
            return;
        }

        var now = time.GetUtcNow();
        if (_entries.Count >= MaxEntries)
        {
            foreach (var (k, e) in _entries)
            {
                if (e.Expires <= now)
                {
                    _entries.TryRemove(k, out _);
                }
            }
            if (_entries.Count >= MaxEntries)
            {
                _entries.Clear();
            }
        }

        _entries[key] = new Entry(generation, now + _ttl, access);
    }

    /// <summary>Forgets every answer: something that decides access was changed.</summary>
    public void Invalidate()
    {
        Interlocked.Increment(ref _generation);
        _entries.Clear();
    }

    internal int Count => _entries.Count;

    private sealed record Entry(long Generation, DateTimeOffset Expires, ResolvedAccess Access);
}

/// <summary>What a sign-in answer depends on besides the database: who, and what the request selected.</summary>
/// <param name="UserId">The identity.</param>
/// <param name="TenantId">The requested tenant, if any.</param>
/// <param name="StoreId">The requested store, if any.</param>
public readonly record struct AccessKey(Guid UserId, int? TenantId, int? StoreId);
