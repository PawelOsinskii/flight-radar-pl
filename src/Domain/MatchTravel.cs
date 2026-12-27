namespace Domain;

/// <summary>Local time of a country (one zone per country is enough for European airports and stadiums).</summary>
public static class Zones
{
    static readonly Dictionary<string, string> ByCountry = new(StringComparer.OrdinalIgnoreCase)
    {
        ["GB"] = "Europe/London", ["IE"] = "Europe/Dublin", ["PT"] = "Europe/Lisbon", ["IS"] = "Atlantic/Reykjavik", ["FO"] = "Atlantic/Faroe",
        ["ES"] = "Europe/Madrid", ["FR"] = "Europe/Paris", ["BE"] = "Europe/Brussels", ["NL"] = "Europe/Amsterdam", ["LU"] = "Europe/Luxembourg",
        ["DE"] = "Europe/Berlin", ["CH"] = "Europe/Zurich", ["AT"] = "Europe/Vienna", ["IT"] = "Europe/Rome", ["MT"] = "Europe/Malta",
        ["SM"] = "Europe/San_Marino", ["AD"] = "Europe/Andorra", ["MC"] = "Europe/Monaco", ["LI"] = "Europe/Vaduz", ["GI"] = "Europe/Gibraltar",
        ["DK"] = "Europe/Copenhagen", ["NO"] = "Europe/Oslo", ["SE"] = "Europe/Stockholm", ["PL"] = "Europe/Warsaw", ["CZ"] = "Europe/Prague",
        ["SK"] = "Europe/Bratislava", ["HU"] = "Europe/Budapest", ["SI"] = "Europe/Ljubljana", ["HR"] = "Europe/Zagreb", ["BA"] = "Europe/Sarajevo",
        ["RS"] = "Europe/Belgrade", ["ME"] = "Europe/Podgorica", ["MK"] = "Europe/Skopje", ["AL"] = "Europe/Tirane", ["XK"] = "Europe/Belgrade",
        ["FI"] = "Europe/Helsinki", ["EE"] = "Europe/Tallinn", ["LV"] = "Europe/Riga", ["LT"] = "Europe/Vilnius", ["UA"] = "Europe/Kyiv",
        ["MD"] = "Europe/Chisinau", ["RO"] = "Europe/Bucharest", ["BG"] = "Europe/Sofia", ["GR"] = "Europe/Athens", ["CY"] = "Asia/Nicosia",
        ["TR"] = "Europe/Istanbul", ["IL"] = "Asia/Jerusalem", ["BY"] = "Europe/Minsk", ["RU"] = "Europe/Moscow", ["GE"] = "Asia/Tbilisi",
        ["AM"] = "Asia/Yerevan", ["AZ"] = "Asia/Baku", ["KZ"] = "Asia/Almaty", ["MA"] = "Africa/Casablanca", ["EG"] = "Africa/Cairo",
        ["JO"] = "Asia/Amman", ["AE"] = "Asia/Dubai", ["TN"] = "Africa/Tunis",
    };

    /// <summary>Country code of a team or airport ("GB-ENG" → "GB").</summary>
    public static string Country(string code) => code.Split('-')[0].ToUpperInvariant();

    static TimeZoneInfo? Zone(string country) =>
        ByCountry.TryGetValue(Country(country), out var id) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var z) ? z : null;

    /// <summary>Local time in the country → UTC (an unknown country – Central European time).</summary>
    public static DateTime ToUtc(DateTime local, string country)
    {
        var z = Zone(country) ?? TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), z);
    }

    public static DateTime ToLocal(DateTime utc, string country)
    {
        var z = Zone(country) ?? TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), z);
    }
}

/// <summary>Where the match is: the stadium's position and country, and the kickoff in UTC.</summary>
public record MatchPlace(double Lat, double Lon, string Country, DateTime KickoffUtc);

/// <summary>
/// One way to get there (or back): a direct flight, or two flights with a change at a hub on separate tickets.
/// Near – the airport by the stadium, Km – from it to the stadium. Pln – the price of all legs.
/// </summary>
public record Journey(IReadOnlyList<Fare> Legs, Airport Near, double Km, decimal Pln)
{
    public Fare First => Legs[0];
    public Fare Last => Legs[^1];
    public bool Direct => Legs.Count == 1;
}

/// <summary>There and back to the same home city, with the total price.</summary>
public record MatchTrip(Journey Out, Journey Back, decimal TotalPln);

