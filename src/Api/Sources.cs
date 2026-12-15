using System.Collections.Concurrent;
using System.Globalization;
using System.Threading.Channels;
using Domain;
using Microsoft.EntityFrameworkCore;

namespace Api;

/// <summary>Uwagi dla użytkownika z jednego wyszukiwania („Wizz Air nie odpowiada – pokazuję zapisane ceny”).</summary>
public sealed class Notes
{
    readonly List<string> items = [];
    public void Add(string note) { lock (items) if (!items.Contains(note)) items.Add(note); }
    public IReadOnlyList<string> All { get { lock (items) return items.ToList(); } }
}

public sealed class Rates(CacheStore cache, IWeb web, Notes notes)
{
    IReadOnlyDictionary<string, decimal>? loaded;

    public async Task<IReadOnlyDictionary<string, decimal>> Get()
    {
        if (loaded is not null) return loaded;
        try
        {
            var hit = await cache.GetOrLoad("nbp:A", TimeSpan.FromHours(12), () => web.Get("https://api.nbp.pl/api/exchangerates/tables/A?format=json"));
            return loaded = Nbp.Rates(hit.Body);
        }
        catch (Exception)
        {
            notes.Add("Brak kursów NBP – ceny w obcej walucie bez przeliczenia na złote.");
            return loaded = new Dictionary<string, decimal>();
        }
    }
}

/// <summary>Historia cen: każda świeżo pobrana cena trafia do bazy (w zł) i służy do oceny „dobra cena / drogo”.</summary>
public sealed class PriceLog(Db db, Rates rates)
{
    public async Task Save(IEnumerable<Fare> fares, DateTime observedUtc)
    {
        var r = await rates.Get();
        foreach (var f in fares)
            if (Money.Pln(f.Price, f.Currency, r) is { } pln)
                db.Prices.Add(new PriceRow
                {
                    Airline = f.Airline, FromKey = Metro.Key(f.From), ToKey = Metro.Key(f.To), Day = f.Day, Pln = pln, ObservedAtUtc = observedUtc,
                });
        await db.SaveChangesAsync();
    }

    /// <summary>Ceny z miasta startu w dniach wokół daty (okno porównania ±30 dni).</summary>
    public async Task<List<PriceSample>> From(IEnumerable<string> fromKeys, DateOnly first, DateOnly last)
    {
        var keys = fromKeys.Distinct().ToList();
        var lo = first.AddDays(-Prices.WindowDays);
        var hi = last.AddDays(Prices.WindowDays);
        return (await db.Prices.AsNoTracking().Where(p => keys.Contains(p.FromKey) && p.Day >= lo && p.Day <= hi).ToListAsync())
            .Select(p => new PriceSample(p.Airline, p.FromKey, p.ToKey, p.Day, p.Pln, new DateTimeOffset(p.ObservedAtUtc, TimeSpan.Zero)))
            .ToList();
    }
}

