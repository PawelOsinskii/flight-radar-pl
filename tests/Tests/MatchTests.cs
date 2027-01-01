using Domain;

namespace Tests;

/// <summary>"Fly to a match": the margin before kickoff, airports near the stadium, flights in time, connections, transit.</summary>
public class MatchTests
{
    static Airport A(string iata, string city, string country, double lat, double lon) => new(iata, iata, city, country, lat, lon, "large", Listed: true);

    static readonly AirportBook Book = new([
        A("WMI", "Warsaw", "PL", 52.4511, 20.6518), A("WAW", "Warsaw", "PL", 52.1657, 20.9671), A("KTW", "Katowice", "PL", 50.4743, 19.0800),
        A("BGY", "Bergamo", "IT", 45.6739, 9.7042), A("LIN", "Milan", "IT", 45.4451, 9.2767), A("MXP", "Milan", "IT", 45.6306, 8.7281),
        A("SJJ", "Sarajevo", "BA", 43.8246, 18.3315), A("STN", "London", "GB", 51.8850, 0.2350),
        A("LCJ", "Lodz", "PL", 51.7219, 19.3981), A("LUZ", "Lublin", "PL", 51.2403, 22.7136), A("KRK", "Krakow", "PL", 50.0777, 19.7848),
        A("MST", "Maastricht", "NL", 50.9117, 5.7701), A("CGN", "Cologne", "DE", 50.8659, 7.1427), A("CRL", "Charleroi", "BE", 50.4592, 4.4538),
    ]);

    static readonly DateTimeOffset Seen = Fixture.Now;
    static Fare F(string from, string to, string dep, string? arr, decimal price, string airline = "FR") =>
        new(airline, from, to, DateTime.Parse(dep), arr is null ? null : DateTime.Parse(arr), $"{airline}{from}{to}", price, "PLN", FareSource.Ryanair, Seen);

    static decimal? Pln(Fare f) => f.Price;

    // Inter – Juventus at San Siro, Sunday 10 January 2027, 20:45 Milan time (19:45 UTC)
    const double SanSiroLat = 45.4781, SanSiroLon = 9.1240;
    static readonly MatchPlace SanSiro = new(SanSiroLat, SanSiroLon, "IT", Zones.ToUtc(new DateTime(2027, 1, 10, 20, 45, 0), "IT"));

    static Dictionary<string, (Airport Airport, double Km)> Near(MatchPlace m, double r) =>
        MatchTravel.Nearby(Book, m.Lat, m.Lon, r).ToDictionary(x => x.Airport.Iata);

    [Theory]
    [InlineData(0, 60)]
    [InlineData(50, 110)]
    [InlineData(120, 180)]
    public void Land_an_hour_plus_a_minute_per_km_before_kickoff(double km, int minutes) =>
        Assert.Equal(TimeSpan.FromMinutes(minutes), MatchTravel.Margin(km));

    [Fact]
    public void Kickoff_in_local_time_becomes_utc_by_the_country()
    {
        Assert.Equal(new DateTime(2027, 1, 10, 19, 45, 0), SanSiro.KickoffUtc);
        Assert.Equal(new DateTime(2027, 1, 10, 20, 0, 0), Zones.ToUtc(new DateTime(2027, 1, 10, 20, 0, 0), "GB-ENG"));
        Assert.Equal(new DateTime(2027, 6, 5, 18, 0, 0), Zones.ToUtc(new DateTime(2027, 6, 5, 20, 0, 0), "PL"));   // summer time
    }

    [Fact]
    public void Airports_near_a_border_stadium_come_from_any_country_nearest_first()
    {
        // Aachen's stadium: Maastricht (NL) is closer than Cologne (DE), Charleroi (BE) is further
        var near = MatchTravel.Nearby(Book, 50.7932, 6.0969, 100).Select(x => x.Airport.Iata).ToList();
        Assert.Equal(["MST", "CGN"], near);
        Assert.Contains("CRL", MatchTravel.Nearby(Book, 50.7932, 6.0969, 250).Select(x => x.Airport.Iata));
    }

