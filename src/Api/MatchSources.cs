using System.Text.Json;
using Domain;

namespace Api;

/// <summary>Fixture lists from fixturedownload.com (free, no key), saved for 12 hours. A feed that fails is skipped with a note.</summary>
public sealed class Football(CacheStore cache, IWeb web, TeamBook teams, Notes notes, TimeProvider clock, FixtureMemory memory, ExtraList extra, ILogger<Football> logger)
{
    /// <summary>All upcoming fixtures – kept in memory for 30 minutes: reading and parsing ~20 feeds takes seconds,
    /// picking a club should not. A load with a failed feed is not kept, so the next request tries again.</summary>
    public async Task<List<Fixture>> Upcoming()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (memory.Get(now) is { } kept) return kept;
        await memory.Gate.WaitAsync();
        try
        {
            if (memory.Get(now) is { } again) return again;
            var before = notes.All.Count;
            if (await Ready() is { } ready) { memory.Set(ready, now); return ready; }
            var list = await Load();
            if (notes.All.Count == before) { memory.Set(list, now); await Keep(list); }
            return list;
        }
        finally { memory.Gate.Release(); }
    }

    // the whole list as one saved entry: a server just started reads it at once instead of some 20 lists one after another (18 s)
    const string ReadyKey = "fx:ready";
    record Saved(string C, DateTime K, bool T, string H, string A, string V, string? Hi, string? Ai);

    async Task<List<Fixture>?> Ready()
    {
        var local = clock.GetLocalNow().DateTime;
        var daily = local - ExtraFixtures.LastReady(local);   // never older than today's second list
        if (await cache.Peek(ReadyKey, daily < TimeSpan.FromHours(3) ? daily : TimeSpan.FromHours(3)) is not { } hit) return null;
        try
        {
            var today = DateOnly.FromDateTime(local);
            return JsonSerializer.Deserialize<List<Saved>>(hit.Body)?.Where(x => DateOnly.FromDateTime(x.K) >= today)
                .Select(x => new Fixture(x.C, x.K, x.T, x.H, x.A, x.V, x.Hi is null ? null : teams.Find(x.Hi), x.Ai is null ? null : teams.Find(x.Ai))).ToList() is { Count: > 0 } l ? l : null;
        }
        catch (JsonException) { return null; }
    }

    async Task Keep(List<Fixture> list)
    {
        try { await cache.GetOrLoad(ReadyKey, TimeSpan.Zero, () => Task.FromResult(JsonSerializer.Serialize(list.Select(f => new Saved(f.Competition, f.KickoffUtc, f.KickoffKnown, f.Home, f.Away, f.Venue, f.HomeTeam?.Id, f.AwayTeam?.Id))))); }
        catch (Exception e) { logger.LogWarning("The ready fixture list was not saved ({Kind})", e.GetType().Name); }
    }

    async Task<List<Fixture>> Load()
    {
        var today = DateOnly.FromDateTime(clock.GetLocalNow().Date);
        var season = Competitions.Season(today);
        var list = new List<Fixture>();
        foreach (var c in Competitions.All)
        {
            try
            {
                var hit = await cache.GetOrLoad($"fx:{c.Slug}:{season}", TimeSpan.FromHours(12), () => web.Get(Competitions.FeedUrl(c, season)));
                list.AddRange(FixtureJson.Parse(hit.Body, c, teams).Where(f => DateOnly.FromDateTime(f.KickoffUtc) >= today));
            }
            catch (WebFailure e) when (e.Status == 404) { /* no feed for this competition this season */ }
            catch (Exception e) { notes.Add(Lang.T("The fixture lists are not responding – pick the date and time yourself.", "Terminarze nie odpowiadają – wpisz datę i godzinę sam."), e); }
        }
        if (await Extra() is { Count: > 0 } more) list = ExtraFixtures.Merge(list, more.Where(m => DateOnly.FromDateTime(m.K) >= today).ToList(), teams);
        return list.OrderBy(f => f.KickoffUtc).ToList();
    }

    /// <summary>The second list, once a day after it is ready; when it does not answer, the last one saved. Nothing about where it comes from is said in the log.</summary>
    async Task<List<ExtraFixtures.Slim>> Extra()
    {
        if (extra is not { Url.Length: > 0, Key.Length: > 0 }) return [];
        try
        {
            var local = clock.GetLocalNow().DateTime;
            var hit = await cache.GetOrLoad("fx:extra", local - ExtraFixtures.LastReady(local), async () =>
                ExtraFixtures.Read(await web.Get(extra.Url, new Dictionary<string, string> { ["X-Feed-Key"] = extra.Key }), teams) is { Count: > 0 } read
                    ? JsonSerializer.Serialize(read) : throw new InvalidDataException("empty"));
            return JsonSerializer.Deserialize<List<ExtraFixtures.Slim>>(hit.Body) ?? [];
        }
        catch (Exception e) { logger.LogWarning("The second fixture list is not responding ({Kind})", e.GetType().Name); return []; }
    }

    public async Task<List<Fixture>> ForTeam(Team team) =>
        (await Upcoming()).Where(f => f.HomeTeam?.Id == team.Id || f.AwayTeam?.Id == team.Id).ToList();
}

/// <summary>Where the second fixture list is and its key – only in the settings of the server (Fixtures:ExtraUrl, Fixtures:ExtraKey); without them it is not used.</summary>
public sealed record ExtraList(string? Url, string? Key);

/// <summary>The parsed fixture lists shared by all requests (a singleton).</summary>
public sealed class FixtureMemory
{
    public static readonly TimeSpan Keep = TimeSpan.FromMinutes(30);
    public SemaphoreSlim Gate { get; } = new(1, 1);
    List<Fixture>? list;
    DateTime loadedUtc;
    public List<Fixture>? Get(DateTime nowUtc) => list is not null && nowUtc - loadedUtc < Keep && nowUtc.Date == loadedUtc.Date ? list : null;
    public void Set(List<Fixture> l, DateTime nowUtc) { list = l; loadedUtc = nowUtc; }
}

/// <summary>Loads the fixture lists right after start, so the first visitor picking a club does not wait.</summary>
public sealed class FixtureWarmup(IServiceScopeFactory scopes, ILogger<FixtureWarmup> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try
        {
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<Football>().Upcoming();
        }
        catch (Exception e) when (e is not OperationCanceledException) { logger.LogWarning("Fixture warm-up failed: {Error}", e.Message); }
    }
}

/// <summary>Public transport from the airport to the stadium (Transitous), saved for a day. Null when it finds nothing.</summary>
public sealed class TransitPlanner(CacheStore cache, IWeb web, ILogger<TransitPlanner> logger, TimeProvider clock)
{
    public async Task<(Transit? Best, bool Typical)> Plan(Airport from, double lat, double lon, DateTime arriveByUtc)
    {
        var today = DateOnly.FromDateTime(clock.GetLocalNow().Date);
        var (at, typical) = TransitJson.AskFor(arriveByUtc, today);
        var url = TransitJson.Url(from, lat, lon, at);
        try
        {
            var hit = await cache.GetOrLoad($"transit:{from.Iata}:{lat:F3}:{lon:F3}:{at:yyyyMMddHH}", TimeSpan.FromHours(24), () => web.Get(url));
            return (TransitJson.Best(hit.Body, at, Geo.Km(from.Lat, from.Lon, lat, lon)), typical);
        }
        catch (Exception e)
        {
            logger.LogWarning("Transitous: {Message}", e.Message);
            return (null, typical);
        }
    }
}
