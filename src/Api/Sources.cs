using System.Collections.Concurrent;
using System.Globalization;
using Domain;
using Microsoft.EntityFrameworkCore;

namespace Api;

/// <summary>Notes for the user from one search ("Wizz Air is not responding – showing saved prices").</summary>
public sealed class Notes(ILogger<Notes> logger)
{
    readonly List<string> items = [];
    public void Add(string note) { lock (items) if (!items.Contains(note)) items.Add(note); }
    /// <summary>A note for the user, and the cause in the server log.</summary>
    public void Add(string note, Exception e)
    {
        logger.LogWarning("{Note} ({Type}: {Message})", note, e.GetType().Name, e.Message);
        Add(note);
    }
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
            notes.Add(Lang.T("No NBP exchange rates – foreign-currency prices are not converted to PLN.", "Brak kursów NBP – ceny w obcych walutach nie są przeliczone na złote."));
            return loaded = new Dictionary<string, decimal>();
        }
    }
}

/// <summary>Price history: every freshly fetched price is saved (in PLN) and used for the good / expensive rating.</summary>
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

    /// <summary>Prices from the origin city on days around the date (±30-day comparison window).</summary>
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

    public static string RoutesKey(string airport) => $"fr:routes:{airport}";
    static readonly TimeSpan RoutesTtl = TimeSpan.FromHours(24);

    /// <summary>The routes when they are saved already; null – they have to be asked for (see FetchQueue).</summary>
    public async Task<List<RouteLink>?> CachedRoutes(string airport) =>
        await cache.Peek(RoutesKey(airport), RoutesTtl) is { } hit ? RyanairJson.Routes(hit.Body, airport) : null;

    /// <summary>The saved routes up to a week old, and whether they are due for a refresh.</summary>
    public async Task<(List<RouteLink>? Routes, bool Due)> SavedRoutes(string airport) =>
        await cache.Saved(RoutesKey(airport), RoutesTtl, CacheStore.OldRoutes) is var (hit, due) && hit is not null ? (RyanairJson.Routes(hit.Body, airport), due) : (null, true);

    /// <summary>Background fetch; false – Ryanair didn't answer or doesn't fly there.</summary>
    public async Task<bool> FetchRoutes(string airport)
    {
        await Routes(airport);
        return await CachedRoutes(airport) is not null;
    }

    public async Task<List<RouteLink>> Routes(string airport)
    {
        var body = await Load(RoutesKey(airport), RoutesTtl,
            $"https://www.ryanair.com/api/views/locate/searchWidget/routes/pl/airport/{airport}", quietWhenMissing: true);
        return body is null ? [] : RyanairJson.Routes(body.Body, airport);
    }

    /// <summary>The cheapest flight to every destination from the airport on the given day.</summary>
    public async Task<List<Fare>> Day(string airport, DateOnly day)
    {
        var hit = await Load($"fr:day:{airport}:{D(day)}", TimeSpan.FromHours(3),
            $"{Farfnd}/oneWayFares?departureAirportIataCode={airport}&outboundDepartureDateFrom={D(day)}&outboundDepartureDateTo={D(day)}&currency=PLN&market=pl-pl");
        return await Fares(hit, h => RyanairJson.OneWay(h.Body, At(h)));
    }

    /// <summary>The cheapest flight to every destination with a departure between the two days (one request).</summary>
    public async Task<List<Fare>> Range(string airport, DateOnly first, DateOnly last)
    {
        var hit = await Load($"fr:range:{airport}:{D(first)}:{D(last)}", TimeSpan.FromHours(6),
            $"{Farfnd}/oneWayFares?departureAirportIataCode={airport}&outboundDepartureDateFrom={D(first)}&outboundDepartureDateTo={D(last)}&currency=PLN&market=pl-pl",
            quietWhenMissing: true);
        return await Fares(hit, h => RyanairJson.OneWay(h.Body, At(h)));
    }

    public static readonly TimeSpan MonthTtl = TimeSpan.FromHours(6);
    public static string MonthKey(string from, string to, DateOnly month) => $"fr:month:{from}:{to}:{month:yyyy-MM}";

    /// <summary>Whether the route's month calendar is already saved (for price ratings).</summary>
    public async Task<bool> HasMonth(string from, string to, DateOnly month) =>
        await cache.Peek(MonthKey(from, to, new DateOnly(month.Year, month.Month, 1)), MonthTtl) is not null;

    /// <summary>The saved prices up to a day old (each says when it was checked), and whether they are due for a refresh.</summary>
    public async Task<(List<Fare>? Fares, bool Due)> SavedMonth(string from, string to, DateOnly month) =>
        await cache.Saved(MonthKey(from, to, new DateOnly(month.Year, month.Month, 1)), MonthTtl, CacheStore.OldPrices) is var (hit, due) && hit is not null
            ? (RyanairJson.PerDay(hit.Body, from, to, At(hit)), due) : (null, true);

    /// <summary>Background fetch; false – Ryanair didn't answer.</summary>
    public async Task<bool> FetchMonth(string from, string to, DateOnly month)
    {
        await Month(from, to, month);
        return await HasMonth(from, to, month);
    }

    /// <summary>A price for every day of the month on the route.</summary>
    public async Task<List<Fare>> Month(string from, string to, DateOnly month)
    {
        var first = new DateOnly(month.Year, month.Month, 1);
        var hit = await Load(MonthKey(from, to, first), MonthTtl,
            $"{Farfnd}/oneWayFares/{from}/{to}/cheapestPerDay?outboundMonthOfDate={D(first)}&currency=PLN");
        return await Fares(hit, h => RyanairJson.PerDay(h.Body, from, to, At(h)));
    }

    /// <summary>Days with a flight on the route – one request, the same list ryanair.com uses to grey out its calendar.</summary>
    public async Task<List<DateOnly>> Dates(string from, string to)
    {
        var hit = await Load($"fr:dates:{from}:{to}", TimeSpan.FromHours(24),
            $"https://www.ryanair.com/api/farfnd/v4/oneWayFares/{from}/{to}/availabilities", quietWhenMissing: true);
        return hit is null ? [] : RyanairJson.Dates(hit.Body);
    }

    /// <summary>The cheapest out-and-back pair to every destination for the trip window (one request, as ryanair.com does).</summary>
    public async Task<List<(Fare Out, Fare Back)>> Trip(string airport, TripWindow w)
    {
        var hit = await Load($"fr:trip:{airport}:{D(w.OutFrom)}:{D(w.OutTo)}:{D(w.BackFrom)}:{D(w.BackTo)}", TimeSpan.FromHours(3),
            $"{Farfnd}/roundTripFares?departureAirportIataCode={airport}&outboundDepartureDateFrom={D(w.OutFrom)}&outboundDepartureDateTo={D(w.OutTo)}" +
            $"&inboundDepartureDateFrom={D(w.BackFrom)}&inboundDepartureDateTo={D(w.BackTo)}&currency=PLN&market=pl-pl");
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
        // an airport Ryanair doesn't fly from – remembered like a normal answer so it isn't asked on every search
        catch (WebFailure e) when (quietWhenMissing && e.Status is 400 or 404) { return await cache.GetOrLoad(key, ttl, () => Task.FromResult("[]")); }
        catch (Exception e) { notes.Add(Lang.T("Ryanair is not responding – some results may be missing.", "Ryanair nie odpowiada – części wyników może brakować."), e); return null; }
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
        catch (Exception e)
        {
            notes.Add(Lang.T("Wizz Air is not responding – no Wizz Air routes or prices.", "Wizz Air nie odpowiada – brak tras i cen Wizz Air."), e);
            return [];
        }
    }

    /// <summary>Prices for every day of the month both ways (one request, as their website does). From today on, never the past.</summary>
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

    /// <summary>
    /// The first day with a flight from `after` on, up to a year ahead. Wizz Air answers at most about two months per request,
    /// so it asks window by window and stops at the first one with a flight.
    /// </summary>
    public async Task<DateOnly?> NextDate(string from, string to, DateOnly after)
    {
        try
        {
            for (var start = after; start <= after.AddDays(365); start = start.AddDays(59))
            {
                var end = start.AddDays(58);
                var url = $"https://be.wizzair.com/{await Version()}/Api/search/flightDates?departureStation={from}&arrivalStation={to}" +
                    $"&from={start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}&to={end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
                var hit = await cache.GetOrLoad($"w6:dates:{from}:{to}:{start:yyyy-MM-dd}", TimeSpan.FromHours(24),
                    () => web.Get(url, new Dictionary<string, string> { ["Origin"] = "https://www.wizzair.com", ["Referer"] = "https://www.wizzair.com/" }));
                var days = WizzJson.FlightDates(hit.Body).Where(d => d >= after).ToList();
                if (days.Count > 0) return days[0];
            }
        }
        catch (Exception e) { notes.Add(Lang.T("Wizz Air is not responding – the next Wizz Air flight date is unknown.", "Wizz Air nie odpowiada – nie wiadomo, kiedy jest najbliższy lot Wizz Air."), e); }
        return null;
    }

    /// <summary>Background fetch; false – Wizz Air didn't answer (an old saved copy does not count).</summary>
    public async Task<bool> FetchMonth(string from, string to, DateOnly month)
    {
        await Month(from, to, month);
        return await Cached(from, to, month) is not null;
    }

    /// <summary>The month from saved responses only (null – it still has to be fetched).</summary>
    public async Task<List<Fare>?> Cached(string from, string to, DateOnly month)
    {
        var hit = await cache.Peek(MonthKey(from, to, new DateOnly(month.Year, month.Month, 1)), MonthTtl);
        return hit is null ? null : WizzJson.Timetable(hit.Body, new DateTimeOffset(hit.FetchedAtUtc, TimeSpan.Zero));
    }

    /// <summary>The saved prices up to a day old (each says when it was checked), and whether they are due for a refresh.</summary>
    public async Task<(List<Fare>? Fares, bool Due)> SavedMonth(string from, string to, DateOnly month) =>
        await cache.Saved(MonthKey(from, to, new DateOnly(month.Year, month.Month, 1)), MonthTtl, CacheStore.OldPrices) is var (hit, due) && hit is not null
            ? (WizzJson.Timetable(hit.Body, new DateTimeOffset(hit.FetchedAtUtc, TimeSpan.Zero)), due) : (null, true);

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
/// Queue of month calendars fetched in the background: Wizz Air (route prices) and Ryanair (prices for the good / expensive rating).
/// A search shows what is already there at once, the rest arrives later; the page polls how much is left.
/// Each airline has its own queue; the pauses between requests are kept per server (see Web).
/// </summary>
public sealed class FetchQueue
{
    public record Job(string Airline, string From, string To, DateOnly Month)
    {
        /// <summary>A job without a destination asks for the list of routes from the airport, not for prices.</summary>
        public bool Routes => To == "";
        public string Key => Airline switch
        {
            "FR" when Routes => Ryanair.RoutesKey(From),
            Others when Routes => Travelpayouts.RoutesKey(From),
            "FR" => Ryanair.MonthKey(From, To, Month),
            Others => Travelpayouts.MonthKey(From, To, Month),
            _ => Wizz.MonthKey(From, To, Month),
        };
    }