public sealed class Ryanair(CacheStore cache, IWeb web, PriceLog log, Notes notes)
{
    const string Farfnd = "https://services-api.ryanair.com/farfnd/v4";
    static string D(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public async Task<List<RouteLink>> Routes(string airport)
    {
        var body = await Load($"fr:routes:{airport}", TimeSpan.FromHours(24),
            $"https://www.ryanair.com/api/views/locate/searchWidget/routes/pl/airport/{airport}", quietWhenMissing: true);
        return body is null ? [] : RyanairJson.Routes(body.Body, airport);
    }

    /// <summary>Najtańszy lot do każdego kierunku z lotniska w danym dniu.</summary>
    public async Task<List<Fare>> Day(string airport, DateOnly day)
    {
        var hit = await Load($"fr:day:{airport}:{D(day)}", TimeSpan.FromHours(3),
            $"{Farfnd}/oneWayFares?departureAirportIataCode={airport}&outboundDepartureDateFrom={D(day)}&outboundDepartureDateTo={D(day)}&currency=PLN&market=pl-pl");
        return await Fares(hit, h => RyanairJson.OneWay(h.Body, At(h)));
    }

    /// <summary>Cena na każdy dzień miesiąca na trasie.</summary>
    public async Task<List<Fare>> Month(string from, string to, DateOnly month)
    {
        var first = new DateOnly(month.Year, month.Month, 1);
        var hit = await Load($"fr:month:{from}:{to}:{first:yyyy-MM}", TimeSpan.FromHours(6),
            $"{Farfnd}/oneWayFares/{from}/{to}/cheapestPerDay?outboundMonthOfDate={D(first)}&currency=PLN");
        return await Fares(hit, h => RyanairJson.PerDay(h.Body, from, to, At(h)));
    }

    /// <summary>Najtańsze pary tam (pt–sob) i z powrotem (nd–pon) do każdego kierunku.</summary>
    public async Task<List<(Fare Out, Fare Back)>> Weekend(string airport, WeekendWindow w)
    {
        var hit = await Load($"fr:weekend:{airport}:{D(w.Friday)}", TimeSpan.FromHours(3),
            $"{Farfnd}/roundTripFares?departureAirportIataCode={airport}&outboundDepartureDateFrom={D(w.Friday)}&outboundDepartureDateTo={D(w.Saturday)}" +
            $"&inboundDepartureDateFrom={D(w.Sunday)}&inboundDepartureDateTo={D(w.Monday)}&currency=PLN&market=pl-pl");
        if (hit is null) return [];
        var pairs = RyanairJson.RoundTrips(hit.Body, At(hit));
        if (hit.Fresh) await log.Save(pairs.SelectMany(p => new[] { p.Out, p.Back }), hit.FetchedAtUtc);
        return pairs;
    }

    static DateTimeOffset At(CacheStore.Hit h) => new(h.FetchedAtUtc, TimeSpan.Zero);

    async Task<List<Fare>> Fares(CacheStore.Hit? hit, Func<CacheStore.Hit, List<Fare>> parse)
    {
        if (hit is null) return [];
        var fares = parse(hit);
        if (hit.Fresh) await log.Save(fares, hit.FetchedAtUtc);
        return fares;
    }

    async Task<CacheStore.Hit?> Load(string key, TimeSpan ttl, string url, bool quietWhenMissing = false)
    {
        try { return await cache.GetOrLoad(key, ttl, () => web.Get(url)); }
        catch (WebFailure e) when (quietWhenMissing && e.Status is 400 or 404) { return null; }
        catch (Exception) { notes.Add("Ryanair nie odpowiada – część wyników może brakować."); return null; }
    }
}

public sealed class Wizz(CacheStore cache, IWeb web, PriceLog log, Notes notes, TimeProvider clock)
{
    public static readonly TimeSpan MonthTtl = TimeSpan.FromHours(6);

    public static string MonthKey(string from, string to, DateOnly month) => $"w6:tt:{from}:{to}:{month:yyyy-MM}";

    async Task<string> Version(bool refresh = false)
    {
        var ttl = refresh ? TimeSpan.Zero : TimeSpan.FromHours(12);
        var hit = await cache.GetOrLoad("w6:version", ttl, async () =>
            WizzJson.ApiVersion(await web.Get("https://www.wizzair.com/pl-pl")) ?? throw new WebFailure("www.wizzair.com", 0));
        return hit.Body;
    }

    public async Task<List<RouteLink>> Routes()
    {
        try
        {
            var hit = await cache.GetOrLoad("w6:map", TimeSpan.FromHours(24), async () =>
                await web.Get($"https://be.wizzair.com/{await Version()}/Api/asset/map?languageCode=pl-pl"));
            return WizzJson.Routes(hit.Body);
        }
        catch (Exception)
        {
            notes.Add("Wizz Air nie odpowiada – bez tras i cen Wizz Air.");
            return [];
        }
    }