    [Fact]
    public void Only_flights_landing_in_time_get_you_to_the_match()
    {
        var near = Near(SanSiro, 100);
        // Bergamo ~46 km from San Siro → land by 19:00 local
        var fares = new[]
        {
            F("WMI", "BGY", "2027-01-10T15:00", "2027-01-10T17:00", 199),   // in time
            F("WMI", "BGY", "2027-01-10T17:30", "2027-01-10T19:30", 99),    // lands too late
            F("WAW", "LIN", "2027-01-10T16:00", null, 250, "LO"),            // no arrival time: estimated ~17:40
            F("WMI", "BGY", "2027-01-07T09:00", "2027-01-07T11:00", 49),    // 3 days before – too early
            F("KTW", "BGY", "2027-01-09T07:00", "2027-01-09T09:00", 89),    // not a home airport
        };
        var there = MatchTravel.There(SanSiro, fares, new HashSet<string> { "WMI", "WAW" }, near, Book, Pln);
        Assert.Equal([199m, 250m], there.Select(j => j.Pln));
        Assert.All(there, j => Assert.True(j.Direct));
    }

    [Fact]
    public void Coming_back_within_a_day_drops_later_flights()
    {
        var near = Near(SanSiro, 100);
        var fares = new[]
        {
            F("BGY", "WMI", "2027-01-11T06:00", "2027-01-11T08:00", 120),   // the day after
            F("BGY", "WMI", "2027-01-12T06:00", "2027-01-12T08:00", 60),    // 2 days after
        };
        var home = new HashSet<string> { "WMI" };
        Assert.Equal([120m], MatchTravel.Back(SanSiro, fares, home, near, Book, Pln, daysAfter: 1).Select(j => j.Pln));
        Assert.Empty(MatchTravel.Back(SanSiro, fares, home, near, Book, Pln, daysAfter: 0));
        Assert.Equal([60m, 120m], MatchTravel.Back(SanSiro, fares, home, near, Book, Pln).Select(j => j.Pln));
    }

    [Fact]
    public void Staying_longer_finds_flights_from_one_day_to_another()
    {
        var near = Near(SanSiro, 100);
        var fares = new[] { 0, 1, 2, 3, 5, 6, 7, 8 }.Select(d => F("BGY", "WMI", $"2027-01-{10 + d}T23:55", $"2027-01-{11 + d}T01:55", 100 + d)).ToArray();
        var home = new HashSet<string> { "WMI" };
        decimal[] Found(int to, int from) => MatchTravel.Back(SanSiro, fares, home, near, Book, Pln, daysAfter: to, daysFrom: from).Select(j => j.Pln - 100).Order().ToArray();
        Assert.Equal([2m, 3m, 5m], Found(5, 2));
        Assert.Equal([5m, 6m, 7m], Found(7, 5));
        Assert.Equal([5m, 6m, 7m], Found(30, 5));   // a week is the most
        Assert.Equal(new DateOnly(2027, 1, 17), MatchTravel.Days(SanSiro, 7).Last());
        Assert.Equal(new DateOnly(2027, 1, 12), MatchTravel.Days(SanSiro).Last());
    }

    [Fact]
    public void Leaving_on_match_day_keeps_only_flights_of_that_day()
    {
        var near = Near(SanSiro, 100);
        var fares = new[]
        {
            F("WMI", "BGY", "2027-01-09T08:20", "2027-01-09T10:20", 99),    // the day before
            F("WAW", "BGY", "2027-01-10T07:00", "2027-01-10T09:00", 199),   // match day
        };
        var home = new HashSet<string> { "WMI", "WAW" };
        Assert.Equal([199m], MatchTravel.There(SanSiro, fares, home, near, Book, Pln, daysBefore: 0).Select(j => j.Pln));
        Assert.Equal([99m, 199m], MatchTravel.There(SanSiro, fares, home, near, Book, Pln, daysBefore: 1).Select(j => j.Pln));
    }

    [Fact]
    public void Flights_back_leave_after_the_match_and_the_way_to_the_airport()
    {
        var near = Near(SanSiro, 100);
        // match ends ~22:45, Bergamo needs 1 h 46 min → from 00:31
        var fares = new[]
        {
            F("BGY", "WMI", "2027-01-10T22:30", "2027-01-11T00:30", 59),
            F("BGY", "WMI", "2027-01-11T06:30", "2027-01-11T08:30", 149),
            F("BGY", "WMI", "2027-01-14T06:30", "2027-01-14T08:30", 39),   // more than 2 days after
        };
        var back = MatchTravel.Back(SanSiro, fares, new HashSet<string> { "WMI" }, near, Book, Pln);
        Assert.Equal([149m], back.Select(j => j.Pln));
    }

