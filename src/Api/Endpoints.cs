using System.Globalization;
using Domain;

namespace Api;

public static partial class Endpoints
{
    /// <summary>The airport for the page – with Polish city and airport names on a Polish page ("Mediolan", "Rzym").</summary>
    public static AirportDto Dto(Airport a) => Lang.Pl
        ? new(a.Iata, a.NamePl ?? a.Name, PlaceNames.Pl(a.CityPl ?? a.City), a.Country, a.Lat, a.Lon, Metro.Key(a.Iata))
        : new(a.Iata, a.Name, a.City, a.Country, a.Lat, a.Lon, Metro.Key(a.Iata));

    static IReadOnlyList<LinkDto>? Links(IReadOnlyList<(string Name, string Url)> l) => l.Count == 0 ? null : l.Select(x => new LinkDto(x.Name, Lang.Url(x.Url)!)).ToList();

    static AirportDto Dto(AirportBook book, string iata) =>
        book.Find(iata) is { } a ? Dto(a) : new AirportDto(iata, iata, iata, "", 0, 0, iata);

    static bool Known(AirportBook book, Fare f) => book.Find(f.From) is not null && book.Find(f.To) is not null;

    /// <summary>All airports of the city ("WAW" → Chopin + Modlin), or only the given one when only = true.</summary>
    static List<Airport>? City(AirportBook book, string code, bool? only = null)
    {
        if (book.Find(code) is not { } airport) return null;
        return only == true ? [airport] : Metro.Airports(code).Select(book.Find).OfType<Airport>().ToList();
    }

    /// <summary>Travelpayouts' Wizz Air prices stand in only until the live ones are there (same route and day).</summary>
    static IEnumerable<Fare> WithoutLiveDuplicates(IEnumerable<Fare> tp, IReadOnlyCollection<Fare> live) =>
        tp.Where(f => !Airlines.IsWizz(f.Airline)
            || !live.Any(l => Airlines.IsWizz(l.Airline) && l.From == f.From && l.To == f.To && l.Day == f.Day));

    static IResult Error(string message, int status = 400) => Results.Json(new { error = message }, statusCode: status);

    static DateOnly Today(TimeProvider clock) => DateOnly.FromDateTime(clock.GetLocalNow().Date);

    public static void MapFlightEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api").RequireRateLimiting("api");

        api.MapGet("/health", (TimeProvider clock, IConfiguration cfg) => Results.Ok(new
        {
            ok = true,
            today = DateOnly.FromDateTime(clock.GetLocalNow().Date).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            demo = cfg.GetValue<bool>("Demo"),
        }));

        api.MapGet("/airports", (string? q, AirportBook book) => book.Search(q).Select(Dto));

        api.MapGet("/airports/list", (AirportBook book) => book.Listed.Select(Dto));

        api.MapGet("/airports/{code}", (string code, AirportBook book) =>
            book.Find(code) is { } a
                ? Results.Ok(new AirportInfo(Dto(a), City(book, code)!.Select(Dto).ToList()))
                : Error(Lang.T($"Unknown airport {code}.", $"Nieznane lotnisko {code}."), 404));