    /// <summary>The queue of the other airlines' prices (Aviasales) – one site made for programs, so a few requests at a time.</summary>
    public const string Others = "TP";

    /// <summary>A job waiting: Rank – its place in the search that asked for it, Asked – when a page asked for it last.</summary>
    sealed class Waiting(Job job) { public Job Job => job; public int Rank; public DateTime Asked; public long Order; }

    /// <summary>The waiting jobs of one airline. First what an open page still asks for, and of that the first things of every search –
    /// so a visitor sees the first flight soon even when somebody else's long search is in the queue.</summary>
    sealed class Lane(int atOnce)
    {
        public readonly Dictionary<string, Waiting> Jobs = [];
        public readonly SemaphoreSlim Ready = new(0);
        public int AtOnce => atOnce;
    }

    // Ryanair's routes and prices come from two servers, so two at a time; Web keeps the pauses per server
    readonly Dictionary<string, Lane> lanes = new() { ["FR"] = new(2), ["W6"] = new(1), [Others] = new(4) };
    readonly HashSet<string> running = [];
    readonly ConcurrentDictionary<string, DateTime> failed = new();
    long order;
    public static readonly TimeSpan RetryAfter = TimeSpan.FromHours(1);
    /// <summary>An open page asks every 2.5 s; a job nobody has asked for this long waits for the others.</summary>
    static readonly TimeSpan StillWanted = TimeSpan.FromSeconds(15);

