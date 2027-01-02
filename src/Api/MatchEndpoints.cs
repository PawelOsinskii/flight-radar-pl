using System.Globalization;
using Domain;

namespace Api;

public record TeamDto(string Id, string Name, string Country, string League, string? Venue, string? City, double Lat, double Lon, string? Site = null);

/// <param name="KickoffLocal">Kickoff in the stadium's local time; KickoffKnown false – only the day is set yet.</param>
public record FixtureDto(string Competition, DateTime KickoffUtc, DateTime KickoffLocal, bool KickoffKnown, string Home, string Away,
    string Venue, TeamDto? HomeTeam, TeamDto? AwayTeam, decimal? FromPln = null, string? FromCity = null, DateTime? CheckedAtUtc = null);

/// <summary>A city to leave from (or to come back to, when only the way home is asked for) and its cheapest price – there and back unless one way.</summary>
public record CityPriceDto(string Key, string City, decimal Pln);

/// <param name="LandBy">The latest landing (the airport's local time) to make the kickoff; LeaveFrom – the earliest flight home.</param>
public record NearDto(AirportDto Airport, double Km, int MarginMinutes, DateTime LandBy, DateTime LeaveFrom, string Directions, string? Link = null);

public record JourneyDto(IReadOnlyList<FareDto> Legs, AirportDto Near, double Km, decimal Pln, bool Direct);
public record MatchTripDto(JourneyDto Out, JourneyDto Back, decimal TotalPln, StayDto? Stay);
public record StayDto(DateOnly CheckIn, DateOnly CheckOut, int Nights, string City, bool ByTheAirport, bool EarlyFlight, string Booking, string Map, StayDto? Last = null);
public record PartnerLinks(string? Booking);

public record MatchResult(DateTime KickoffLocal, DateTime KickoffUtc, IReadOnlyList<AirportDto> Home, IReadOnlyList<AirportDto> ReturnTo, bool SameCity,
    IReadOnlyList<NearDto> Near,
    IReadOnlyList<JourneyDto> There, IReadOnlyList<JourneyDto> Back, IReadOnlyList<MatchTripDto> Trips, IReadOnlyList<StraightDto> Straights, bool OneWay, bool Changes, int Pending,
    IReadOnlyList<string> Notes, bool BackOnly = false, IReadOnlyList<CityPriceDto>? Cities = null);

public record StraightDto(JourneyDto Out, JourneyDto? Back, bool BackStraight, decimal TotalPln, StayDto? Stay);

public record TransitDto(int Minutes, int Changes, IReadOnlyList<string> Lines, DateTime DepartLocal, DateTime ArriveLocal, bool Typical);

public static partial class Endpoints
{
    static TeamDto Dto(Team t) => new(t.Id, PlaceNames.Club(Lang.T(t.Name, t.NamePl ?? t.Name)), t.Country, t.League, t.Venue, PlaceNames.City(t, Lang.Pl), t.Lat, t.Lon, t.Site);

    static FixtureDto Dto(Fixture f)
    {
        var country = f.HomeTeam?.Country ?? f.AwayTeam?.Country ?? "PL";
        return new(f.Competition, f.KickoffUtc, Zones.ToLocal(f.KickoffUtc, country), f.KickoffKnown, Name(f.HomeTeam, f.Home), Name(f.AwayTeam, f.Away), f.Venue,
            f.HomeTeam is { } h ? Dto(h) : null, f.AwayTeam is { } a ? Dto(a) : null);

        // the same name as in the list of clubs, not the feed's own ("Internazionale", "Nott'm Forest")
        static string Name(Team? t, string feed) => t is null ? feed : Dto(t).Name;
    }

    /// <summary>The cheapest two-day trip to a match found lately; no price – looked up and there is none.</summary>
    internal record HotPrice(decimal? Pln, string? Iata);
    static readonly TimeSpan HotKeep = TimeSpan.FromHours(24);
    internal static string TripKey(string from, Team t, DateTime kickoffUtc) => HotKey(from, t.Lat, t.Lon, kickoffUtc).Replace("hot:", "trip:");
    static string HotKey(string from, double lat, double lon, DateTime kickoffUtc) =>
        string.Create(CultureInfo.InvariantCulture, $"hot:{from}:{lat:F3}:{lon:F3}:{kickoffUtc:yyyyMMddHHmm}");