        api.MapGet("/routes/{code}", async (string code, bool? only, string? month, AirportBook book, Ryanair ryanair, Wizz wizz, Travelpayouts tp,
            FetchQueue queue, Rates rates, Notes notes, TimeProvider clock) =>
        {
            if (City(book, code, only) is not { } city) return Error(Lang.T($"Unknown airport {code}.", $"Nieznane lotnisko {code}."), 404);
            DateOnly? m = null;
            if (!string.IsNullOrEmpty(month))
            {
                if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var mm))
                    return Error(Lang.T("Give the month as yyyy-mm.", "Podaj miesiąc (rrrr-mm)."));
                if (mm.AddMonths(1) <= Today(clock) || mm > Today(clock).AddDays(365)) return Error(Lang.T("Pick a month from now to a year ahead.", "Wybierz miesiąc od teraz do roku naprzód."));
                m = mm;
            }
            var codes = city.Select(a => a.Iata).ToHashSet();
            var links = new List<RouteLink>();
            foreach (var a in city) links.AddRange(await ryanair.Routes(a.Iata));
            links.AddRange((await wizz.Routes()).Where(r => codes.Contains(r.From)));
            if (only != true) links.AddRange(await tp.Routes(code, city[0].Iata));
            var today = Today(clock);
            var destinations = links
                .Where(l => !codes.Contains(l.To) && book.Find(l.To) is not null)
                .GroupBy(l => l.To)
                .Select(g =>
                {
                    var to = book.Find(g.Key)!;
                    var km = city.Min(a => Geo.Km(a, to));
                    var airlines = g.DistinctBy(x => (x.Airline, x.From))
                        .Select(x => { var i = Airlines.Info(x.Airline); return new AirlineDto(i.Code, i.Name, i.Color, x.From, Airlines.IsNew(x.Since, today) ? x.Since : null); })
                        .OrderBy(x => x.Name).ThenBy(x => x.From).ToList();
                    return new DestinationDto(Dto(to), (int)Math.Round(km), airlines);
                })
                .OrderBy(d => d.Km).ToList();
            var pending = 0;
            if (m is { } first)
            {
                // which destinations have a flight in the month: Ryanair – one request per airport, Wizz Air – the month timetables
                // (fetched in the background), other airlines – flights seen on Aviasales that month
                var last = first.AddMonths(1).AddDays(-1);
                var start = first < today ? today : first;
                var cheapest = new Dictionary<string, decimal>();
                var flies = new HashSet<string>();
                void Seen(Fare f, decimal? pln)
                {
                    flies.Add(f.To);
                    if (pln is { } p && (!cheapest.TryGetValue(f.To, out var c) || p < c)) cheapest[f.To] = p;
                }
                var r8 = await rates.Get();
                foreach (var a in city)
                    foreach (var f in await ryanair.Range(a.Iata, start, last)) Seen(f, Money.Pln(f.Price, f.Currency, r8));
                foreach (var r in (await wizz.Routes()).Where(r => codes.Contains(r.From) && (r.Since is null || r.Since <= last)))
                {
                    var fares = await wizz.Cached(r.From, r.To, first);
                    if (fares is null) { if (queue.Enqueue("W6", r.From, r.To, first, pending)) pending++; continue; }
                    foreach (var f in fares.Where(f => f.From == r.From && f.Day >= start)) Seen(f, Money.Pln(f.Price, f.Currency, r8));
                }
                var seenTp = only == true ? [] : await tp.SeenInMonth(code, first);
                destinations = destinations.Select(d =>
                {
                    var key = Metro.Key(d.Airport.Iata);
                    var yes = flies.Contains(d.Airport.Iata) || seenTp.Contains(key);
                    // Ryanair and Wizz Air answer for all their routes – no flight means none that month; other airlines only show what was searched
                    var onlyOthers = d.Airlines.All(x => !Airlines.IsRyanair(x.Code) && !Airlines.IsWizz(x.Code));
                    var state = yes ? "yes" : onlyOthers ? "unknown" : pending > 0 && d.Airlines.Any(x => Airlines.IsWizz(x.Code)) ? "unknown" : "no";
                    return d with { InMonth = state, FromPln = cheapest.TryGetValue(d.Airport.Iata, out var p) ? p : null };
                }).ToList();
            }
            return Results.Ok(new RoutesResult(city.Select(Dto).ToList(), destinations, notes.All, m?.ToString("yyyy-MM"), pending));
        });

        // cheapest to a country: changes allowed (Aviasales searches), e.g. Canada or the USA from Warsaw
        api.MapGet("/far/{code}", async (string code, string? month, string? country, AirportBook book, Travelpayouts tp, Notes notes, TimeProvider clock) =>
        {
            if (City(book, code) is not { } city) return Error(Lang.T($"Unknown airport {code}.", $"Nieznane lotnisko {code}."), 404);
            DateOnly? m = null;
            if (!string.IsNullOrEmpty(month))
            {
                if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var mm)
                    || mm.AddMonths(1) <= Today(clock) || mm > Today(clock).AddDays(365))
                    return Error(Lang.T("Pick a month from now to a year ahead.", "Wybierz miesiąc od teraz do roku naprzód."));
                m = mm;
            }
            if (!tp.Enabled)
                return Results.Ok(new FarResult([], null, [], [Lang.T("Flights with changes need the Travelpayouts token.", "Loty z przesiadkami wymagają tokenu Travelpayouts.")]));
            var home = city.Select(a => Metro.Key(a.Iata)).ToHashSet();
            Airport? Where(string c) => book.Find(TravelpayoutsJson.Airport(c));
            var all = (await tp.Cheapest(code, m)).Where(c => Where(c.City) is { } a && !home.Contains(Metro.Key(a.Iata))).ToList();
            var countries = all.GroupBy(c => Where(c.City)!.Country)
                .Select(g => new FarCountryDto(g.Key, g.Min(c => c.Price), g.Count())).OrderBy(c => c.Code).ToList();
            var places = new List<FarPlaceDto>();
            var cc = country?.Trim().ToUpperInvariant();
            if (!string.IsNullOrEmpty(cc))
            {
                foreach (var c in FarAway.InCountry(all, x => Where(x)?.Country, cc, 8))
                {
                    var to = Where(c.City)!;
                    var fares = (await tp.AnyOneWay(code, c.City, m)).Take(3).Select(f =>
                    {
                        var i = Airlines.Info(f.Airline);
                        // with changes the whole ticket is sold by travel sites, not by the first airline – so always the comparison sites
                        var compare = Links(Airlines.CompareLinks("", f.From, f.To, DateOnly.FromDateTime(f.Departure)));
                        return new FarFareDto(i.Code, i.Name, i.Color, Dto(book, f.From), Dto(book, f.To), f.Departure, f.Changes, f.Minutes, f.Price,
                            f.Link ?? compare?.FirstOrDefault(x => x.Name == "Google Flights")?.Url ?? "", compare);
                    }).ToList();
                    var day = DateOnly.FromDateTime(c.Departure);
                    var search = Airlines.CompareLinks("", city[0].Iata, to.Iata, day).First(x => x.Name == "Google Flights").Url;
                    search = Lang.Url(search)!;
                    places.Add(new FarPlaceDto(Dto(to), (int)Math.Round(city.Min(a => Geo.Km(a, to))), c.Price, c.Changes, c.Departure, c.Return, fares, search));
                }
            }
            return Results.Ok(new FarResult(countries, string.IsNullOrEmpty(cc) ? null : cc, places, notes.All, m?.ToString("yyyy-MM")));
        });

        api.MapGet("/day/{code}", async (string code, string? date, bool? only, AirportBook book, Ryanair ryanair, Wizz wizz, Travelpayouts tp, FetchQueue queue,
            PriceLog log, Rates rates, Notes notes, TimeProvider clock) =>
        {
            if (City(book, code, only) is not { } city) return Error(Lang.T($"Unknown airport {code}.", $"Nieznane lotnisko {code}."), 404);
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                return Error(Lang.T("Give a date (yyyy-mm-dd).", "Podaj datę (rrrr-mm-dd)."));
            var today = Today(clock);
            if (day < today) return Error(Lang.T("That date has passed – pick today or later.", "Ta data już minęła – wybierz dzisiaj lub później."));
            if (day > today.AddDays(365)) return Error(Lang.T("Airlines sell flights at most a year ahead.", "Linie sprzedają loty najwyżej rok naprzód."));

            var codes = city.Select(a => a.Iata).ToHashSet();
            var fares = new List<Fare>();
            var pending = 0;
            foreach (var a in city)
            {
                fares.AddRange(await ryanair.Day(a.Iata, day));
                // the month calendar of every route – about 30 prices for the good / expensive rating
                foreach (var r in await ryanair.Routes(a.Iata))
                    if (!await ryanair.HasMonth(a.Iata, r.To, day) && queue.Enqueue("FR", a.Iata, r.To, day, pending)) pending++;
            }
            foreach (var r in (await wizz.Routes()).Where(r => codes.Contains(r.From) && (r.Since is null || r.Since <= day)))
            {
                var month = await wizz.Cached(r.From, r.To, day);
                if (month is null) { if (queue.Enqueue("W6", r.From, r.To, day, pending)) pending++; continue; }
                fares.AddRange(month.Where(f => f.Day == day && codes.Contains(f.From)));
            }
            if (only != true) fares.AddRange(WithoutLiveDuplicates((await tp.Day(code, day)).Where(f => f.Day == day && Known(book, f)), fares));
            var map = await Mapper(book, rates, log, [Metro.Key(code)], day, day);
            var dtos = fares.StillAhead(clock.GetLocalNow().DateTime).DistinctBy(f => (f.Airline, f.From, f.To, f.Departure))
                .Select(f => map.Fare(f)).OrderBy(f => f.Pln ?? decimal.MaxValue).ToList();
            return Results.Ok(new DayResult(day, city.Select(Dto).ToList(), dtos, pending, notes.All));
        });

        // one return search for an outbound and a return flight picked separately in the route calendars (null: book each on its own)
        api.MapGet("/return-link", (string? outAirline, string? outFrom, string? outTo, DateOnly? outDay,
                                    string? backAirline, string? backFrom, string? backTo, DateOnly? backDay) =>
            outAirline is null || outFrom is null || outTo is null || outDay is null || backAirline is null || backFrom is null || backTo is null || backDay is null
                ? Error(Lang.T("Pick a flight there and a flight back.", "Wybierz lot tam i lot powrotny."))
                : Results.Ok(new { link = Lang.Url(Airlines.ReturnLink(outAirline, outFrom, outTo, outDay.Value, backAirline, backFrom, backTo, backDay.Value)) }));

        api.MapGet("/month", async (string? from, string? to, string? month, bool? only, AirportBook book, Ryanair ryanair, Wizz wizz, Travelpayouts tp,
            PriceLog log, Rates rates, Notes notes, TimeProvider clock) =>
        {
            if (from is null || to is null || City(book, from, only) is not { } fromCity || City(book, to) is not { } toCity)
                return Error(Lang.T("Pick the departure and arrival airport.", "Wybierz lotnisko wylotu i przylotu."));
            if (Metro.SameCity(from, to)) return Error(Lang.T("Departure and arrival are the same city.", "Wylot i przylot to to samo miasto."));
            if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var first))
                return Error(Lang.T("Give a month (yyyy-mm).", "Podaj miesiąc (rrrr-mm)."));
            var today = Today(clock);
            if (first.AddMonths(1) <= today) return Error(Lang.T("That month has passed.", "Ten miesiąc już minął."));

            var fromCodes = fromCity.Select(a => a.Iata).ToHashSet();
            var toCodes = toCity.Select(a => a.Iata).ToHashSet();
            var outbound = new List<Fare>();
            var inbound = new List<Fare>();
            foreach (var f in fromCity)
                foreach (var r in (await ryanair.Routes(f.Iata)).Where(r => toCodes.Contains(r.To)))
                {
                    outbound.AddRange(await ryanair.Month(f.Iata, r.To, first));
                    inbound.AddRange(await ryanair.Month(r.To, f.Iata, first));
                }
            foreach (var r in (await wizz.Routes()).Where(r => fromCodes.Contains(r.From) && toCodes.Contains(r.To)))
            {
                var both = await SafeWizzMonth(wizz, notes, r.From, r.To, first);
                outbound.AddRange(both.Where(f => fromCodes.Contains(f.From) && toCodes.Contains(f.To)));
                inbound.AddRange(both.Where(f => toCodes.Contains(f.From) && fromCodes.Contains(f.To)));
            }
            outbound.AddRange(WithoutLiveDuplicates((await tp.Month(from, to, first)).Where(f => Known(book, f) && (only != true || fromCodes.Contains(f.From))), outbound));
            inbound.AddRange(WithoutLiveDuplicates((await tp.Month(to, from, first)).Where(f => Known(book, f) && (only != true || fromCodes.Contains(f.To))), inbound));
            var map = await Mapper(book, rates, log, [Metro.Key(from), Metro.Key(to)], first, first.AddMonths(1).AddDays(-1));
            List<FareDto> Prepare(IEnumerable<Fare> list) => list.StillAhead(clock.GetLocalNow().DateTime)
                .DistinctBy(f => (f.Airline, f.From, f.To, f.Departure)).Select(f => map.Fare(f))
                .OrderBy(f => f.Departure).ThenBy(f => f.Pln).ToList();
            var o = Prepare(outbound);
            var i = Prepare(inbound);
            // an empty month: when is the nearest flight – or does nobody fly this route at all?
            NextInfo? nextOut = o.Count == 0 ? await NextFlight(fromCity, toCity, today, ryanair, wizz, tp) : null;
            NextInfo? nextBack = i.Count == 0 ? await NextFlight(toCity, fromCity, today, ryanair, wizz, tp) : null;
            var known = (o.Count > 0 || nextOut?.RouteKnown == true) || (i.Count > 0 || nextBack?.RouteKnown == true);
            if (!known) notes.Add(Lang.T($"No airline we check flies {fromCity[0].City} – {toCity[0].City} directly.", $"Żadna ze sprawdzanych linii nie lata bezpośrednio {Dto(fromCity[0]).City} – {Dto(toCity[0]).City}."));
            return Results.Ok(new MonthResult(Dto(fromCity[0]), Dto(toCity[0]), first.ToString("yyyy-MM"), o, i,
                Prices.Stats(o.Select(f => f.Pln).OfType<decimal>()), Prices.Stats(i.Select(f => f.Pln).OfType<decimal>()), 0, notes.All,
                known, nextOut?.Date, nextBack?.Date));
        });

        api.MapGet("/weekends", (TimeProvider clock) =>
            Weekend.Upcoming(Today(clock), 10).Select(w => new WindowDto(w.OutFrom, w.Saturday, w.Sunday, w.Monday)));

        api.MapGet("/trip/{code}", async (string code, string? outFrom, string? outTo, string? backFrom, string? backTo, double? minHours,
            bool? only, AirportBook book, Ryanair ryanair, Wizz wizz, Travelpayouts tp, FetchQueue queue, PriceLog log, Rates rates,
            Notes notes, TimeProvider clock) =>
        {
            if (City(book, code, only) is not { } city) return Error(Lang.T($"Unknown airport {code}.", $"Nieznane lotnisko {code}."), 404);
            var dates = new[] { outFrom, outTo, backFrom, backTo }.Select(ParseDay).ToArray();
            if (dates.Any(d => d is null)) return Error(Lang.T("Give the outbound and return dates (yyyy-mm-dd).", "Podaj daty wylotu i powrotu (rrrr-mm-dd)."));
            var w = new TripWindow(dates[0]!.Value, dates[1]!.Value, dates[2]!.Value, dates[3]!.Value);
            var today = Today(clock);
            if (w.Problem(today) is { } problem) return Error(Lang.T(problem.En, problem.Pl));

            var codes = city.Select(a => a.Iata).ToHashSet();
            var outs = new List<Fare>();
            var backs = new List<Fare>();
            foreach (var a in city)
                foreach (var (o, b) in await ryanair.Trip(a.Iata, w)) { outs.Add(o); backs.Add(b); }
            var pending = 0;
            foreach (var r in (await wizz.Routes()).Where(r => codes.Contains(r.From) && (r.Since is null || r.Since <= w.BackTo)))
                foreach (var m in w.Months())
                {
                    var fares = await wizz.Cached(r.From, r.To, m);
                    if (fares is null) { if (queue.Enqueue("W6", r.From, r.To, m, pending)) pending++; continue; }
                    outs.AddRange(fares.Where(f => codes.Contains(f.From) && w.IsOut(f.Day) && f.Day >= today));
                    backs.AddRange(fares.Where(f => codes.Contains(f.To) && w.IsBack(f.Day)));
                }
            var now = clock.GetLocalNow().DateTime;
            var r8 = await rates.Get();
            IReadOnlyList<Trip> trips = Weekend.Combine(outs.StillAhead(now), backs.StillAhead(now), code, f => Money.Pln(f.Price, f.Currency, r8) is { } p ? Math.Round(p, MidpointRounding.AwayFromZero) : null, minHours ?? 6);
            // other airlines: return tickets seen on Aviasales, one request per (outbound day, return day)
            if (only != true && tp.Enabled)
            {
                var pairs = w.DayPairs().Where(p => p.Out >= today).ToList();
                if (pairs.Count <= MaxReturnSearches)
                {
                    var tickets = new List<RoundTrip>();
                    foreach (var (o, b) in pairs) tickets.AddRange((await tp.ReturnTickets(code, o, b)).Where(x => new[] { x.Out }.StillAhead(now).Any()));
                    trips = Weekend.WithReturnTickets(trips, tickets, code, minHours ?? 6);
                }
                else notes.Add(Lang.T($"Other airlines are searched for at most {MaxReturnSearches} combinations of days – narrow the dates to see them (now {pairs.Count}).", $"Inne linie są szukane dla najwyżej {MaxReturnSearches} par dni – zawęź daty, żeby je zobaczyć (teraz {pairs.Count})."));
            }
            var keys = trips.Select(t => Metro.Key(t.Back.From)).Append(Metro.Key(code)).ToList();
            var map = await Mapper(book, rates, log, keys, w.OutFrom, w.BackTo);
            var dtos = trips.Select(t => new TripDto(map.Fare(t.Out), map.Fare(t.Back), t.TotalPln, t.HoursThere,
                t.PricedTogether || (t.Out.Airline == t.Back.Airline && t.Back.From == t.Out.To && t.Back.To == t.Out.From
                    && (Airlines.IsRyanair(t.Out.Airline) || Airlines.IsWizz(t.Out.Airline)))
                    ? Lang.Url(Airlines.BookingLink(t.Out.Airline, t.Out.From, t.Out.To, t.Out.Day, t.Back.Day))! : "", t.PricedTogether,
                t.PricedTogether ? Links(Airlines.CompareLinks(t.Out.Airline, t.Out.From, t.Out.To, t.Out.Day, t.Back.Day)) : null)).ToList();
            return Results.Ok(new TripResult(new WindowDto(w.OutFrom, w.OutTo, w.BackFrom, w.BackTo),
                city.Select(Dto).ToList(), dtos, pending, notes.All));
        });
    }

    const int MaxReturnSearches = 16;

    record NextInfo(bool RouteKnown, DateOnly? Date);

    /// <summary>The nearest day with a direct flight between the cities (any airline we check), and whether anyone flies it at all.</summary>
    static async Task<NextInfo> NextFlight(List<Airport> from, List<Airport> to, DateOnly after, Ryanair ryanair, Wizz wizz, Travelpayouts tp)
    {
        var fromCodes = from.Select(a => a.Iata).ToHashSet();
        var toKeys = to.Select(a => Metro.Key(a.Iata)).ToHashSet();
        var known = false;
        var dates = new List<DateOnly>();
        foreach (var a in from)
            foreach (var r in (await ryanair.Routes(a.Iata)).Where(r => toKeys.Contains(Metro.Key(r.To))))
            {
                known = true;
                dates.AddRange((await ryanair.Dates(a.Iata, r.To)).Where(d => d >= after).Take(1));
            }
        foreach (var r in (await wizz.Routes()).Where(r => fromCodes.Contains(r.From) && toKeys.Contains(Metro.Key(r.To))))
        {
            known = true;
            if (await wizz.NextDate(r.From, r.To, after) is { } d) dates.Add(d);
        }
        if ((await tp.Routes(from[0].Iata, from[0].Iata)).Any(r => toKeys.Contains(Metro.Key(r.To)))) known = true;
        if (await tp.NextDate(from[0].Iata, to[0].Iata, after) is { } t) { known = true; dates.Add(t); }
        return new NextInfo(known, dates.Count > 0 ? dates.Min() : null);
    }

    static DateOnly? ParseDay(string? s) =>
        DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    static async Task<List<Fare>> SafeWizzMonth(Wizz wizz, Notes notes, string from, string to, DateOnly month)
    {
        try { return await wizz.Month(from, to, month); }
        catch (Exception) { notes.Add(Lang.T("Wizz Air is not responding – showing Ryanair only.", "Wizz Air nie odpowiada – pokazujemy tylko Ryanair.")); return []; }
    }

    static async Task<FareMapper> Mapper(AirportBook book, Rates rates, PriceLog log, IEnumerable<string> fromKeys, DateOnly first, DateOnly last) =>
        new(book, await rates.Get(), await log.From(fromKeys, first, last));

    sealed class FareMapper(AirportBook book, IReadOnlyDictionary<string, decimal> rates, List<PriceSample> samples)
    {
        public FareDto Fare(Fare f)
        {
            var pln = Money.Pln(f.Price, f.Currency, rates);
            var rating = pln is { } p ? Prices.Rate(p, Prices.Comparable(samples, f.From, f.To, f.Day)) : new PriceRating(Verdict.Unknown, 0, null);
            var info = Airlines.Info(f.Airline);
            return new FareDto(info.Code, info.Name, info.Color, Dto(book, f.From), Dto(book, f.To), f.Departure, f.Arrival,
                f.Times?.Select(t => t.ToString("HH:mm", CultureInfo.InvariantCulture)).ToList(), f.FlightNumber, f.Price, f.Currency, pln,
                new RatingDto(rating.Verdict.ToString(), rating.CheaperThan, rating.Stats?.Median, rating.Stats?.P25, rating.Stats?.P75, rating.Stats?.Count ?? 0),
                Lang.Url(Airlines.BookingLink(f.Airline, f.From, f.To, f.Day))!, f.Source.ToString(), f.FetchedAt.UtcDateTime,
                Links(Airlines.CompareLinks(f.Airline, f.From, f.To, f.Day)));
        }
    }
}