    /// <summary>Queues a route month for fetching. rank – how many things of the same search wait before it. false – it failed recently, so we don't wait for it.</summary>
    public bool Enqueue(string airline, string from, string to, DateOnly month, int rank = 0)
    {
        var job = new Job(airline, from, to, new DateOnly(month.Year, month.Month, 1));
        if (failed.TryGetValue(job.Key, out var at) && DateTime.UtcNow - at < RetryAfter) return false;
        var lane = lanes[airline];
        lock (lanes)
        {
            if (running.Contains(job.Key)) return true;
            if (lane.Jobs.TryGetValue(job.Key, out var waiting)) { waiting.Rank = Math.Min(waiting.Rank, rank); waiting.Asked = DateTime.UtcNow; return true; }
            lane.Jobs[job.Key] = new Waiting(job) { Rank = rank, Asked = DateTime.UtcNow, Order = order++ };
        }
        lane.Ready.Release();
        return true;
    }

    /// <summary>Queues the list of routes from an airport.</summary>
    public bool EnqueueRoutes(string airline, string from, int rank = 0) => Enqueue(airline, from, "", default, rank);

    /// <summary>Waiting or being fetched: no new answer is saved yet.</summary>
    public bool Has(string key) { lock (lanes) return running.Contains(key) || lanes.Values.Any(l => l.Jobs.ContainsKey(key)); }