    [Fact]
    public void A_change_needs_three_hours_at_the_same_airport()
    {
        // Sarajevo has no flight from Warsaw: via Bergamo
        var m = new MatchPlace(43.8566, 18.4131, "BA", Zones.ToUtc(new DateTime(2027, 3, 20, 18, 0, 0), "BA"));
        var near = Near(m, 100);
        var home = new HashSet<string> { "WMI" };
        var firsts = new[] { F("WMI", "BGY", "2027-03-20T06:00", "2027-03-20T08:10", 120) };
        var seconds = new[]
        {
            F("BGY", "SJJ", "2027-03-20T09:30", "2027-03-20T11:10", 60),   // 1 h 20 min – too short
            F("BGY", "SJJ", "2027-03-20T11:30", "2027-03-20T13:10", 80),   // 3 h 20 min
            F("BGY", "SJJ", "2027-03-20T16:30", "2027-03-20T18:10", 40),   // lands after kickoff
        };
        var there = MatchTravel.There(m, [], home, near, Book, Pln, firsts, seconds);
        var j = Assert.Single(there);
        Assert.Equal(200m, j.Pln);
        Assert.Equal(["WMI", "BGY", "SJJ"], j.Legs.Select(l => l.From).Append(j.Last.To));
        Assert.False(j.Direct);
    }

    [Fact]
    public void Hubs_are_airports_with_a_flight_from_home_and_on_to_the_stadium()
    {
        var near = new Dictionary<string, (Airport, double)> { ["SJJ"] = (Book.Find("SJJ")!, 10) };
        var hubs = MatchTravel.Hubs(
            [new("WMI", "BGY", "FR"), new("WMI", "STN", "FR"), new("WMI", "CRL", "FR")],
            [new("BGY", "SJJ", "FR"), new("STN", "SJJ", "W6")],
            Book, new HashSet<string> { "WMI" }, near);
        Assert.Equal(["BGY", "STN"], hubs);   // shortest detour first; Charleroi has no flight on
    }

    [Fact]
    public void Trips_pair_the_cheapest_way_there_and_back_per_home_city()
    {
        var near = Near(SanSiro, 100);
        var home = new HashSet<string> { "WMI", "WAW", "KTW" };
        var fares = new[]
        {
            F("WMI", "BGY", "2027-01-10T10:00", "2027-01-10T12:00", 199),
            F("WAW", "MXP", "2027-01-10T09:00", "2027-01-10T11:00", 150, "W6"),
            F("KTW", "BGY", "2027-01-10T10:00", "2027-01-10T12:00", 99),
            F("MXP", "WAW", "2027-01-11T12:00", "2027-01-11T14:00", 120, "W6"),
            F("LIN", "WAW", "2027-01-11T08:00", "2027-01-11T10:00", 300, "LO"),
        };
        var trips = MatchTravel.Trips(MatchTravel.There(SanSiro, fares, home, near, Book, Pln), MatchTravel.Back(SanSiro, fares, home, near, Book, Pln));
        var t = Assert.Single(trips);   // Katowice has no way back
        Assert.Equal(150m + 120m, t.TotalPln);
    }

    [Fact]
    public void Back_to_another_city_pairs_the_cheapest_ways_there_and_back()
    {
        var near = Near(SanSiro, 100);
        var fares = new[]
        {
            F("WMI", "BGY", "2027-01-10T06:00", "2027-01-10T08:00", 100),
            F("KRK", "BGY", "2027-01-10T06:00", "2027-01-10T08:00", 200),
            F("BGY", "KRK", "2027-01-11T10:00", "2027-01-11T12:00", 50),
        };
        var there = MatchTravel.There(SanSiro, fares, new HashSet<string> { "WMI", "KRK" }, near, Book, Pln);
        var back = MatchTravel.Back(SanSiro, fares, new HashSet<string> { "WMI", "KRK" }, near, Book, Pln);
        // back to the same city: only Kraków has both ways
        Assert.Equal([250m], MatchTravel.Trips(there, back).Select(t => t.TotalPln));
        // any city back: out of Warsaw (Modlin), back to Kraków is the cheapest
        var any = MatchTravel.Trips(there, back, sameCity: false);
        Assert.Equal([150m, 250m], any.Select(t => t.TotalPln));
        Assert.Equal(("WMI", "KRK"), (any[0].Out.First.From, any[0].Back.Last.To));
    }