    /// <summary>Radius choices for airports near the stadium.</summary>
    static readonly double[] Radii = [100, 250, 500];

    public static void MapMatchEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/match").RequireRateLimiting("api");

        api.MapGet("/teams", (TeamBook teams) =>
            teams.All.OrderBy(t => t.Country).ThenBy(t => Lang.T(t.Name, t.NamePl ?? t.Name), StringComparer.Create(CultureInfo.InvariantCulture, true)).Select(Dto));

        api.MapGet("/fixtures", async (string? team, TeamBook teams, Football football, Notes notes) =>
        {
            if (teams.Find(team) is not { } t) return Error(Lang.T("Pick a team.", "Wybierz drużynę."));
            var list = await football.ForTeam(t);
            return Results.Ok(new { fixtures = list.Select(Dto).ToList(), notes = notes.All });
        });

        // a few big matches of the next weeks, for a visitor who has not picked a club
        api.MapGet("/hot", async (string? from, Football football, TimeProvider clock, CacheStore cache, AirportBook book) =>
        {
            var all = (await football.Upcoming()).ToList();
            var land = (from ?? "PL").ToUpperInvariant();
            var picked = new List<FixtureDto>();
            for (var round = 0; round < 5; round++)
            {
                picked.Clear();
                var none = new List<Fixture>();   // looked up today and no two-day trip: another match takes its place
                foreach (var f in HotMatches.Pick(all, clock.GetUtcNow().UtcDateTime, from))
                {
                    var hit = await cache.Peek(HotKey(land, f.HomeTeam!.Lat, f.HomeTeam.Lon, f.KickoffUtc), HotKeep);
                    var price = hit is null ? null : System.Text.Json.JsonSerializer.Deserialize<HotPrice>(hit.Body);
                    if (price is { Pln: null }) none.Add(f);
                    picked.Add(price?.Pln is { } pln ? Dto(f) with { FromPln = pln, FromCity = book.Find(price.Iata) is { } a ? Dto(a).City : price.Iata, CheckedAtUtc = hit!.FetchedAtUtc } : Dto(f));
                }
                if (none.Count == 0) break;
                all = all.Except(none).ToList();
            }
            return Results.Ok(picked);
        });

        // for the nightly job: the next home matches of the clubs with a page whose price from this country has not been looked up today
        api.MapGet("/clubs", async (string? from, TeamBook teams, Football football, TimeProvider clock, CacheStore cache) =>
        {
            var land = (from ?? "PL").ToUpperInvariant();
            var list = ClubPages.ToPrice(teams, await football.Upcoming(), land, clock.GetUtcNow().UtcDateTime);
            var known = await cache.PeekMany(list.Select(x => TripKey(land, x.Team, x.Match.KickoffUtc)).ToList(), TimeSpan.FromHours(18));
            return Results.Ok(list.Where(x => !known.ContainsKey(TripKey(land, x.Team, x.Match.KickoffUtc))).Select(x => Dto(x.Match)));
        });

