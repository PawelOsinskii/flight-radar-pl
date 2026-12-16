using System.Globalization;
using Domain;

namespace Api;

public record TeamDto(string Id, string Name, string Country, string League, string? Venue, string? City, double Lat, double Lon);

/// <param name="KickoffLocal">Kickoff in the stadium's local time; KickoffKnown false – only the day is set yet.</param>
public record FixtureDto(string Competition, DateTime KickoffUtc, DateTime KickoffLocal, bool KickoffKnown, string Home, string Away,
    string Venue, TeamDto? HomeTeam, TeamDto? AwayTeam);

/// <param name="LandBy">The latest landing (the airport's local time) to make the kickoff; LeaveFrom – the earliest flight home.</param>
public record NearDto(AirportDto Airport, double Km, int MarginMinutes, DateTime LandBy, DateTime LeaveFrom, string Directions);

public record JourneyDto(IReadOnlyList<FareDto> Legs, AirportDto Near, double Km, decimal Pln, bool Direct);
public record MatchTripDto(JourneyDto Out, JourneyDto Back, decimal TotalPln, StayDto? Stay);
public record StayDto(DateOnly CheckIn, DateOnly CheckOut, int Nights, string City, bool ByTheAirport, bool EarlyFlight, string Booking, string Map);
public record PartnerLinks(string? Booking);

public record MatchResult(DateTime KickoffLocal, DateTime KickoffUtc, IReadOnlyList<AirportDto> Home, IReadOnlyList<AirportDto> ReturnTo, bool SameCity,
    IReadOnlyList<NearDto> Near,
    IReadOnlyList<JourneyDto> There, IReadOnlyList<JourneyDto> Back, IReadOnlyList<MatchTripDto> Trips, StraightDto? Straight, bool OneWay, bool Changes, int Pending,
    IReadOnlyList<string> Notes);

public record StraightDto(JourneyDto Out, JourneyDto? Back, bool BackStraight, decimal TotalPln, StayDto? Stay);

public record TransitDto(int Minutes, int Changes, IReadOnlyList<string> Lines, DateTime DepartLocal, DateTime ArriveLocal, bool Typical);

public static partial class Endpoints
{
    static TeamDto Dto(Team t) => new(t.Id, t.Name, t.Country, t.League, t.Venue, t.City, t.Lat, t.Lon);

    static FixtureDto Dto(Fixture f)
    {
        var country = f.HomeTeam?.Country ?? f.AwayTeam?.Country ?? "PL";
        return new(f.Competition, f.KickoffUtc, Zones.ToLocal(f.KickoffUtc, country), f.KickoffKnown, f.Home, f.Away, f.Venue,
            f.HomeTeam is { } h ? Dto(h) : null, f.AwayTeam is { } a ? Dto(a) : null);
    }

    /// <summary>Radius choices for airports near the stadium.</summary>
    static readonly double[] Radii = [100, 250, 500];

    public static void MapMatchEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/match");

        api.MapGet("/teams", (TeamBook teams) =>
            teams.All.OrderBy(t => t.Country).ThenBy(t => t.Name, StringComparer.Create(CultureInfo.InvariantCulture, true)).Select(Dto));

        api.MapGet("/fixtures", async (string? team, TeamBook teams, Football football, Notes notes) =>
        {
            if (teams.Find(team) is not { } t) return Error("Pick a team.");
            var list = await football.ForTeam(t);
            return Results.Ok(new { fixtures = list.Select(Dto).ToList(), notes = notes.All });
        });