    [Fact]
    public void Around_a_city_adds_the_airline_airports_within_the_distance()
    {
        var waw = new List<Airport> { Book.Find("WAW")!, Book.Find("WMI")! };
        Assert.Equal(["WAW", "WMI"], MatchTravel.Around(Book, waw, 0).Select(a => a.Iata));
        var wide = MatchTravel.Around(Book, waw, 200).Select(a => a.Iata).ToList();
        Assert.Contains("LCJ", wide);          // Łódź ~120 km
        Assert.Contains("LUZ", wide);          // Lublin ~150 km
        Assert.DoesNotContain("KRK", wide);    // Kraków ~250 km
    }

    [Fact]
    public void A_flight_straight_to_the_stadium_city_is_picked_even_when_a_farther_airport_is_cheaper()
    {
        Airport vlc = A("VLC", "Valencia", "ES", 39.4893, -0.4816), alc = A("ALC", "Alicante", "ES", 38.2822, -0.5582), bgy = Book.Find("BGY")!;
        var near = new List<(Airport, double)> { (vlc, 11), (alc, 134) };
        Journey J(Airport n, double km, params Fare[] legs) => new(legs, n, km, legs.Sum(l => l.Price));
        var toAlc = J(alc, 134, F("WAW", "ALC", "2027-01-09T05:35", null, 139));
        var toVlc = J(vlc, 11, F("WAW", "VLC", "2027-01-09T06:10", null, 279));
        var viaBgy = J(vlc, 11, F("WMI", "BGY", "2027-01-09T06:00", "2027-01-09T08:00", 50), F("BGY", "VLC", "2027-01-09T10:00", "2027-01-09T12:00", 60));
        var backAlcKrk = J(alc, 134, F("ALC", "KRK", "2027-01-10T06:05", null, 120));
        var backAlcWmi = J(alc, 134, F("ALC", "WMI", "2027-01-10T08:00", null, 200));

        var s = MatchTravel.Straight([toAlc, toVlc, viaBgy], [backAlcKrk, backAlcWmi], near)!;
        Assert.Equal("VLC", s.Out.Near.Iata);                  // not the cheaper Alicante, not the change at Bergamo
        Assert.False(s.BackStraight);                           // nothing straight back from Valencia …
        Assert.Equal("WMI", s.Back!.Last.To);                   // … so the cheapest way back to Warsaw (Krakow is another city)
        Assert.Equal(479m, s.TotalPln);

        var vlcWaw = J(vlc, 11, F("VLC", "WAW", "2027-01-10T19:00", null, 300));
        var both = MatchTravel.Straight([toAlc, toVlc], [backAlcWmi, vlcWaw], near)!;
        Assert.True(both.BackStraight);
        Assert.Equal("VLC", both.Back!.Near.Iata);

        // one for every city you can leave from, the cheapest first
        var fromKrk = toVlc with { Legs = [toVlc.First with { From = "KRK" }], Pln = toVlc.Pln + 50 };
        Assert.Equal([toVlc.First.From, "KRK"], MatchTravel.Straights([toVlc, fromKrk], [], near).Select(x => x.Out.First.From));
        // the long list keeps every city: two cheap ones overall, and the dearer Kraków all the same
        Assert.Equal([toVlc, fromKrk], MatchTravel.PerCity([toVlc, toVlc with { Pln = toVlc.Pln + 1 }, fromKrk], j => j.First.From, overall: 1, each: 1));
        Assert.Null(MatchTravel.Straight([toAlc, viaBgy], [backAlcWmi], near));   // nothing straight to Valencia – no such card
        _ = bgy;
    }

    [Fact]
    public void After_the_match_there_is_time_for_the_ride_and_an_hour_and_a_half_at_the_airport()
    {
        // Chelsea at 15:00: a flight from Stansted (54 km) at 19:25 is too early
        var m = new MatchPlace(51.4817, -0.191, "GB", new DateTime(2027, 1, 9, 15, 0, 0, DateTimeKind.Utc));
        Assert.Equal(new DateTime(2027, 1, 9, 19, 55, 0, DateTimeKind.Utc), MatchTravel.LeaveFrom(m, 54));
        Assert.Equal(new DateTime(2027, 1, 9, 19, 2, 0, DateTimeKind.Utc), MatchTravel.LeaveFrom(m, 10));
    }