        api.MapGet("/flights", async (double? lat, double? lon, string? country, string? kickoff, string? from, string? fromCity, bool? fromOnly, double? fromKm,
            string? to, string? toCity, bool? toOnly, double? toKm, double? radius,
            string? changes, int? before, int? after, int? afterFrom, bool? oneWay, bool? backOnly, int? travellers, PartnerLinks partners, CacheStore cache, AirportBook book, Ryanair ryanair, Wizz wizz, Travelpayouts tp, FetchQueue queue, PriceLog log, Rates rates,
            Notes notes, TimeProvider clock) =>
        {
            if (lat is null || lon is null || string.IsNullOrWhiteSpace(country)) return Error(Lang.T("Pick the stadium.", "Wybierz stadion."));
            if (!DateTime.TryParseExact(kickoff, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
                return Error(Lang.T("Give the match day and kickoff time.", "Podaj dzień i godzinę meczu."));
            var today = Today(clock);
            var day = DateOnly.FromDateTime(local);
            if (day < today) return Error(Lang.T("That match has been played.", "Ten mecz już się odbył."));
            if (day > today.AddDays(364)) return Error(Lang.T("Airlines sell flights about a year ahead – pick a match within a year.", "Linie sprzedają loty około roku naprzód – wybierz mecz w ciągu roku."));
            var r = radius is { } rr && Radii.Contains(rr) ? rr : 250;
            var m = new MatchPlace(lat.Value, lon.Value, country, Zones.ToUtc(local, country));

            // where you fly from and where you fly back to: a whole country, or a city / one airport, optionally with the airports around it
            (List<Airport>? List, IResult? Error) Side(string? cc, string? city, bool? only, double? km)
            {
                if (city is { Length: > 0 })
                {
                    if (City(book, city, only) is not { } c) return (null, Error(Lang.T($"Unknown airport {city}.", $"Nieznane lotnisko {city}.")));
                    return (MatchTravel.Around(book, c, Math.Clamp(km ?? 0, 0, 500)), null);
                }
                var code = (cc ?? "PL").ToUpperInvariant();
                var list = book.Listed.Where(a => a.Country == code).ToList();
                return list.Count == 0 ? (null, Error(Lang.T("No airports with Ryanair or Wizz Air flights in that country.", "W tym kraju nie ma lotnisk z lotami Ryanair ani Wizz Air."))) : (list, null);
            }
            var (home, homeError) = Side(from, fromCity, fromOnly, fromKm);
            if (home is null) return homeError!;
            var one = oneWay == true;
            // only the way home: from the stadium to the places picked as "from" (a match reached some other way)
            var homeward = !one && backOnly == true;
            var sameCity = one || homeward || (string.IsNullOrEmpty(to) && string.IsNullOrEmpty(toCity));
            var (ret, retError) = one ? ([], null) : sameCity ? (home, null) : Side(to, toCity, toOnly, toKm);
            if (ret is null) return retError!;
            var homeSet = home.Select(a => a.Iata).ToHashSet();
            var retSet = ret.Select(a => a.Iata).ToHashSet();
            var ends = home.Concat(ret).DistinctBy(a => a.Iata).ToList();
            var endSet = ends.Select(a => a.Iata).ToHashSet();
            var near = MatchTravel.NearStadium(book, m.Lat, m.Lon, r, anyLarge: tp.Enabled).Where(x => !endSet.Contains(x.Airport.Iata)).ToList();
            var nearMap = near.ToDictionary(x => x.Airport.Iata);
            var stay = Math.Clamp(after ?? MatchTravel.DaysAfter, 0, MatchTravel.MostDaysAfter);
            var stayFrom = Math.Clamp(afterFrom ?? 0, 0, stay);
            var days = MatchTravel.Days(m, one ? 0 : stay).Where(d => !homeward || d >= day).Where(d => d >= today).ToList();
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
                        // prices a few hours old are shown at once (with their age) while the new ones are on the way
                        var (fr, due) = await ryanair.SavedMonth(a, b, mo);
                        if (fr is not null) got.AddRange(fr);
                        if (due && queue.Enqueue("FR", a, b, mo, pending)) pending++;
                    }
                    else
                    {
                        var (w, due) = await wizz.SavedMonth(a, b, mo);
                        if (w is not null) got.AddRange(w);
                        if (due && queue.Enqueue("W6", a, b, mo, pending)) pending++;
                    }
                return got;
            }
            var frFrom = new Dictionary<string, List<RouteLink>>();
            // lists of routes not saved yet are asked in the background too: a whole country has a dozen airports
            async Task<List<RouteLink>> FrRoutes(string a)
            {
                if (frFrom.TryGetValue(a, out var l)) return l;
                (l, var due) = await ryanair.SavedRoutes(a);
                // a list from the last days is good enough: the new one is for the next search
                if (due && queue.EnqueueRoutes("FR", a, l is null ? pending : 1000) && l is null) pending++;
                return frFrom[a] = l ?? [];
            }

            // direct flights: from home there, and back to where you return
            // (the airports nearest the stadium are asked first: what most people want shows up first)
            var fares = new List<Fare>();
            var frLinks = new List<(string Home, string Near)>();
            foreach (var h in ends) frLinks.AddRange((await FrRoutes(h.Iata)).Where(x => nearMap.ContainsKey(x.To)).Select(x => (h.Iata, x.To)));
            foreach (var (h, ground) in frLinks.OrderBy(x => nearMap[x.Near].Km))
            {
                if (homeSet.Contains(h) && !homeward) fares.AddRange(await Route("FR", h, ground));
                if (retSet.Contains(h)) fares.AddRange(await Route("FR", ground, h));
            }
            foreach (var w in wizzRoutes.Where(x => endSet.Contains(x.From) && nearMap.ContainsKey(x.To)).OrderBy(x => nearMap[x.To].Km))
                fares.AddRange(await Route("W6", w.From, w.To));   // Wizz Air months come both ways at once
            // other airlines (LOT, Lufthansa, Air Serbia…) from Aviasales: the routes seen from each home city, then a price per day
            // for each such route to an airport near the stadium (one request per route and month, kept 6 hours)
            var legMonths = days.Prepend(days.Count > 0 ? days[0].AddDays(-1) : day).Where(d => d >= today)
                .Select(d => new DateOnly(d.Year, d.Month, 1)).Distinct().ToList();
            var tpRoutes = new Dictionary<(string, string), List<Fare>>();
            async Task<List<Fare>> TpRoute(string a, string b)
            {
                var k = (Metro.Key(a), Metro.Key(b));
                if (tpRoutes.TryGetValue(k, out var l)) return l;
                l = [];
                // not saved yet – asked in the background (with a change there can be a hundred of them) and the page asks again
                foreach (var mo in legMonths)
                {
                    var (saved, due) = await tp.SavedMonth(k.Item1, k.Item2, mo);
                    if (saved is not null) l.AddRange(saved.Where(f => Known(book, f)));
                    if (due && queue.Enqueue(FetchQueue.Others, k.Item1, k.Item2, mo, pending)) pending++;
                }
                return tpRoutes[k] = l;
            }
            var tpFrom = new Dictionary<string, List<RouteLink>>();
            async Task<List<RouteLink>> TpLinks(string iata)
            {
                var key = Metro.Key(iata);
                if (tpFrom.TryGetValue(key, out var l)) return l;
                (l, var due) = await tp.SavedRoutes(key, iata);
                if (due && queue.EnqueueRoutes(FetchQueue.Others, key, l is null ? pending : 1000) && l is null) pending++;
                return tpFrom[key] = (l ?? []).Where(x => !Airlines.IsRyanair(x.Airline)).ToList();
            }
            var nearKeys = near.Select(x => Metro.Key(x.Airport.Iata)).ToHashSet();
            if (tp.Enabled)
                foreach (var g in ends.GroupBy(a => Metro.Key(a.Iata)))
                    foreach (var nk in (await TpLinks(g.First().Iata)).Select(x => Metro.Key(x.To)).Where(nearKeys.Contains).Distinct())
                    {
                        if (!homeward) fares.AddRange(WithoutLiveDuplicates((await TpRoute(g.Key, nk)).Where(f => homeSet.Contains(f.From) && nearMap.ContainsKey(f.To)), fares));
                        if (!one) fares.AddRange(WithoutLiveDuplicates((await TpRoute(nk, g.Key)).Where(f => nearMap.ContainsKey(f.From) && retSet.Contains(f.To)), fares));
                    }
            var now = clock.GetLocalNow().DateTime;
            fares = fares.StillAhead(now).DistinctBy(f => (f.Airline, f.From, f.To, f.Departure)).ToList();

            var r8 = await rates.Get();
            // whole złoty from the start: the total is then the sum of the prices shown
            decimal? Pln(Fare f) => Money.Pln(f.Price, f.Currency, r8) is { } p ? Math.Round(p, MidpointRounding.AwayFromZero) : null;
            var leave = before ?? MatchTravel.DaysBefore;
            var there = homeward ? [] : MatchTravel.There(m, fares, homeSet, nearMap, book, Pln, daysBefore: leave);
            var back = MatchTravel.Back(m, fares, retSet, nearMap, book, Pln, daysAfter: stay, daysFrom: stayFrom);

            // one change on separate tickets (Ryanair / Wizz Air): asked for, or nothing direct when everything has arrived
            var withChanges = changes == "yes" || (changes != "no" && pending == 0 && ((!homeward && there.Count == 0) || (!one && back.Count == 0)));
            if (withChanges && near.Count > 0)
            {
                var fromHome = new List<RouteLink>();
                foreach (var h in ends) fromHome.AddRange(await FrRoutes(h.Iata));
                fromHome.AddRange(wizzRoutes.Where(x => endSet.Contains(x.From)));
                var toNear = new List<RouteLink>();
                foreach (var n in near.Take(6)) toNear.AddRange((await FrRoutes(n.Airport.Iata)).Select(x => x with { From = x.To, To = x.From }));
                toNear.AddRange(wizzRoutes.Where(x => nearMap.ContainsKey(x.To)));
                // other airlines (LOT, Lufthansa, Turkish…): direct routes seen on Aviasales from the home cities and the airports near the stadium
                if (tp.Enabled)
                {
                    foreach (var g in ends.GroupBy(a => Metro.Key(a.Iata))) fromHome.AddRange(await TpLinks(g.First().Iata));
                    foreach (var n in near.Take(6))
                        toNear.AddRange((await TpLinks(n.Airport.Iata)).Select(x => x with { From = x.To, To = n.Airport.Iata }));
                }
                var hubs = MatchTravel.Hubs(fromHome, toNear, book, endSet, nearMap, limit: tp.Enabled ? 12 : 10);
                var firsts = new List<Fare>();
                var seconds = new List<Fare>();
                foreach (var hub in hubs)
                {
                    foreach (var l in fromHome.Where(x => x.To == hub && (Airlines.IsRyanair(x.Airline) || Airlines.IsWizz(x.Airline))).DistinctBy(x => (x.Airline, x.From)))
                    {
                        var a = Airlines.IsWizz(l.Airline) ? "W6" : "FR";
                        if (!homeward || a == "W6") firsts.AddRange(await Route(a, l.From, hub));   // Wizz Air months come both ways at once
                        if (a == "FR") firsts.AddRange(await Route(a, hub, l.From));
                    }
                    foreach (var l in toNear.Where(x => x.From == hub && (Airlines.IsRyanair(x.Airline) || Airlines.IsWizz(x.Airline))).DistinctBy(x => (x.Airline, x.To)))
                    {
                        var a = Airlines.IsWizz(l.Airline) ? "W6" : "FR";
                        if (!homeward || a == "W6") seconds.AddRange(await Route(a, hub, l.To));
                        if (a == "FR") seconds.AddRange(await Route(a, l.To, hub));
                    }
                }
                // the other airlines' legs: a price per day for each route they fly to and from the hub (Aviasales),
                // only for the hubs those airlines connect – at most 5, so the first search stays quick
                static bool Other(string a) => !Airlines.IsRyanair(a) && !Airlines.IsWizz(a);
                foreach (var hub in hubs.Where(h => fromHome.Any(x => x.To == h && Other(x.Airline)) || toNear.Any(x => x.From == h && Other(x.Airline))).Take(5))
                {
                    foreach (var hk in fromHome.Where(x => x.To == hub && !Airlines.IsRyanair(x.Airline)).Select(x => Metro.Key(x.From)).Distinct())
                    {
                        if (!homeward) firsts.AddRange((await TpRoute(hk, hub)).Where(f => Metro.Key(f.To) == Metro.Key(hub) && homeSet.Contains(f.From)));
                        if (!one) firsts.AddRange((await TpRoute(hub, hk)).Where(f => Metro.Key(f.From) == Metro.Key(hub) && retSet.Contains(f.To)));
                    }
                    foreach (var nk in toNear.Where(x => x.From == hub && !Airlines.IsRyanair(x.Airline)).Select(x => Metro.Key(x.To)).Distinct())
                    {
                        if (!homeward) seconds.AddRange((await TpRoute(hub, nk)).Where(f => Metro.Key(f.From) == Metro.Key(hub) && nearMap.ContainsKey(f.To)));
                        if (!one) seconds.AddRange((await TpRoute(nk, hub)).Where(f => Metro.Key(f.To) == Metro.Key(hub) && nearMap.ContainsKey(f.From)));
                    }
                }
                firsts = firsts.StillAhead(now).DistinctBy(f => (f.Airline, f.From, f.To, f.Departure)).ToList();
                seconds = seconds.StillAhead(now).DistinctBy(f => (f.Airline, f.From, f.To, f.Departure)).ToList();
                if (!homeward) there = MatchTravel.There(m, fares, homeSet, nearMap, book, Pln,
                    firsts.Where(f => homeSet.Contains(f.From)), seconds.Where(f => nearMap.ContainsKey(f.To)), leave);
                back = MatchTravel.Back(m, fares, retSet, nearMap, book, Pln,
                    seconds.Where(f => nearMap.ContainsKey(f.From)), firsts.Where(f => retSet.Contains(f.To)), stay, stayFrom);
                if (hubs.Count == 0 && pending == 0) notes.Add(Lang.T("No connection with one change either – try a bigger radius or another home airport.", "Nie ma też połączeń z jedną przesiadką – zwiększ promień albo wybierz inne lotnisko wylotu."));
            }
            if (near.Count == 0) notes.Add(Lang.T($"No airport with airline flights within {r:0} km of the stadium – try a bigger radius.", $"W promieniu {r:0} km od stadionu nie ma lotniska z lotami – zwiększ promień."));

            var map = await Mapper(book, rates, log, ends.Select(a => Metro.Key(a.Iata)).Concat(near.Select(x => Metro.Key(x.Airport.Iata))),
                days.Count > 0 ? days[0] : day, days.Count > 0 ? days[^1] : day);
            JourneyDto J(Journey j) => new(j.Legs.Select(map.Fare).ToList(), Dto(j.Near), Math.Round(j.Km), j.Pln, j.Direct);
            var nearDtos = near.Select(x => new NearDto(Dto(x.Airport), Math.Round(x.Km), (int)MatchTravel.Margin(x.Km).TotalMinutes,
                Zones.ToLocal(MatchTravel.LandBy(m, x.Km), x.Airport.Country), Zones.ToLocal(MatchTravel.LeaveFrom(m, x.Km), x.Airport.Country),
                MatchTravel.DirectionsLink(x.Airport, m.Lat, m.Lon), AirportLinks.To(x.Airport.Iata, Lang.Pl))).ToList();
            var trips = one ? [] : MatchTravel.Trips(there, back, sameCity);
            var straights = MatchTravel.Straights(there, back, near, sameCity);
            var stadiumCity = near.Count > 0 ? near.MinBy(x => x.Km).Airport.City : null;
            var people = Math.Clamp(travellers ?? 1, 1, 9);
            StayDto? StayOf(Journey o, Journey? b) =>
                stadiumCity is null || Stay.For(o, b, m, stadiumCity) is not { } s ? null : Night(s);
            StayDto Night(StayPlan s) =>
                new(s.CheckIn, s.CheckOut, s.Nights, Lang.Pl ? (s.ByTheAirport ? book.All.FirstOrDefault(a => a.Name == s.City)?.NamePl : null) ?? PlaceNames.Pl(book.All.FirstOrDefault(a => a.City == s.City && a.CityPl != null)?.CityPl ?? s.City) : s.City, s.ByTheAirport, s.EarlyFlight,
                    Stay.Partner(Stay.BookingLink(s, people), partners.Booking), Stay.MapLink(s), s.Last is { } last ? Night(last) : null);
            StraightDto SDto(StraightTrip straight) =>
                one ? new StraightDto(J(straight.Out), null, false, straight.Out.Pln, StayOf(straight.Out, null))
                : new StraightDto(J(straight.Out), straight.Back is null ? null : J(straight.Back), straight.BackStraight, straight.TotalPln,
                    straight.Back is null ? null : StayOf(straight.Out, straight.Back));
            // the cheapest price from every city: what the whole trip costs, so the cities can be compared
            string City1(Airport a) => Dto(a).City;
            var cities = (one ? there.Select(j => (End: j.First.From, j.Pln)) : homeward ? back.Select(j => (End: j.Last.To, j.Pln)) : trips.Select(t => (End: t.Out.First.From, Pln: t.TotalPln)))
                .GroupBy(x => Metro.Key(x.End)).Select(g => (g.Key, Best: g.MinBy(x => x.Pln)))
                .Select(x => new CityPriceDto(x.Key, book.Find(x.Best.End) is { } a ? City1(a) : x.Key, x.Best.Pln)).OrderBy(x => x.Pln).ToList();
            // home again to a city nothing leaves from in time: such a flight back is no use
            var leaving = there.Select(j => Metro.Key(j.First.From)).ToHashSet();
            var useful = sameCity && !one && !homeward && there.Count > 0 ? back.Where(j => leaving.Contains(Metro.Key(j.Last.To))).ToList() : back;
            // the price on the cards of the hot matches: a two-day trip from a whole country
            if (pending == 0 && leave == 0 && stay == 1 && stayFrom == 0 && sameCity && !one && !homeward && string.IsNullOrEmpty(fromCity) && r == 250 && near.Count > 0)
            {
                var key = HotKey((from ?? "PL").ToUpperInvariant(), m.Lat, m.Lon, m.KickoffUtc);
                if (await cache.Peek(key, TimeSpan.FromHours(1)) is null)
                {
                    var best = trips.Count > 0 ? trips.MinBy(t => t.TotalPln) : null;
                    await cache.GetOrLoad(key, TimeSpan.Zero, () => Task.FromResult(System.Text.Json.JsonSerializer.Serialize(new HotPrice(best?.TotalPln, best?.Out.First.From))));
                }
            }
            // and the cheapest usual trip, for the pages of clubs; "none" is saved only after the whole usual search
            var usual = leave == MatchTravel.DaysBefore && stay == MatchTravel.DaysAfter;
            if (pending == 0 && sameCity && !one && !homeward && string.IsNullOrEmpty(fromCity) && r == 250 && stay <= 2 && stayFrom == 0 && (trips.Count > 0 || usual))
            {
                var key = HotKey((from ?? "PL").ToUpperInvariant(), m.Lat, m.Lon, m.KickoffUtc).Replace("hot:", "trip:");
                if (await cache.Peek(key, TimeSpan.FromHours(1)) is null)
                {
                    var best = trips.MinBy(t => t.TotalPln);
                    await cache.GetOrLoad(key, TimeSpan.Zero, () => Task.FromResult(System.Text.Json.JsonSerializer.Serialize(new HotPrice(best?.TotalPln, best?.Out.First.From))));
                }
            }
            var shown = trips.Take(60).Concat(trips.GroupBy(t => Metro.Key(t.Out.First.From)).SelectMany(g => g.Take(6))).Distinct().OrderBy(t => t.TotalPln).ToList();
            return Results.Ok(new MatchResult(local, m.KickoffUtc, home.Select(Dto).ToList(), ret.Select(Dto).ToList(), sameCity, nearDtos,
                MatchTravel.PerCity(there, j => j.First.From).Select(J).ToList(), MatchTravel.PerCity(useful, j => j.Last.To).Select(J).ToList(),
                shown.Select(t => new MatchTripDto(J(t.Out), J(t.Back), t.TotalPln, StayOf(t.Out, t.Back))).ToList(), straights.Select(SDto).ToList(), one, withChanges, pending, notes.All, homeward, cities));
        });

        api.MapGet("/transit", async (string? airport, double? lat, double? lon, string? kickoff, string? country, AirportBook book, TransitPlanner transit) =>
        {
            if (book.Find(airport) is not { } a || lat is null || lon is null || string.IsNullOrWhiteSpace(country)) return Error(Lang.T("Pick the airport and the stadium.", "Wybierz lotnisko i stadion."));
            if (!DateTime.TryParseExact(kickoff, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
                return Error(Lang.T("Give the kickoff time.", "Podaj godzinę rozpoczęcia."));
            // be at the stadium an hour before kickoff
            var (best, typical) = await transit.Plan(a, lat.Value, lon.Value, Zones.ToUtc(local, country).AddHours(-1));
            return best is null ? Results.NoContent()
                : Results.Ok(new TransitDto(best.Minutes, best.Changes, Lang.Pl ? best.Lines.Select(TransitJson.Polish).ToList() : best.Lines,
                    Zones.ToLocal(best.DepartUtc, a.Country), Zones.ToLocal(best.ArriveUtc, country), typical));
        });
    }
}
