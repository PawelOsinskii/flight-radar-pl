using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Api;

/// <summary>Airline responses saved in the database with the time they were fetched. If the server doesn't answer, the last saved copy is used.</summary>
public sealed class CacheStore(Db db, TimeProvider clock, FetchQueue queue, Recent recent)
{
    /// <summary>How old a saved answer may be to be shown while a newer one is being fetched.</summary>
    public static readonly TimeSpan OldPrices = TimeSpan.FromHours(24), OldRoutes = TimeSpan.FromDays(7);

    public record Hit(string Body, bool Fresh, DateTime FetchedAtUtc);

    public async Task<Hit> GetOrLoad(string key, TimeSpan ttl, Func<Task<string>> load)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var entry = await db.Cache.FindAsync(key);
        if (entry is not null && now - entry.FetchedAtUtc < ttl) return new Hit(entry.Body, false, entry.FetchedAtUtc);
        try
        {
            var body = await load();
            var added = entry is null;
            if (added) db.Cache.Add(entry = new CacheEntry { Key = key });
            entry!.Body = body;
            entry.FetchedAtUtc = now;
            recent.Keep(key, body, now);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException) when (added)
            {
                // the background worker saved the same answer a moment earlier – keep its copy, and don't leave
                // the failed insert tracked, or every later save of this request would fail too
                db.Entry(entry).State = EntityState.Detached;
            }
            return new Hit(body, true, now);
        }
        catch when (entry is not null)
        {
            return new Hit(entry.Body, false, entry.FetchedAtUtc);
        }
    }

    /// <summary>
    /// The saved answer, fresh or up to `old`, and whether a newer one is due. A search asks for a hundred of them every 2.5 s, so what was read
    /// lately comes from memory, and what is still being fetched is not looked up in the database again.
    /// </summary>
    public async Task<(Hit? Hit, bool Due)> Saved(string key, TimeSpan ttl, TimeSpan old)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var known = recent.Find(key);
        if ((known is null || now - known.FetchedAtUtc >= ttl) && !(queue.Has(key) && recent.Asked(key)))
        {
            var entry = await db.Cache.AsNoTracking().FirstOrDefaultAsync(c => c.Key == key);
            recent.Looked(key);
            if (entry is not null) { recent.Keep(key, entry.Body, entry.FetchedAtUtc); known = new Hit(entry.Body, false, entry.FetchedAtUtc); }
        }
        if (known is null || now - known.FetchedAtUtc >= old) return (null, true);
        return (known, now - known.FetchedAtUtc >= ttl);
    }

    /// <summary>Several saved answers at once, each not older than ttl.</summary>
    public async Task<Dictionary<string, Hit>> PeekMany(IReadOnlyCollection<string> keys, TimeSpan ttl)
    {
        var since = clock.GetUtcNow().UtcDateTime - ttl;
        return (await db.Cache.AsNoTracking().Where(c => keys.Contains(c.Key) && c.FetchedAtUtc > since).ToListAsync())
            .ToDictionary(c => c.Key, c => new Hit(c.Body, false, c.FetchedAtUtc));
    }

    public async Task<Hit?> Peek(string key, TimeSpan ttl)
    {
        var entry = await db.Cache.AsNoTracking().FirstOrDefaultAsync(c => c.Key == key);
        return entry is not null && clock.GetUtcNow().UtcDateTime - entry.FetchedAtUtc < ttl
            ? new Hit(entry.Body, false, entry.FetchedAtUtc) : null;
    }
}

/// <summary>The saved answers read or fetched in the last minutes, in this process's memory (at most about 40 MB).</summary>
public sealed class Recent : IDisposable
{
    readonly MemoryCache answers = new(new MemoryCacheOptions { SizeLimit = 20_000_000 });   // characters, two bytes each
    readonly MemoryCache looked = new(new MemoryCacheOptions());

    public CacheStore.Hit? Find(string key) => answers.Get<CacheStore.Hit>(key);
    public void Keep(string key, string body, DateTime at) =>
        answers.Set(key, new CacheStore.Hit(body, false, at), new MemoryCacheEntryOptions { Size = body.Length + 200, SlidingExpiration = TimeSpan.FromMinutes(10) });
    /// <summary>Whether the database has been asked about it in the last minute.</summary>
    public bool Asked(string key) => looked.TryGetValue(key, out _);
    public void Looked(string key) => looked.Set(key, true, TimeSpan.FromMinutes(1));
    public void Dispose() { answers.Dispose(); looked.Dispose(); }
}