    [Fact]
    public void For_a_little_more_the_same_and_nearer_airport_both_ways_is_the_best_option()
    {
        Airport mxp = A("MXP", "Milan", "IT", 45.63, 8.72), bgy = Book.Find("BGY")!;
        var near = new List<(Airport, double)> { (mxp, 35), (bgy, 50) };
        Journey J(Airport n, double km, Fare f) => new([f], n, km, f.Price);
        var there = new[] { J(bgy, 50, F("KRK", "BGY", "2027-01-23T05:50", null, 60)), J(mxp, 35, F("KRK", "MXP", "2027-01-23T06:50", null, 61)) };
        Journey Back(decimal pln) => J(mxp, 35, F("MXP", "KRK", "2027-01-24T09:55", null, pln));
        var s = MatchTravel.Straight(there, [Back(72)], near)!;
        Assert.Equal(("MXP", "MXP", 133m), (s.Out.Near.Iata, s.Back!.Near.Iata, s.TotalPln));
        // 31 zł more is too much
        there[1] = J(mxp, 35, F("KRK", "MXP", "2027-01-23T06:50", null, 91));
        Assert.Equal("BGY", MatchTravel.Straight(there, [Back(72)], near)!.Out.Near.Iata);
    }

    [Fact]
    public void Airports_across_the_sea_are_not_near_the_stadium()
    {
        var book = new AirportBook([
            A("VLC", "Valencia", "ES", 39.4893, -0.4816), A("ALC", "Alicante", "ES", 38.2822, -0.5582), A("IBZ", "Ibiza", "ES", 38.8729, 1.3731),
            A("LIL", "Lille", "FR", 50.5633, 3.0869), A("CRL", "Charleroi", "BE", 50.4592, 4.4538), A("LGW", "London", "GB", 51.1481, -0.1903),
            A("PMI", "Palma", "ES", 39.5517, 2.7388),
        ]);
        string[] Near(double lat, double lon) => MatchTravel.NearStadium(book, lat, lon, 250).Select(x => x.Airport.Iata).ToArray();
        Assert.Equal(["VLC", "ALC"], Near(39.4747, -0.3583));          // Mestalla: Ibiza (~160 km) is an island
        Assert.Equal(["LIL", "CRL"], Near(50.6119, 3.1305));           // Lille: London Gatwick (~210 km) is across the Channel
        Assert.Equal(["PMI"], Near(39.5900, 2.6300));                  // a stadium on Mallorca: only Mallorca
    }

    [Fact]
    public void A_connection_home_must_arrive_by_the_chosen_day()
    {
        var near = Near(SanSiro, 100);
        var home = new HashSet<string> { "WMI" };
        var firsts = new[] { F("BGY", "STN", "2027-01-11T07:00", "2027-01-11T08:00", 30) };
        var seconds = new[]
        {
            F("STN", "WMI", "2027-01-11T12:00", "2027-01-11T15:30", 40),   // same day – fine
            F("STN", "WMI", "2027-01-12T09:00", "2027-01-12T12:30", 20),   // the day after that – too late for "1 day after"
        };
        var back = MatchTravel.Back(SanSiro, [], home, near, Book, Pln, firsts, seconds, daysAfter: 1);
        Assert.Equal([70m], back.Select(j => j.Pln));
    }

    [Fact]
    public void Directions_open_google_maps_by_public_transport()
    {
        var link = MatchTravel.DirectionsLink(Book.Find("BGY")!, SanSiroLat, SanSiroLon);
        Assert.Equal("https://www.google.com/maps/dir/?api=1&travelmode=transit&origin=45.6739,9.7042&destination=45.4781,9.124", link);
    }

    [Fact]
    public void Transit_picks_the_latest_connection_that_arrives_in_time_and_never_a_flight()
    {
        var json = Fixture.Read("transit-bgy-sansiro.json");
        var best = TransitJson.Best(json, new DateTime(2026, 12, 19, 17, 45, 0, DateTimeKind.Utc));
        Assert.NotNull(best);
        Assert.Equal(new DateTime(2026, 12, 19, 15, 8, 0), best.DepartUtc);
        Assert.Equal(110, best.Minutes);
        Assert.Contains("FlixBus 408", best.Lines);
        Assert.Contains("metro 1", best.Lines);
        Assert.Null(TransitJson.Best(json, new DateTime(2026, 12, 19, 15, 0, 0, DateTimeKind.Utc)));   // nothing that early

        const string plane = """{"itineraries":[{"duration":3600,"startTime":"2026-12-19T10:00:00Z","endTime":"2026-12-19T11:00:00Z","transfers":0,"legs":[{"mode":"AIRPLANE","routeShortName":"FR1"}]}]}""";
        Assert.Null(TransitJson.Best(plane, new DateTime(2026, 12, 19, 18, 0, 0, DateTimeKind.Utc)));
    }