    /// <summary>One entry per worker: the airlines, as many times as requests may run at once.</summary>
    public IEnumerable<string> Workers => lanes.SelectMany(l => Enumerable.Repeat(l.Key, l.Value.AtOnce));

    public async Task<Job> Next(string airline, CancellationToken stop)
    {
        var lane = lanes[airline];
        await lane.Ready.WaitAsync(stop);
        lock (lanes)
        {
            var wanted = DateTime.UtcNow - StillWanted;
            var best = lane.Jobs.Values.OrderBy(w => w.Asked < wanted).ThenBy(w => w.Rank).ThenBy(w => w.Order).First();
            lane.Jobs.Remove(best.Job.Key);
            running.Add(best.Job.Key);
            return best.Job;
        }
    }

    public void Done(Job job) { lock (lanes) running.Remove(job.Key); }
    public void Failed(Job job) => failed[job.Key] = DateTime.UtcNow;
}

public sealed class FetchWorker(FetchQueue queue, IServiceScopeFactory scopes, ILogger<FetchWorker> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stop) =>
        Task.WhenAll(queue.Workers.Select(airline => Loop(airline, stop)));

    async Task Loop(string airline, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            var job = await queue.Next(airline, stop);
            try
            {
                using var scope = scopes.CreateScope();
                T Get<T>() where T : notnull => scope.ServiceProvider.GetRequiredService<T>();
                var ok = job.Airline switch
                {
                    "FR" => job.Routes ? await Get<Ryanair>().FetchRoutes(job.From) : await Get<Ryanair>().FetchMonth(job.From, job.To, job.Month),
                    FetchQueue.Others => job.Routes ? await Get<Travelpayouts>().FetchRoutes(job.From) : await Get<Travelpayouts>().FetchMonth(job.From, job.To, job.Month),
                    _ => await Get<Wizz>().FetchMonth(job.From, job.To, job.Month),
                };
                if (!ok) queue.Failed(job);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                queue.Failed(job);
                logger.LogWarning("{Airline} {From}-{To} {Month}: {Error}", job.Airline, job.From, job.To, job.Month, e.Message);
            }
            finally { queue.Done(job); }
        }
    }
}

/// <summary>The Travelpayouts API token (user-secrets "Travelpayouts:Token"). Empty – other airlines are skipped.</summary>
public sealed record TravelpayoutsToken(string? Value);