    /// <summary>Ceny na każdy dzień miesiąca w obie strony (jedno zapytanie, tak jak na ich stronie). Od dziś, nie z przeszłości.</summary>
    public async Task<List<Fare>> Month(string from, string to, DateOnly month)
    {
        var today = DateOnly.FromDateTime(clock.GetLocalNow().Date);
        var first = new DateOnly(month.Year, month.Month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        var start = first < today ? today : first;
        if (start > last) return [];
        var hit = await cache.GetOrLoad(MonthKey(from, to, first), MonthTtl, async () =>
        {
            try { return await Timetable(await Version(), from, to, start, last); }
            catch (WebFailure e) when (e.Status is 400 or 404) { return await Timetable(await Version(refresh: true), from, to, start, last); }
        });
        var fares = WizzJson.Timetable(hit.Body, new DateTimeOffset(hit.FetchedAtUtc, TimeSpan.Zero));
        if (hit.Fresh) await log.Save(fares, hit.FetchedAtUtc);
        return fares;
    }

    /// <summary>Miesiąc tylko z zapisanych odpowiedzi (null – trzeba dopiero pobrać).</summary>
    public async Task<List<Fare>?> Cached(string from, string to, DateOnly month)
    {
        var hit = await cache.Peek(MonthKey(from, to, new DateOnly(month.Year, month.Month, 1)), MonthTtl);
        return hit is null ? null : WizzJson.Timetable(hit.Body, new DateTimeOffset(hit.FetchedAtUtc, TimeSpan.Zero));
    }

    Task<string> Timetable(string version, string from, string to, DateOnly start, DateOnly last)
    {
        string Leg(string a, string b) =>
            $$"""{"departureStation":"{{a}}","arrivalStation":"{{b}}","from":"{{start:yyyy-MM-dd}}","to":"{{last:yyyy-MM-dd}}"}""";
        var body = $$"""{"flightList":[{{Leg(from, to)}},{{Leg(to, from)}}],"priceType":"regular","adultCount":1,"childCount":0,"infantCount":0}""";
        return web.PostJson($"https://be.wizzair.com/{version}/Api/search/timetable", body,
            new Dictionary<string, string> { ["Origin"] = "https://www.wizzair.com", ["Referer"] = "https://www.wizzair.com/" });
    }
}

/// <summary>
/// Kolejka tras Wizz Air do pobrania w tle (jedna trasa naraz, z przerwami) – wyszukiwanie od razu pokazuje Ryanaira
/// i zapisane ceny Wizz Air, reszta dochodzi, a strona dopytuje, ile jeszcze zostało.
/// </summary>
public sealed class WizzQueue
{
    readonly Channel<(string From, string To, DateOnly Month)> channel = Channel.CreateUnbounded<(string, string, DateOnly)>();
    readonly ConcurrentDictionary<string, byte> queued = new();
    readonly ConcurrentDictionary<string, DateTime> failed = new();
    public static readonly TimeSpan RetryAfter = TimeSpan.FromHours(1);

    /// <summary>Dodaje trasę do pobrania. false – trasa niedawno nie odpowiedziała, nie czekamy na nią.</summary>
    public bool Enqueue(string from, string to, DateOnly month)
    {
        var first = new DateOnly(month.Year, month.Month, 1);
        var key = Wizz.MonthKey(from, to, first);
        if (failed.TryGetValue(key, out var at) && DateTime.UtcNow - at < RetryAfter) return false;
        if (queued.TryAdd(key, 0)) channel.Writer.TryWrite((from, to, first));
        return true;
    }

    public void Failed(string from, string to, DateOnly month) => failed[Wizz.MonthKey(from, to, month)] = DateTime.UtcNow;

    public ChannelReader<(string From, string To, DateOnly Month)> Reader => channel.Reader;
    public void Done(string from, string to, DateOnly month) => queued.TryRemove(Wizz.MonthKey(from, to, month), out _);
    public int Count => queued.Count;
}

public sealed class WizzWorker(WizzQueue queue, IServiceScopeFactory scopes, ILogger<WizzWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        await foreach (var (from, to, month) in queue.Reader.ReadAllAsync(stop))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<Wizz>().Month(from, to, month);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                queue.Failed(from, to, month);
                logger.LogWarning("Wizz Air {From}-{To} {Month}: {Error}", from, to, month, e.Message);
            }
            finally { queue.Done(from, to, month); }
        }
    }
}
