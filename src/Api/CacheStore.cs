using Microsoft.EntityFrameworkCore;

namespace Api;

/// <summary>Airline responses saved in the database with the time they were fetched. If the server doesn't answer, the last saved copy is used.</summary>
public sealed class CacheStore(Db db, TimeProvider clock)
{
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

    public async Task<Hit?> Peek(string key, TimeSpan ttl)
    {
        var entry = await db.Cache.AsNoTracking().FirstOrDefaultAsync(c => c.Key == key);
        return entry is not null && clock.GetUtcNow().UtcDateTime - entry.FetchedAtUtc < ttl
            ? new Hit(entry.Body, false, entry.FetchedAtUtc) : null;
    }
}