        api.MapGet("/flights", async (double? lat, double? lon, string? country, string? kickoff, string? from, string? fromCity, bool? fromOnly, double? fromKm,
            string? to, string? toCity, bool? toOnly, double? toKm, double? radius,
            string? changes, int? before, int? after, bool? oneWay, int? travellers, PartnerLinks partners, AirportBook book, Ryanair ryanair, Wizz wizz, Travelpayouts tp, FetchQueue queue, PriceLog log, Rates rates,
            Notes notes, TimeProvider clock) =>
        {
            if (lat is null || lon is null || string.IsNullOrWhiteSpace(country)) return Error("Pick the stadium.");
            if (!DateTime.TryParseExact(kickoff, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
                return Error("Give the match day and kickoff time.");
            var today = Today(clock);
            var day = DateOnly.FromDateTime(local);
            if (day < today) return Error("That match has been played.");
            if (day > today.AddDays(364)) return Error("Airlines sell flights about a year ahead – pick a match within a year.");
            var r = radius is { } rr && Radii.Contains(rr) ? rr : 250;
            var m = new MatchPlace(lat.Value, lon.Value, country, Zones.ToUtc(local, country));

            // where you fly from and where you fly back to: a whole country, or a city / one airport, optionally with the airports around it
            (List<Airport>? List, IResult? Error) Side(string? cc, string? city, bool? only, double? km)
            {
                if (city is { Length: > 0 })
                {
                    if (City(book, city, only) is not { } c) return (null, Error($"Unknown airport {city}."));
                    return (MatchTravel.Around(book, c, Math.Clamp(km ?? 0, 0, 500)), null);
                }
                var code = (cc ?? "PL").ToUpperInvariant();
                var list = book.Listed.Where(a => a.Country == code).ToList();
                return list.Count == 0 ? (null, Error("No airports with Ryanair or Wizz Air flights in that country.")) : (list, null);
            }
            var (home, homeError) = Side(from, fromCity, fromOnly, fromKm);
            if (home is null) return homeError!;
            var one = oneWay == true;
            var sameCity = one || (string.IsNullOrEmpty(to) && string.IsNullOrEmpty(toCity));
            var (ret, retError) = one ? ([], null) : sameCity ? (home, null) : Side(to, toCity, toOnly, toKm);
            if (ret is null) return retError!;
            var homeSet = home.Select(a => a.Iata).ToHashSet();
            var retSet = ret.Select(a => a.Iata).ToHashSet();
            var ends = home.Concat(ret).DistinctBy(a => a.Iata).ToList();
            var endSet = ends.Select(a => a.Iata).ToHashSet();
            var near = MatchTravel.NearStadium(book, m.Lat, m.Lon, r).Where(x => !endSet.Contains(x.Airport.Iata)).ToList();
            var nearMap = near.ToDictionary(x => x.Airport.Iata);
            var days = MatchTravel.Days(m).Where(d => d >= today).ToList();
            var months = days.Select(d => new DateOnly(d.Year, d.Month, 1)).Distinct().ToList();

            var pending = 0;
            var wizzRoutes = await wizz.Routes();
            // Ryanair and Wizz Air month calendars of a route: from the cache, or queued for the background (the page asks again)
            async Task<List<Fare>> Route(string airline, string a, string b)
            {
                var got = new List<Fare>();
                foreach (var mo in months)
                    if (airline == "FR")
                    {
                        if (await ryanair.HasMonth(a, b, mo)) got.AddRange(await ryanair.Month(a, b, mo));
                        else if (queue.Enqueue("FR", a, b, mo)) pending++;
                    }
                    else if (await wizz.Cached(a, b, mo) is { } w) got.AddRange(w);
                    else if (queue.Enqueue("W6", a, b, mo)) pending++;
                return got;
            }
            var frFrom = new Dictionary<string, List<RouteLink>>();
            async Task<List<RouteLink>> FrRoutes(string a) => frFrom.TryGetValue(a, out var l) ? l : frFrom[a] = await ryanair.Routes(a);

            // direct flights: from home there, and back to where you return
            var fares = new List<Fare>();
            foreach (var h in ends)
                foreach (var link in (await FrRoutes(h.Iata)).Where(x => nearMap.ContainsKey(x.To)))
                {
                    if (homeSet.Contains(h.Iata)) fares.AddRange(await Route("FR", h.Iata, link.To));
                    if (retSet.Contains(h.Iata)) fares.AddRange(await Route("FR", link.To, h.Iata));
                }
            foreach (var w in wizzRoutes.Where(x => endSet.Contains(x.From) && nearMap.ContainsKey(x.To)))
                fares.AddRange(await Route("W6", w.From, w.To));   // Wizz Air months come both ways at once
            if (tp.Enabled)
            {
                var outDays = days.Where(d => d <= day).ToList();
                var backDays = days.Where(d => d >= day).ToList();
                foreach (var key in home.Select(a => Metro.Key(a.Iata)).Distinct())
                    foreach (var d in outDays)
                        fares.AddRange(WithoutLiveDuplicates((await tp.Day(key, d)).Where(f => nearMap.ContainsKey(f.To) && Known(book, f)), fares));
                foreach (var key in near.Select(x => Metro.Key(x.Airport.Iata)).Distinct())
                    foreach (var d in backDays)
                        fares.AddRange(WithoutLiveDuplicates((await tp.Day(key, d)).Where(f => retSet.Contains(f.To) && Known(book, f)), fares));
            }
            fares = fares.Where(f => f.Day >= today).DistinctBy(f => (f.Airline, f.From, f.To, f.Departure)).ToList();

            var r8 = await rates.Get();
            decimal? Pln(Fare f) => Money.Pln(f.Price, f.Currency, r8);
            var leave = before ?? MatchTravel.DaysBefore;
            var there = MatchTravel.There(m, fares, homeSet, nearMap, book, Pln, daysBefore: leave);
            var stay = after ?? MatchTravel.DaysAfter;
            var back = MatchTravel.Back(m, fares, retSet, nearMap, book, Pln, daysAfter: stay);

            // one change on separate tickets (Ryanair / Wizz Air): asked for, or nothing direct when everything has arrived
            var withChanges = changes == "yes" || (changes != "no" && pending == 0 && (there.Count == 0 || (!one && back.Count == 0)));
            if (withChanges && near.Count > 0)
            {
                var fromHome = new List<RouteLink>();
                foreach (var h in ends) fromHome.AddRange(await FrRoutes(h.Iata));
                fromHome.AddRange(wizzRoutes.Where(x => endSet.Contains(x.From)));
                var toNear = new List<RouteLink>();
                foreach (var n in near.Take(6)) toNear.AddRange((await FrRoutes(n.Airport.Iata)).Select(x => x with { From = x.To, To = x.From }));
                toNear.AddRange(wizzRoutes.Where(x => nearMap.ContainsKey(x.To)));
                var hubs = MatchTravel.Hubs(fromHome, toNear, book, endSet, nearMap);
                var firsts = new List<Fare>();
                var seconds = new List<Fare>();
                foreach (var hub in hubs)
                {
                    foreach (var l in fromHome.Where(x => x.To == hub).DistinctBy(x => (x.Airline, x.From)))
                    {
                        var a = Airlines.IsWizz(l.Airline) ? "W6" : "FR";
                        firsts.AddRange(await Route(a, l.From, hub));
                        if (a == "FR") firsts.AddRange(await Route(a, hub, l.From));
                    }
                    foreach (var l in toNear.Where(x => x.From == hub).DistinctBy(x => (x.Airline, x.To)))
                    {
                        var a = Airlines.IsWizz(l.Airline) ? "W6" : "FR";
                        seconds.AddRange(await Route(a, hub, l.To));
                        if (a == "FR") seconds.AddRange(await Route(a, l.To, hub));
                    }
                }
                firsts = firsts.Where(f => f.Day >= today).ToList();
                seconds = seconds.Where(f => f.Day >= today).ToList();
                there = MatchTravel.There(m, fares, homeSet, nearMap, book, Pln,
                    firsts.Where(f => homeSet.Contains(f.From)), seconds.Where(f => nearMap.ContainsKey(f.To)), leave);
                back = MatchTravel.Back(m, fares, retSet, nearMap, book, Pln,
                    seconds.Where(f => nearMap.ContainsKey(f.From)), firsts.Where(f => retSet.Contains(f.To)), stay);
                if (hubs.Count == 0) notes.Add("No connection with one change on Ryanair or Wizz Air either – try a bigger radius or another home airport.");
            }
            if (near.Count == 0) notes.Add($"No airport with airline flights within {r:0} km of the stadium – try a bigger radius.");

            var map = await Mapper(book, rates, log, ends.Select(a => Metro.Key(a.Iata)).Concat(near.Select(x => Metro.Key(x.Airport.Iata))),
                days.Count > 0 ? days[0] : day, days.Count > 0 ? days[^1] : day);
            JourneyDto J(Journey j) => new(j.Legs.Select(map.Fare).ToList(), Dto(j.Near), Math.Round(j.Km), j.Pln, j.Direct);
            var nearDtos = near.Select(x => new NearDto(Dto(x.Airport), Math.Round(x.Km), (int)MatchTravel.Margin(x.Km).TotalMinutes,
                Zones.ToLocal(MatchTravel.LandBy(m, x.Km), x.Airport.Country), Zones.ToLocal(MatchTravel.LeaveFrom(m, x.Km), x.Airport.Country),
                MatchTravel.DirectionsLink(x.Airport, m.Lat, m.Lon))).ToList();
            var trips = one ? [] : MatchTravel.Trips(there, back, sameCity);
            var straight = MatchTravel.Straight(there, back, near, sameCity);
            var stadiumCity = near.Count > 0 ? near.MinBy(x => x.Km).Airport.City : null;
            var people = Math.Clamp(travellers ?? 1, 1, 9);
            StayDto? StayOf(Journey o, Journey? b) =>
                stadiumCity is null || Stay.For(o, b, m, stadiumCity) is not { } s ? null
                    : new(s.CheckIn, s.CheckOut, s.Nights, s.City, s.ByTheAirport, s.EarlyFlight,
                        Stay.Partner(Stay.BookingLink(s, people), partners.Booking), Stay.MapLink(s));
            var straightDto = straight is null ? null
                : one ? new StraightDto(J(straight.Out), null, false, straight.Out.Pln, StayOf(straight.Out, null))
                : new StraightDto(J(straight.Out), straight.Back is null ? null : J(straight.Back), straight.BackStraight, straight.TotalPln,
                    straight.Back is null ? null : StayOf(straight.Out, straight.Back));
            return Results.Ok(new MatchResult(local, m.KickoffUtc, home.Select(Dto).ToList(), ret.Select(Dto).ToList(), sameCity, nearDtos,
                there.Take(40).Select(J).ToList(), back.Take(40).Select(J).ToList(),
                trips.Take(15).Select(t => new MatchTripDto(J(t.Out), J(t.Back), t.TotalPln, StayOf(t.Out, t.Back))).ToList(), straightDto, one, withChanges, pending, notes.All));
        });

        api.MapGet("/transit", async (string? airport, double? lat, double? lon, string? kickoff, string? country, AirportBook book, TransitPlanner transit) =>
        {
            if (book.Find(airport) is not { } a || lat is null || lon is null || string.IsNullOrWhiteSpace(country)) return Error("Pick the airport and the stadium.");
            if (!DateTime.TryParseExact(kickoff, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
                return Error("Give the kickoff time.");
            // be at the stadium an hour before kickoff
            var (best, typical) = await transit.Plan(a, lat.Value, lon.Value, Zones.ToUtc(local, country).AddHours(-1));
            return best is null ? Results.NoContent()
                : Results.Ok(new TransitDto(best.Minutes, best.Changes, best.Lines,
                    Zones.ToLocal(best.DepartUtc, a.Country), Zones.ToLocal(best.ArriveUtc, country), typical));
        });
    }
}