/// <summary>A flight straight to the stadium's own city, and – when there is one – straight back from it (BackStraight), else the cheapest way back.</summary>
public record StraightTrip(Journey Out, Journey? Back, bool BackStraight, decimal TotalPln);

/// <summary>
/// "Fly to a match": the airports near a stadium (any country), when you must land to make the kickoff
/// (1 hour + 1 minute per km to the stadium), when you can fly back, and connections with a change.
/// </summary>
public static class MatchTravel
{
    /// <summary>Days before and after the match that are searched.</summary>
    public const int DaysBefore = 2, DaysAfter = 2;

    /// <summary>The longest stay after the match that can be asked for ("5 to 7 days after").</summary>
    public const int MostDaysAfter = 7;

    /// <summary>How long the match lasts with the time to get out of the stadium.</summary>
    public static readonly TimeSpan MatchLength = TimeSpan.FromHours(2);

    /// <summary>Shortest change between two flights on separate tickets.</summary>
    public static readonly TimeSpan MinChange = TimeSpan.FromHours(3);

    /// <summary>Longest change considered – a night at the hub is fine, a whole day is not.</summary>
    public static readonly TimeSpan MaxChange = TimeSpan.FromHours(20);

    /// <summary>The time between landing and kickoff: 1 hour plus 1 minute per km to the stadium (120 km → 3 h).</summary>
    public static TimeSpan Margin(double km) => TimeSpan.FromMinutes(60 + Math.Round(km));

    /// <summary>Time at the airport before the flight home: bags, security, the gate.</summary>
    public static readonly TimeSpan AtAirport = TimeSpan.FromMinutes(90);

    /// <summary>From the stadium to the airport: 20 minutes to get going and 1.2 minutes per km in a straight line (55 km → about 1 h 25 min).</summary>
    public static TimeSpan Ride(double km) => TimeSpan.FromMinutes(20 + Math.Round(km * 1.2));

    /// <summary>Airports with airline flights within the radius of the stadium, nearest first – whatever country they are in.</summary>
    public static List<(Airport Airport, double Km)> Nearby(AirportBook book, double lat, double lon, double radiusKm, bool anyLarge = false) =>
        book.All.Where(a => a.Listed || (anyLarge && a.Size == "large"))
            .Select(a => (Airport: a, Km: Geo.Km(lat, lon, a.Lat, a.Lon)))
            .Where(x => x.Km <= radiusKm)
            .OrderBy(x => x.Km).ToList();

    /// <summary>
    /// Airline airports near the stadium on the same land – no island across the sea, no Britain from the continent.
    /// anyLarge – also the big airports of other airlines (Sarajevo, Munich…), when their flights are known (Aviasales).
    /// </summary>
    public static List<(Airport Airport, double Km)> NearStadium(AirportBook book, double lat, double lon, double radiusKm, bool anyLarge = false)
    {
        var land = Islands.At(book, lat, lon);
        return Nearby(book, lat, lon, radiusKm, anyLarge).Where(x => Islands.Of(x.Airport) == land).ToList();
    }

    /// <summary>A city's airports and – with km > 0 – every airline airport within that distance of it (e.g. Warsaw ± 300 km).</summary>
    public static List<Airport> Around(AirportBook book, IReadOnlyList<Airport> city, double km)
    {
        if (city.Count == 0 || km <= 0) return city.ToList();
        var c = city[0];
        return city.Concat(Nearby(book, c.Lat, c.Lon, km).Select(x => x.Airport)).DistinctBy(a => a.Iata).ToList();
    }

    /// <summary>Arrival time, or an estimate from the distance when the airline doesn't give it (30 min + 800 km/h).</summary>
    public static DateTime ArrivalLocal(Fare f, AirportBook book)
    {
        if (f.Arrival is { } a) return a;
        var km = book.Find(f.From) is { } x && book.Find(f.To) is { } y ? Geo.Km(x, y) : 1500;
        return f.Departure.AddMinutes(30 + km / 800 * 60);
    }

    static DateTime Utc(DateTime local, string iata, AirportBook book) => Zones.ToUtc(local, book.Find(iata)?.Country ?? "PL");

    /// <summary>Latest landing (UTC) at an airport this far from the stadium.</summary>
    public static DateTime LandBy(MatchPlace m, double km) => m.KickoffUtc - Margin(km);

    /// <summary>Earliest take-off (UTC) after the match from an airport this far from the stadium.</summary>
    public static DateTime LeaveFrom(MatchPlace m, double km) => m.KickoffUtc + MatchLength + Ride(km) + AtAirport;