    [Theory]
    [InlineData(323, 12, false)]   // Linate – San Siro in 5 h 23 min
    [InlineData(85, 12, true)]
    [InlineData(110, 45, true)]    // Bergamo – San Siro by coach and metro
    [InlineData(200, 45, false)]
    public void A_ride_far_longer_than_the_way_is_not_shown(int minutes, double km, bool shown)
    {
        Assert.Equal(shown, TransitJson.Sensible(minutes, km));
        var json = $$"""{"itineraries":[{"duration":{{minutes * 60}},"startTime":"2026-12-19T10:00:00Z","endTime":"2026-12-19T16:00:00Z","transfers":2,"legs":[{"mode":"TRAM","routeShortName":"27"}]}]}""";
        Assert.Equal(shown, TransitJson.Best(json, new DateTime(2026, 12, 19, 18, 0, 0, DateTimeKind.Utc), km) is not null);
    }

    [Fact]
    public void Transit_for_a_far_match_asks_about_the_same_weekday_soon()
    {
        var today = new DateOnly(2026, 12, 15);   // Tuesday
        var (soon, typical) = TransitJson.AskFor(new DateTime(2026, 12, 20, 18, 0, 0, DateTimeKind.Utc), today);
        Assert.False(typical);
        Assert.Equal(new DateTime(2026, 12, 20, 18, 0, 0), soon);
        var (far, typical2) = TransitJson.AskFor(new DateTime(2027, 3, 14, 18, 0, 0, DateTimeKind.Utc), today);   // a Sunday
        Assert.True(typical2);
        Assert.Equal(new DateTime(2026, 12, 20, 18, 0, 0), far);
    }

    static readonly TeamBook Teams = new([
        new Team("Q631", "Inter Milan", "IT", "Serie A", "San Siro", "Milan", SanSiroLat, SanSiroLon, ["Internazionale"]),
        new Team("Q1422", "Juventus FC", "IT", "Serie A", "Allianz Stadium", "Turin", 45.1096, 7.6413),
        new Team("Q18656", "Manchester United F.C.", "GB-ENG", "Premier League", "Old Trafford", "Manchester", 53.4631, -2.2913, ["Man Utd"]),
        new Team("Q18741", "Nottingham Forest F.C.", "GB-ENG", "Premier League", "City Ground", "Nottingham", 52.9399, -1.1329),
    ]);

    [Theory]
    [InlineData("Internazionale", null, "IT", "Q631")]
    [InlineData("Juventus", null, "IT", "Q1422")]
    [InlineData("Man Utd", "Old Trafford", "GB-ENG", "Q18656")]
    [InlineData("Nott'm Forest", "The City Ground", "GB-ENG", "Q18741")]
    [InlineData("Torino", "Stadio Olimpico Grande Torino", "IT", null)]   // unknown – no stadium rather than a wrong one
    public void Fixture_names_find_the_club(string name, string? venue, string country, string? id) =>
        Assert.Equal(id, Teams.Match(name, venue, country)?.Id);

    [Fact]
    public void A_name_two_clubs_share_needs_the_leagues_country()
    {
        var book = new TeamBook([
            new Team("Q9617", "Arsenal F.C.", "GB-ENG", "Premier League", "Emirates Stadium", "London", 51.555, -0.1086, ["Arsenal"]),
            new Team("Q1", "FC Arsenal Dzerzhinsk", "BY", "Belarusian Premier League", null, "Dzyarzhynsk", 53.68, 27.13, ["Arsenal"]),
        ]);
        Assert.Equal("Q9617", book.Match("Arsenal", null, "GB-ENG")?.Id);
        Assert.Equal("Q1", book.Match("Arsenal", null, "BY")?.Id);
    }

    /// <summary>The real club list: cup fixture lists (no country) must find the big clubs, not a namesake from a small league.</summary>
    [Theory]
    [InlineData("Inter", "Stadio San Siro", "Q631")]
    [InlineData("Paris", "Parc des Princes", "Q483020")]
    [InlineData("Arsenal", "Emirates Stadium", "Q9617")]
    [InlineData("Celtic", "Celtic Park", "Q19593")]
    [InlineData("AEK Athens", "OPAP Arena", "Q201584")]
    [InlineData("Sporting CP", "Estádio José Alvalade", "Q75729")]
    public void Cup_fixture_names_find_the_right_club(string name, string venue, string id) =>
        Assert.Equal(id, RealTeams.Value.Match(name, venue, null)?.Id);

