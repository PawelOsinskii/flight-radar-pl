using Domain;

namespace Tests;

public class WatchingTests
{
    static readonly DateTimeOffset At = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    static Fare F(string airline, string from, string to, string dep, decimal price, string? no = null, params string[] times) =>
        new(airline, from, to, DateTime.Parse(dep), null, no, price, "PLN", FareSource.Ryanair, At,
            times.Length == 0 ? null : times.Select(TimeOnly.Parse).ToList());
    static WatchLeg L(string airline, string from, string to, string dep, string? no = null) => new(airline, from, to, DateTime.Parse(dep), no);

    [Fact]
    public void The_same_flight_is_found_by_flight_number_or_departure_minute()
    {
        var fares = new[] { F("FR", "WMI", "BGY", "2027-01-10T06:20", 199, "FR1"), F("FR", "WMI", "BGY", "2027-01-10T14:10", 99, "FR2") };
        var byNumber = Watching.Find(L("FR", "WMI", "BGY", "2027-01-10T06:00", "FR1"), fares)!;
        Assert.True(byNumber.Exact);
        Assert.Equal(199, byNumber.Fare.Price);
        var byTime = Watching.Find(L("RK", "WMI", "BGY", "2027-01-10T14:10"), fares)!;   // Ryanair's daughter airline counts as Ryanair
        Assert.True(byTime.Exact);
        Assert.Equal(99, byTime.Fare.Price);
    }

    [Fact]
    public void Wizz_air_departures_of_the_day_count_as_the_same_flight()
    {
        var fares = new[] { F("W6", "WAW", "BCN", "2027-01-16T00:00", 469, null, "06:20", "15:05") };
        var m = Watching.Find(L("W6", "WAW", "BCN", "2027-01-16T15:05"), fares)!;
        Assert.True(m.Exact);
        Assert.Equal(469, m.Fare.Price);
    }

    [Fact]
    public void Otherwise_the_airlines_cheapest_that_day_same_airports_first_then_the_same_city()
    {
        var fares = new[]
        {
            F("FR", "WMI", "BGY", "2027-01-10T18:00", 150), F("FR", "WMI", "BGY", "2027-01-10T20:00", 180),
            F("FR", "WAW", "BGY", "2027-01-10T09:00", 90),        // the other Warsaw airport – only when nothing from WMI
            F("W6", "WMI", "BGY", "2027-01-10T07:00", 50),        // another airline – never
            F("FR", "WMI", "BGY", "2027-01-11T07:00", 40),        // another day – never
        };
        var m = Watching.Find(L("FR", "WMI", "BGY", "2027-01-10T07:00"), fares)!;
        Assert.False(m.Exact);
        Assert.Equal(150, m.Fare.Price);
        Assert.Equal(90, Watching.Find(L("FR", "WMI", "BGY", "2027-01-10T07:00"), fares.Where(f => f.From != "WMI" || f.Airline == "W6"))!.Fare.Price);
        Assert.Null(Watching.Find(L("LO", "WAW", "BGY", "2027-01-10T07:00"), fares));
    }

    [Fact]
    public void One_request_per_airline_route_and_month_and_none_for_flown_legs()
    {
        var legs = new[]
        {
            L("FR", "WMI", "BGY", "2027-01-10T07:00"), L("RK", "WMI", "BGY", "2027-01-20T07:00"), L("FR", "WMI", "BGY", "2027-02-01T07:00"),
            L("W6", "WAW", "BCN", "2027-01-16T06:20"), L("FR", "WMI", "BGY", "2026-12-01T07:00"),
        };
        var r = Watching.Requests(legs, new DateOnly(2026, 12, 15));
        Assert.Equal(3, r.Count);
        Assert.Contains(("FR", "WMI", "BGY", new DateOnly(2027, 1, 1)), r);
        Assert.Contains(("FR", "WMI", "BGY", new DateOnly(2027, 2, 1)), r);
        Assert.Contains(("W6", "WAW", "BCN", new DateOnly(2027, 1, 1)), r);
    }
}