    /// <summary>Days with flights that can matter: from 2 days before the match to 2 days after, or to the last day asked for.</summary>
    public static IEnumerable<DateOnly> Days(MatchPlace m, int daysAfter = DaysAfter)
    {
        var d = DateOnly.FromDateTime(Zones.ToLocal(m.KickoffUtc, m.Country));
        for (var i = -DaysBefore; i <= Math.Clamp(daysAfter, DaysAfter, MostDaysAfter); i++) yield return d.AddDays(i);
    }

    /// <summary>
    /// Ways there: direct flights from home airports landing near the stadium in time, and – from `firsts` (home → hub) and
    /// `seconds` (hub → near) – connections at the same hub airport with at least 3 hours to change. Cheapest per flight first.
    /// daysBefore: leave home at the earliest this many days before the match day (0 = on match day).
    /// </summary>
    public static List<Journey> There(MatchPlace m, IEnumerable<Fare> fares, ISet<string> home, IReadOnlyDictionary<string, (Airport Airport, double Km)> near,
        AirportBook book, Func<Fare, decimal?> pln, IEnumerable<Fare>? firsts = null, IEnumerable<Fare>? seconds = null, int daysBefore = DaysBefore)
    {
        daysBefore = Math.Clamp(daysBefore, 0, DaysBefore);
        var lo = Zones.ToLocal(m.KickoffUtc, m.Country).Date.AddDays(-daysBefore);
        bool InTime(Fare f) => near.TryGetValue(f.To, out var n) && Utc(ArrivalLocal(f, book), f.To, book) <= LandBy(m, n.Km) && f.Departure >= lo;
        var list = new List<Journey>();
        foreach (var f in fares.Where(f => home.Contains(f.From) && InTime(f)))
            if (pln(f) is { } p) list.Add(new Journey([f], near[f.To].Airport, near[f.To].Km, p));
        if (firsts is not null && seconds is not null)
        {
            var second = seconds.Where(InTime).ToList();
            // with the whole window the first flight may leave a day earlier still; a narrower choice is kept as it is
            foreach (var a in firsts.Where(f => home.Contains(f.From) && f.Departure >= (daysBefore == DaysBefore ? lo.AddDays(-1) : lo)))
            {
                if (pln(a) is not { } pa) continue;
                var landed = Utc(ArrivalLocal(a, book), a.To, book);
                foreach (var b in second.Where(b => b.From == a.To))
                {
                    var gap = Utc(b.Departure, b.From, book) - landed;
                    if (gap >= MinChange && gap <= MaxChange && pln(b) is { } pb)
                        list.Add(new Journey([a, b], near[b.To].Airport, near[b.To].Km, pa + pb));
                }
            }
        }
        return Cheapest(list);
    }

    /// <summary>
    /// Ways back home after the match: direct flights and connections (near → hub → home), cheapest first.
    /// daysAfter: the last day to fly back, counted from the match day (0 = the same night); daysFrom: the first one (2 – not before the second day after).
    /// </summary>
    public static List<Journey> Back(MatchPlace m, IEnumerable<Fare> fares, ISet<string> home, IReadOnlyDictionary<string, (Airport Airport, double Km)> near,
        AirportBook book, Func<Fare, decimal?> pln, IEnumerable<Fare>? firsts = null, IEnumerable<Fare>? seconds = null, int daysAfter = DaysAfter, int daysFrom = 0)
    {
        var matchDay = Zones.ToLocal(m.KickoffUtc, m.Country).Date;
        daysAfter = Math.Clamp(daysAfter, 0, MostDaysAfter);
        var (lo, hi) = (matchDay.AddDays(Math.Clamp(daysFrom, 0, daysAfter)), matchDay.AddDays(daysAfter + 1));
        bool After(Fare f) => near.TryGetValue(f.From, out var n) && Utc(f.Departure, f.From, book) >= LeaveFrom(m, n.Km) && f.Departure >= lo && f.Departure < hi;
        // a connection must reach home by the chosen day as well, not only leave by it
        var list = new List<Journey>();
        foreach (var f in fares.Where(f => home.Contains(f.To) && After(f)))
            if (pln(f) is { } p) list.Add(new Journey([f], near[f.From].Airport, near[f.From].Km, p));
        if (firsts is not null && seconds is not null)
        {
            var second = seconds.Where(f => home.Contains(f.To) && f.Departure < hi).ToList();
            foreach (var a in firsts.Where(After))
            {
                if (pln(a) is not { } pa) continue;
                var landed = Utc(ArrivalLocal(a, book), a.To, book);
                foreach (var b in second.Where(b => b.From == a.To))
                {
                    var gap = Utc(b.Departure, b.From, book) - landed;
                    if (gap >= MinChange && gap <= MaxChange && pln(b) is { } pb)
                        list.Add(new Journey([a, b], near[a.From].Airport, near[a.From].Km, pa + pb));
                }
            }
        }
        return Cheapest(list);
    }