    /// <summary>An away match has no stadium to go by: two clubs of one city must still not be mixed up.</summary>
    [Theory]
    [InlineData("Paris Saint-Germain", "FR", "Q483020")]
    [InlineData("Paris FC", "FR", "Q1051013")]
    [InlineData("Dundee United", "GB-SCT", "Q192873")]
    [InlineData("Dundee", "GB-SCT", "Q335483")]
    [InlineData("Manchester City", "GB-ENG", "Q50602")]
    [InlineData("Manchester United", "GB-ENG", "Q18656")]
    public void Away_clubs_of_one_city_are_told_apart(string name, string country, string id) =>
        Assert.Equal(id, RealTeams.Value.Match(name, null, country)?.Id);

    [Fact]
    public void No_fixture_name_belongs_to_two_clubs_in_the_real_list()
    {
        var shared = RealTeams.Value.All
            .SelectMany(t => (t.Aliases ?? []).Select(a => (Key: Text.Normalize(a), t.Name)))
            .Concat(RealTeams.Value.All.Select(t => (Key: Text.Normalize(t.Name), t.Name)))
            .Distinct().GroupBy(x => x.Key).Where(g => g.Select(x => x.Name).Distinct().Count() > 1 && g.Any(x => x.Key != Text.Normalize(x.Name)))
            .Select(g => $"{g.Key}: {string.Join(", ", g.Select(x => x.Name))}");
        Assert.Empty(shared);
    }

    static readonly Lazy<TeamBook> RealTeams = new(() =>
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "Api", "Data", "teams.json"))) dir = dir.Parent;
        return TeamBook.FromJson(File.ReadAllText(Path.Combine(dir!.FullName, "src", "Api", "Data", "teams.json")));
    });

    /// <summary>tools/teams_corrections.json must be laid over the list again after every new download (python tools/teams_correct.py).</summary>
    [Fact]
    public void Clubs_that_no_longer_play_stay_out_and_moved_clubs_have_their_new_ground()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "tools", "teams_corrections.json"))) dir = dir.Parent;
        using var fix = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(dir!.FullName, "tools", "teams_corrections.json")));
        var teams = RealTeams.Value;
        Assert.Empty(fix.RootElement.GetProperty("exclude").EnumerateObject().Where(x => teams.Find(x.Name) is not null).Select(x => x.Value.GetString()));
        Assert.All(fix.RootElement.GetProperty("stadium").EnumerateObject(), x => Assert.Equal(x.Value[0].GetString(), teams.Find(x.Name)?.Venue));
        Assert.Equal("Gtech Community Stadium", teams.Find("Q19571")!.Venue);
        Assert.Equal("Inter Mediolan", teams.Find("Q631")!.NamePl);
        Assert.True(teams.All.Count(t => t.Country == "LT") >= 10);
        Assert.Empty(teams.All.GroupBy(t => (t.Country, t.Name)).Where(g => g.Count() > 1).Select(g => g.Key));   // nobody twice
    }

    [Fact]
    public void Fixture_list_gives_kickoff_and_both_clubs_and_midnight_means_not_set()
    {
        const string json = """
            [{"MatchNumber":1,"RoundNumber":20,"DateUtc":"2027-01-10 19:45:00Z","Location":"Stadio Giuseppe Meazza","HomeTeam":"Internazionale","AwayTeam":"Juventus"},
             {"MatchNumber":2,"RoundNumber":21,"DateUtc":"2027-01-17 00:00:00Z","Location":"Allianz Stadium","HomeTeam":"Juventus","AwayTeam":"Torino"}]
            """;
        var list = FixtureJson.Parse(json, new Competition("serie-a", "Serie A", "IT"), Teams);
        Assert.Equal(2, list.Count);
        Assert.True(list[0].KickoffKnown);
        Assert.Equal("Q631", list[0].HomeTeam?.Id);
        Assert.Equal("Q1422", list[0].AwayTeam?.Id);
        Assert.False(list[1].KickoffKnown);
        Assert.Null(list[1].AwayTeam);
    }
}