/// <summary>
/// Other airlines (LOT, TAP, Norwegian…) from the Travelpayouts (Aviasales) Data API: the cheapest direct flight per day seen in
/// Aviasales searches. Ryanair is skipped – its prices always come live. Wizz Air prices are kept as a stand-in until the
/// live Wizz Air prices arrive (see Endpoints.WithoutLiveDuplicates).
/// </summary>
public sealed class Travelpayouts(CacheStore cache, IWeb web, PriceLog log, Notes notes, TravelpayoutsToken token)
{
    const string Api = "https://api.travelpayouts.com";
    public bool Enabled => !string.IsNullOrWhiteSpace(token.Value);
    static bool Other(string airline) => !Airlines.IsRyanair(airline) && !Airlines.IsWizz(airline);
    static string D(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Destinations with a direct flight from the city (other airlines only). From – the airport shown for the city.</summary>
    public async Task<List<RouteLink>> Routes(string iata, string shownFrom)
    {
        if (!Enabled) return [];
        var hit = await Load(RoutesKey(iata), RoutesKeep, $"{Api}/v1/prices/direct?origin={TravelpayoutsJson.City(iata)}&destination=-&currency=pln");
        return hit is null ? [] : Links(hit, shownFrom);
    }

    static readonly TimeSpan RoutesKeep = TimeSpan.FromHours(24);
    public static string RoutesKey(string iata) => $"tp:direct:{TravelpayoutsJson.City(iata)}";
    static List<RouteLink> Links(CacheStore.Hit hit, string shownFrom) => TravelpayoutsJson.Direct(hit.Body, shownFrom).Where(r => Other(r.Airline)).ToList();

    /// <summary>The same when it is saved already; null – it has to be asked for (see FetchQueue).</summary>
    public async Task<List<RouteLink>?> CachedRoutes(string iata, string shownFrom) =>
        !Enabled ? [] : await cache.Peek(RoutesKey(iata), RoutesKeep) is { } hit ? Links(hit, shownFrom) : null;

    /// <summary>The saved routes up to a week old, and whether they are due for a refresh.</summary>
    public async Task<(List<RouteLink>? Routes, bool Due)> SavedRoutes(string iata, string shownFrom) =>
        !Enabled ? ([], false) : await cache.Saved(RoutesKey(iata), RoutesKeep, CacheStore.OldRoutes) is var (hit, due) && hit is not null ? (Links(hit, shownFrom), due) : (null, true);

    /// <summary>The saved prices up to a day old (each says when it was checked), and whether they are due for a refresh.</summary>
    public async Task<(List<Fare>? Fares, bool Due)> SavedMonth(string from, string to, DateOnly month) =>
        !Enabled ? ([], false) : await cache.Saved(MonthKey(from, to, month), PricesKeep, CacheStore.OldPrices) is var (hit, due) && hit is not null ? (Parse(hit), due) : (null, true);

    public async Task<bool> FetchRoutes(string iata)
    {
        await Routes(iata, iata);
        return await CachedRoutes(iata, iata) is not null;
    }

    public Task<List<Fare>> Day(string iata, DateOnly day) =>
        Prices($"tp:day:{TravelpayoutsJson.City(iata)}:{D(day)}", $"origin={TravelpayoutsJson.City(iata)}&departure_at={D(day)}");

    public Task<List<Fare>> Month(string from, string to, DateOnly month) =>
        Prices(MonthKey(from, to, month),
            $"origin={TravelpayoutsJson.City(from)}&destination={TravelpayoutsJson.City(to)}&departure_at={month.ToString("yyyy-MM", CultureInfo.InvariantCulture)}");

    public static string MonthKey(string from, string to, DateOnly month) =>
        string.Create(CultureInfo.InvariantCulture, $"tp:month:{TravelpayoutsJson.City(from)}:{TravelpayoutsJson.City(to)}:{month:yyyy-MM}");

    /// <summary>The month's prices when they are saved already; null – they have to be asked for (see FetchQueue).</summary>
    public async Task<List<Fare>?> CachedMonth(string from, string to, DateOnly month) =>
        !Enabled ? [] : await cache.Peek(MonthKey(from, to, month), PricesKeep) is { } hit ? Parse(hit) : null;

    /// <summary>Asks for the month in the background; false – it didn't work this time.</summary>
    public async Task<bool> FetchMonth(string from, string to, DateOnly month)
    {
        await Month(from, to, month);
        return await CachedMonth(from, to, month) is not null;
    }

    /// <summary>Return tickets with both legs direct for one outbound and one return day (any destination, cheapest first).</summary>
    public async Task<List<RoundTrip>> ReturnTickets(string iata, DateOnly outDay, DateOnly backDay)
    {
        if (!Enabled) return [];
        var city = TravelpayoutsJson.City(iata);
        var hit = await Load($"tp:return:{city}:{D(outDay)}:{D(backDay)}", TimeSpan.FromHours(6),
            $"{Api}/aviasales/v3/prices_for_dates?origin={city}&departure_at={D(outDay)}&return_at={D(backDay)}&one_way=false&direct=true&currency=pln&sorting=price&limit=1000");
        // return prices are not one-way prices – they don't go to the price history
        return hit is null ? [] : TravelpayoutsJson.RoundTrips(hit.Body, "PLN", new DateTimeOffset(hit.FetchedAtUtc, TimeSpan.Zero));
    }

    /// <summary>Destination cities with a direct flight seen on Aviasales in the month (one-way and return searches).</summary>
    public async Task<HashSet<string>> SeenInMonth(string iata, DateOnly month)
    {
        var seen = new HashSet<string>();
        if (!Enabled) return seen;
        var city = TravelpayoutsJson.City(iata);
        var m = month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        foreach (var oneWay in new[] { true, false })
        {
            var hit = await Load($"tp:seen:{city}:{m}:{(oneWay ? 1 : 2)}", TimeSpan.FromHours(12),
                $"{Api}/aviasales/v3/prices_for_dates?origin={city}&departure_at={m}&one_way={(oneWay ? "true" : "false")}&direct=true&currency=pln&limit=1000");
            if (hit is null) continue;
            foreach (var f in oneWay ? TravelpayoutsJson.Prices(hit.Body, "PLN", default) : TravelpayoutsJson.RoundTrips(hit.Body, "PLN", default).Select(r => r.Out))
                seen.Add(Metro.Key(f.To));
        }
        return seen;
    }

    /// <summary>The first day with a direct flight from `after` on (other airlines; Aviasales searches only cover some days).</summary>
    public async Task<DateOnly?> NextDate(string from, string to, DateOnly after)
    {
        var fares = await Prices($"tp:any:{TravelpayoutsJson.City(from)}:{TravelpayoutsJson.City(to)}",
            $"origin={TravelpayoutsJson.City(from)}&destination={TravelpayoutsJson.City(to)}");
        var days = fares.Where(f => !Airlines.IsWizz(f.Airline)).Select(f => f.Day).Where(d => d >= after).Order().ToList();
        return days.Count > 0 ? days[0] : null;
    }

    /// <summary>Per destination city the cheapest return ticket (with changes too) Aviasales users found – for "cheapest to a country".</summary>
    public async Task<List<CheapestTo>> Cheapest(string iata, DateOnly? month)
    {
        if (!Enabled) return [];
        var city = TravelpayoutsJson.City(iata);
        var m = month?.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var hit = await Load($"tp:cheap:{city}:{m}", TimeSpan.FromHours(6),
            $"{Api}/v1/prices/cheap?origin={city}&destination=-&currency=pln" + (m is null ? "" : $"&depart_date={m}"));
        return hit is null ? [] : FarAway.Cheapest(hit.Body);
    }

    /// <summary>One-way tickets to one city, changes allowed, cheapest first.</summary>
    public async Task<List<AnyFare>> AnyOneWay(string iata, string toCity, DateOnly? month)
    {
        if (!Enabled) return [];
        var city = TravelpayoutsJson.City(iata);
        var m = month?.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var hit = await Load($"tp:anyway:{city}:{toCity}:{m}", TimeSpan.FromHours(6),
            $"{Api}/aviasales/v3/prices_for_dates?origin={city}&destination={toCity}&one_way=true&direct=false&currency=pln&sorting=price&limit=30" + (m is null ? "" : $"&departure_at={m}"));
        return hit is null ? [] : FarAway.OneWay(hit.Body);
    }

    static readonly TimeSpan PricesKeep = TimeSpan.FromHours(6);
    static List<Fare> Parse(CacheStore.Hit hit) =>
        TravelpayoutsJson.Prices(hit.Body, "PLN", new DateTimeOffset(hit.FetchedAtUtc, TimeSpan.Zero)).Where(f => !Airlines.IsRyanair(f.Airline)).ToList();

    async Task<List<Fare>> Prices(string key, string query)
    {
        if (!Enabled) return [];
        var hit = await Load(key, PricesKeep, $"{Api}/aviasales/v3/prices_for_dates?{query}&direct=true&one_way=true&currency=pln&sorting=price&limit=1000");
        if (hit is null) return [];
        var fares = Parse(hit);
        if (hit.Fresh) await log.Save(fares, hit.FetchedAtUtc);
        return fares;
    }

    async Task<CacheStore.Hit?> Load(string key, TimeSpan ttl, string url)
    {
        // the token goes in a header, so it never ends up in URLs, logs or the cache
        try { return await cache.GetOrLoad(key, ttl, () => web.Get(url, new Dictionary<string, string> { ["X-Access-Token"] = token.Value! })); }
        catch (Exception e) { notes.Add(Lang.T("Travelpayouts is not responding – no prices from other airlines.", "Travelpayouts nie odpowiada – brak cen innych linii."), e); return null; }
    }
}