    /// <summary>
    /// The cheapest ones overall, and enough of every city: whoever picks one city sees its flights even when other cities are cheaper.
    /// The order stays as it was.
    /// </summary>
    public static List<Journey> PerCity(IReadOnlyList<Journey> list, Func<Journey, string> airport, int overall = 40, int each = 15)
    {
        var keep = list.Take(overall).Concat(list.GroupBy(j => Metro.Key(airport(j))).SelectMany(g => g.Take(each))).ToHashSet(ReferenceEqualityComparer.Instance);
        return list.Where(j => keep.Contains(j)).ToList();
    }

    /// <summary>The flight straight to the stadium's city for every city you can leave from, the cheapest first.</summary>
    public static List<StraightTrip> Straights(IReadOnlyList<Journey> there, IReadOnlyList<Journey> back, IReadOnlyList<(Airport Airport, double Km)> near, bool sameCity = true) =>
        there.GroupBy(j => Metro.Key(j.First.From)).Select(g => Straight(g, back, near, sameCity)).OfType<StraightTrip>()
            .OrderBy(s => s.Back is null).ThenBy(s => s.TotalPln).ToList();

    static List<Journey> Cheapest(List<Journey> list) =>
        list.GroupBy(j => string.Join('|', j.Legs.Select(l => $"{l.Airline}{l.From}{l.To}{l.Departure:yyyyMMddHHmm}")))
            .Select(g => g.MinBy(j => j.Pln)!)
            .OrderBy(j => j.Pln).ThenBy(j => j.Last.Departure).ToList();

    /// <summary>
    /// The cheapest way there and back for every home city (the return may use another airport near the stadium
    /// and another airport of the home city), cheapest trip first.
    /// </summary>
    /// <summary>
    /// Trips there and back. sameCity: back to the city you left from (cheapest way there and back per city);
    /// otherwise the cheapest pairs of any way there with any way back (e.g. out of Warsaw, back to Kraków).
    /// </summary>
    public static List<MatchTrip> Trips(IEnumerable<Journey> there, IEnumerable<Journey> back, bool sameCity = true, int limit = 15)
    {
        if (!sameCity)
        {
            var outs = there.GroupBy(j => Metro.Key(j.First.From)).Select(g => g.MinBy(j => j.Pln)!).OrderBy(j => j.Pln).Take(limit);
            var ins = back.GroupBy(j => Metro.Key(j.Last.To)).Select(g => g.MinBy(j => j.Pln)!).OrderBy(j => j.Pln).Take(limit).ToList();
            // the cheapest pairs, and a few for every city of departure
            var pairs = outs.SelectMany(o => ins.Select(b => new MatchTrip(o, b, o.Pln + b.Pln))).OrderBy(t => t.TotalPln).ToList();
            var few = pairs.GroupBy(t => t.Out).SelectMany(g => g.Take(3)).ToHashSet();
            return pairs.Where((t, i) => i < limit || few.Contains(t)).ToList();
        }
        var backs = back.GroupBy(j => Metro.Key(j.Last.To)).ToDictionary(g => g.Key, g => g.MinBy(j => j.Pln)!);
        return there.GroupBy(j => Metro.Key(j.First.From))
            .Select(g => g.MinBy(j => j.Pln)!)
            .Where(o => backs.ContainsKey(Metro.Key(o.First.From)))
            .Select(o => new MatchTrip(o, backs[Metro.Key(o.First.From)], o.Pln + backs[Metro.Key(o.First.From)].Pln))
            .OrderBy(t => t.TotalPln).ToList();
    }

    /// <summary>What a nearer airport, the same both ways, is worth.</summary>
    public const decimal WorthPln = 30;

