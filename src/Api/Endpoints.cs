using System.Globalization;
using Domain;

namespace Api;

public static class Endpoints
{
    public static AirportDto Dto(Airport a) => new(a.Iata, a.Name, a.City, a.Country, a.Lat, a.Lon);

    static AirportDto Dto(AirportBook book, string iata) =>
        book.Find(iata) is { } a ? Dto(a) : new AirportDto(iata, iata, iata, "", 0, 0);

    static bool Known(AirportBook book, Fare f) => book.Find(f.From) is not null && book.Find(f.To) is not null;

    static List<Airport>? City(AirportBook book, string code)
    {
        if (book.Find(code) is null) return null;
        return Metro.Airports(code).Select(book.Find).OfType<Airport>().ToList();
    }

    static IResult Error(string message, int status = 400) => Results.Json(new { error = message }, statusCode: status);

    static DateOnly Today(TimeProvider clock) => DateOnly.FromDateTime(clock.GetLocalNow().Date);

    public static void MapFlightEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/health", (TimeProvider clock, IConfiguration cfg) => Results.Ok(new
        {
            ok = true,
            today = DateOnly.FromDateTime(clock.GetLocalNow().Date).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            demo = cfg.GetValue<bool>("Demo"),
        }));

        api.MapGet("/airports", (string? q, AirportBook book) => book.Search(q).Select(Dto));

        api.MapGet("/airports/{code}", (string code, AirportBook book) =>
            book.Find(code) is { } a
                ? Results.Ok(new AirportInfo(Dto(a), City(book, code)!.Select(Dto).ToList()))
                : Error($"Nie znam lotniska {code}.", 404));

        api.MapGet("/routes/{code}", async (string code, AirportBook book, Ryanair ryanair, Wizz wizz, Travelpayouts tp, Notes notes, TimeProvider clock) =>
        {
            if (City(book, code) is not { } city) return Error($"Nie znam lotniska {code}.", 404);
            var codes = city.Select(a => a.Iata).ToHashSet();
            var links = new List<RouteLink>();
            foreach (var a in city) links.AddRange(await ryanair.Routes(a.Iata));
            links.AddRange((await wizz.Routes()).Where(r => codes.Contains(r.From)));
            links.AddRange(await tp.Routes(code, city[0].Iata));
            var today = Today(clock);
            var destinations = links
                .Where(l => !codes.Contains(l.To) && book.Find(l.To) is not null)
                .GroupBy(l => l.To)
                .Select(g =>
                {
                    var to = book.Find(g.Key)!;
                    var km = city.Min(a => Geo.Km(a, to));
                    var airlines = g.DistinctBy(x => (x.Airline, x.From))
                        .Select(x => { var i = Airlines.Info(x.Airline); return new AirlineDto(i.Code, i.Name, i.Color, x.From, x.Since > today ? x.Since : null); })
                        .OrderBy(x => x.Name).ThenBy(x => x.From).ToList();
                    return new DestinationDto(Dto(to), (int)Math.Round(km), airlines);
                })
                .OrderBy(d => d.Km).ToList();
            return Results.Ok(new RoutesResult(city.Select(Dto).ToList(), destinations, notes.All));
        });

        api.MapGet("/day/{code}", async (string code, string? date, AirportBook book, Ryanair ryanair, Wizz wizz, Travelpayouts tp, FetchQueue queue,
            PriceLog log, Rates rates, Notes notes, TimeProvider clock) =>
        {
            if (City(book, code) is not { } city) return Error($"Nie znam lotniska {code}.", 404);
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                return Error("Give a date (yyyy-mm-dd).");
            var today = Today(clock);
            if (day < today) return Error("That date has passed – pick today or later.");
            if (day > today.AddDays(365)) return Error("Airlines sell flights at most a year ahead.");

            var codes = city.Select(a => a.Iata).ToHashSet();
            var fares = new List<Fare>();
            var pending = 0;
            foreach (var a in city)
            {
                fares.AddRange(await ryanair.Day(a.Iata, day));
                // the month calendar of every route – about 30 prices for the good / expensive rating
                foreach (var r in await ryanair.Routes(a.Iata))
                    if (!await ryanair.HasMonth(a.Iata, r.To, day) && queue.Enqueue("FR", a.Iata, r.To, day)) pending++;
            }
            foreach (var r in (await wizz.Routes()).Where(r => codes.Contains(r.From) && (r.Since is null || r.Since <= day)))
            {
                var month = await wizz.Cached(r.From, r.To, day);
                if (month is null) { if (queue.Enqueue("W6", r.From, r.To, day)) pending++; continue; }
                fares.AddRange(month.Where(f => f.Day == day && codes.Contains(f.From)));
            }
            fares.AddRange((await tp.Day(code, day)).Where(f => f.Day == day && Known(book, f)));
            var map = await Mapper(book, rates, log, [Metro.Key(code)], day, day);
            var dtos = fares.DistinctBy(f => (f.Airline, f.From, f.To, f.Departure))
                .Select(f => map.Fare(f)).OrderBy(f => f.Pln ?? decimal.MaxValue).ToList();
            return Results.Ok(new DayResult(day, city.Select(Dto).ToList(), dtos, pending, notes.All));
        });

        api.MapGet("/month", async (string? from, string? to, string? month, AirportBook book, Ryanair ryanair, Wizz wizz, Travelpayouts tp,
            PriceLog log, Rates rates, Notes notes, TimeProvider clock) =>
        {
            if (from is null || to is null || City(book, from) is not { } fromCity || City(book, to) is not { } toCity)
                return Error("Pick the departure and arrival airport.");
            if (Metro.SameCity(from, to)) return Error("Departure and arrival are the same city.");
            if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var first))
                return Error("Give a month (yyyy-mm).");
            var today = Today(clock);
            if (first.AddMonths(1) <= today) return Error("That month has passed.");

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
                outbound.AddRange(both.Where(f => fromCodes.Contains(f.From)));
                inbound.AddRange(both.Where(f => toCodes.Contains(f.From)));
            }
            outbound.AddRange((await tp.Month(from, to, first)).Where(f => Known(book, f)));
            inbound.AddRange((await tp.Month(to, from, first)).Where(f => Known(book, f)));
            var map = await Mapper(book, rates, log, [Metro.Key(from), Metro.Key(to)], first, first.AddMonths(1).AddDays(-1));
            List<FareDto> Prepare(IEnumerable<Fare> list) => list.Where(f => f.Day >= today)
                .DistinctBy(f => (f.Airline, f.From, f.To, f.Departure)).Select(f => map.Fare(f))
                .OrderBy(f => f.Departure).ThenBy(f => f.Pln).ToList();
            var o = Prepare(outbound);
            var i = Prepare(inbound);
            if (o.Count == 0 && i.Count == 0)
                notes.Add("No direct flights found on this route this month.");
            return Results.Ok(new MonthResult(Dto(fromCity[0]), Dto(toCity[0]), first.ToString("yyyy-MM"), o, i,
                Prices.Stats(o.Select(f => f.Pln).OfType<decimal>()), Prices.Stats(i.Select(f => f.Pln).OfType<decimal>()), 0, notes.All));
        });

        api.MapGet("/weekends", (TimeProvider clock) =>
            Weekend.Upcoming(Today(clock), 10).Select(w => new WeekendDto(w.Friday, w.Saturday, w.Sunday, w.Monday)));

        api.MapGet("/weekend/{code}", async (string code, string? friday, double? minHours, AirportBook book, Ryanair ryanair,
            Wizz wizz, FetchQueue queue, PriceLog log, Rates rates, Notes notes, TimeProvider clock) =>
        {
            if (City(book, code) is not { } city) return Error($"Nie znam lotniska {code}.", 404);
            var today = Today(clock);
            var window = Weekend.Upcoming(today, 1)[0];
            if (friday is not null)
            {
                if (!DateOnly.TryParseExact(friday, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var f) || f.DayOfWeek != DayOfWeek.Friday)
                    return Error("Give the Friday the weekend starts on (yyyy-mm-dd).");
                if (f.AddDays(1) < today) return Error("That weekend has passed.");
                window = new WeekendWindow(f);
            }
            var codes = city.Select(a => a.Iata).ToHashSet();
            var outs = new List<Fare>();
            var backs = new List<Fare>();
            foreach (var a in city)
                foreach (var (o, b) in await ryanair.Weekend(a.Iata, window)) { outs.Add(o); backs.Add(b); }
            var pending = 0;
            var months = new[] { window.Friday, window.Monday }.Select(d => new DateOnly(d.Year, d.Month, 1)).Distinct().ToList();
            foreach (var r in (await wizz.Routes()).Where(r => codes.Contains(r.From) && (r.Since is null || r.Since <= window.Monday)))
                foreach (var m in months)
                {
                    var fares = await wizz.Cached(r.From, r.To, m);
                    if (fares is null) { if (queue.Enqueue("W6", r.From, r.To, m)) pending++; continue; }
                    outs.AddRange(fares.Where(f => codes.Contains(f.From) && (f.Day == window.Friday || f.Day == window.Saturday) && f.Day >= today));
                    backs.AddRange(fares.Where(f => codes.Contains(f.To) && (f.Day == window.Sunday || f.Day == window.Monday)));
                }
            var r8 = await rates.Get();
            var trips = Weekend.Combine(outs, backs, code, f => Money.Pln(f.Price, f.Currency, r8), minHours ?? 6);
            var keys = trips.Select(t => Metro.Key(t.Back.From)).Append(Metro.Key(code)).ToList();
            var map = await Mapper(book, rates, log, keys, window.Friday, window.Monday);
            var dtos = trips.Select(t => new TripDto(map.Fare(t.Out), map.Fare(t.Back), t.TotalPln, t.HoursThere,
                t.Out.Airline == t.Back.Airline && t.Back.From == t.Out.To && t.Back.To == t.Out.From
                    && (Airlines.IsRyanair(t.Out.Airline) || Airlines.IsWizz(t.Out.Airline))
                    ? Airlines.BookingLink(t.Out.Airline, t.Out.From, t.Out.To, t.Out.Day, t.Back.Day) : "")).ToList();
            return Results.Ok(new WeekendResult(new WeekendDto(window.Friday, window.Saturday, window.Sunday, window.Monday),
                city.Select(Dto).ToList(), dtos, pending, notes.All));
        });
    }

    static async Task<List<Fare>> SafeWizzMonth(Wizz wizz, Notes notes, string from, string to, DateOnly month)
    {
        try { return await wizz.Month(from, to, month); }
        catch (Exception) { notes.Add("Wizz Air is not responding – showing Ryanair only."); return []; }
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
                Airlines.BookingLink(f.Airline, f.From, f.To, f.Day), f.Source.ToString(), f.FetchedAt.UtcDateTime);
        }
    }
}