    /// <summary>
    /// The cheapest flight without a change to the stadium's own city (the airports of the city of the nearest airport),
    /// shown first even when a flight to an airport further away is cheaper. The way back: straight from that city if there is
    /// such a flight (to the city you left from, unless you fly back elsewhere), otherwise the cheapest way back. Null when no flight goes straight there.
    /// A city with several airports (Milan, London): for up to <see cref="WorthPln"/> more the same airport both ways wins, then the one nearer the stadium.
    /// </summary>
    public static StraightTrip? Straight(IEnumerable<Journey> there, IEnumerable<Journey> back,
        IReadOnlyList<(Airport Airport, double Km)> near, bool sameCity = true)
    {
        if (near.Count == 0) return null;
        var city = Metro.Key(near.MinBy(x => x.Km).Airport.Iata);
        bool InCity(Journey j) => Metro.Key(j.Near.Iata) == city;
        // the cheapest direct flight at every airport of the city, for every city left from
        var outs = there.Where(j => j.Legs.Count == 1 && InCity(j)).GroupBy(j => (j.Near.Iata, Metro.Key(j.First.From))).Select(g => g.MinBy(j => j.Pln)!).ToList();
        if (outs.Count == 0) return null;
        var ways = back.ToList();
        var ins = ways.Where(j => j.Legs.Count == 1 && InCity(j)).GroupBy(j => (j.Near.Iata, Metro.Key(j.Last.To))).Select(g => g.MinBy(j => j.Pln)!).ToList();
        bool Home(Journey o, Journey b) => !sameCity || Metro.Key(b.Last.To) == Metro.Key(o.First.From);
        var pairs = outs.SelectMany(o => ins.Where(b => Home(o, b)).Select(b => new StraightTrip(o, b, true, o.Pln + b.Pln))).ToList();
        if (pairs.Count > 0)
        {
            var least = pairs.Min(p => p.TotalPln);
            return pairs.Where(p => p.TotalPln <= least + WorthPln).OrderBy(p => p.Out.Near.Iata != p.Back!.Near.Iata).ThenBy(p => p.Out.Km + p.Back!.Km).ThenBy(p => p.TotalPln).First();
        }
        var low = outs.Min(o => o.Pln);
        var out1 = outs.Where(o => o.Pln <= low + WorthPln).OrderBy(o => o.Km).ThenBy(o => o.Pln).First();
        var b1 = ways.Where(b => Home(out1, b)).MinBy(b => b.Pln);
        return new StraightTrip(out1, b1, false, out1.Pln + (b1?.Pln ?? 0));
    }

    /// <summary>
    /// Airports to change at: reachable from home and with a flight on to an airport near the stadium (routes, no prices),
    /// at most `limit`, the ones with the shortest detour first. Home and near airports are never hubs.
    /// </summary>
    public static List<string> Hubs(IEnumerable<RouteLink> fromHome, IEnumerable<RouteLink> toNear, AirportBook book,
        ISet<string> home, IReadOnlyDictionary<string, (Airport Airport, double Km)> near, int limit = 10)
    {
        var reach = fromHome.Where(r => home.Contains(r.From)).GroupBy(r => r.To).ToDictionary(g => g.Key, g => g.Select(r => r.From).ToList());
        var onward = toNear.Where(r => near.ContainsKey(r.To)).GroupBy(r => r.From).ToDictionary(g => g.Key, g => g.Select(r => r.To).ToList());
        var list = new List<(string Hub, double Km)>();
        foreach (var (hub, froms) in reach)
        {
            if (home.Contains(hub) || near.ContainsKey(hub) || !onward.TryGetValue(hub, out var tos) || book.Find(hub) is not { } h) continue;
            var km = froms.Select(book.Find).OfType<Airport>().Select(a => Geo.Km(a, h)).DefaultIfEmpty(9999).Min()
                   + tos.Select(book.Find).OfType<Airport>().Select(a => Geo.Km(h, a)).DefaultIfEmpty(9999).Min();
            list.Add((hub, km));
        }
        return list.OrderBy(x => x.Km).Take(limit).Select(x => x.Hub).ToList();
    }

    /// <summary>Google Maps directions by public transport from the airport to the stadium (opens in the browser).</summary>
    public static string DirectionsLink(Airport from, double lat, double lon) =>
        "https://www.google.com/maps/dir/?api=1&travelmode=transit" +
        $"&origin={from.Lat.ToString(System.Globalization.CultureInfo.InvariantCulture)},{from.Lon.ToString(System.Globalization.CultureInfo.InvariantCulture)}" +
        $"&destination={lat.ToString(System.Globalization.CultureInfo.InvariantCulture)},{lon.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
}
