using Domain;

namespace Tests;

public class WeekendTests
{
    [Theory]
    [InlineData("2026-12-16", "2026-12-18")] // Wednesday → this Friday
    [InlineData("2026-12-18", "2026-12-18")] // Friday → this weekend, leaving tomorrow
    [InlineData("2026-12-19", "2026-12-25")] // Saturday → the next one
    [InlineData("2026-12-20", "2026-12-25")] // Sunday → the next one
    public void Next_weekends_start_on_friday(string today, string friday)
    {
        var w = Weekend.Upcoming(DateOnly.Parse(today), 3);
        Assert.Equal(DateOnly.Parse(friday), w[0].Friday);
        Assert.Equal(DateOnly.Parse(friday).AddDays(14), w[2].Friday);
        Assert.Equal(DayOfWeek.Monday, w[0].Monday.DayOfWeek);
    }

    [Fact]
    public void A_suggested_weekend_never_leaves_today()
    {
        Assert.Equal(new TripWindow(new(2027, 1, 2), new(2027, 1, 2), new(2027, 1, 3), new(2027, 1, 4)), Weekend.Upcoming(new(2027, 1, 1))[0].Trip);
        Assert.Equal(new DateOnly(2027, 1, 8), Weekend.Upcoming(new(2027, 1, 1))[1].OutFrom);
    }

    [Fact]
    public void Flights_gone_or_leaving_too_soon_are_not_offered()
    {
        var now = new DateTime(2027, 1, 1, 22, 45, 0);
        Fare[] all = [F("FR", "WMI", "CPH", "2027-01-01 21:25", 100), F("FR", "WMI", "KRK", "2027-01-01 22:55", 100), F("FR", "WMI", "BGY", "2027-01-02 06:00", 100),
            F("W6", "WAW", "BCN", "2027-01-01 06:00", 100, "PLN", null, "06:00", "21:00")];
        Assert.Equal(["BGY"], all.StillAhead(now).Select(f => f.To));
        var morning = all.StillAhead(new DateTime(2027, 1, 1, 8, 0, 0)).Single(f => f.To == "BCN");
        Assert.Equal([new TimeOnly(21, 0)], morning.Times);
    }

    static Fare F(string airline, string from, string to, string dep, decimal price, string currency = "PLN", string? arr = null, params string[] times) =>
        new(airline, from, to, DateTime.Parse(dep), arr is null ? null : DateTime.Parse(arr), null, price, currency,
            airline == "W6" ? FareSource.WizzAir : FareSource.Ryanair, Fixture.Now,
            times.Length == 0 ? null : times.Select(TimeOnly.Parse).ToList());

    static readonly Dictionary<string, decimal> Rates = new() { ["EUR"] = 4.25m };
    static decimal? Pln(Fare f) => Money.Pln(f.Price, f.Currency, Rates);

    [Fact]
    public void Cheapest_pair_per_city_mixing_airlines_and_airports()
    {
        var outs = new[]
        {
            F("FR", "WMI", "BGY", "2027-01-15 18:00", 120, arr: "2027-01-15 20:05"),
            F("W6", "WAW", "MXP", "2027-01-16 06:00", 90, arr: "2027-01-16 08:10"),
            F("FR", "WMI", "STN", "2027-01-16 07:00", 50, arr: "2027-01-16 08:40"),
            F("FR", "WMI", "CIA", "2027-01-16 07:00", 40),                         // no return from Rome
        };
        var backs = new[]
        {
            F("FR", "BGY", "WMI", "2027-01-18 08:00", 100),
            F("W6", "MXP", "WAW", "2027-01-17 20:00", 30, "EUR", null, "09:00", "20:00"), // PLN 127.50
            F("W6", "LTN", "WAW", "2027-01-17 12:00", 300),
            F("FR", "STN", "KRK", "2027-01-17 12:00", 10),                         // to another city
        };
        var trips = Weekend.Combine(outs, backs, "WAW", Pln);
        Assert.Equal(["MXP", "STN"], trips.Select(t => t.Out.To));
        Assert.Equal(350m, trips[1].TotalPln);               // London: out to STN, back from another airport (LTN)
        var milan = trips[0];
        // Milan: out Wizz Air PLN 90 (WAW → MXP), back Ryanair PLN 100 (BGY → WMI) – cheaper than either airline alone
        Assert.Equal(190m, milan.TotalPln);
        Assert.Equal(("W6", "FR"), (milan.Out.Airline, milan.Back.Airline));
        Assert.Equal(47.8, milan.HoursThere);                // from landing 08:10 on Saturday to departure 08:00 on Monday
    }

    [Fact]
    public void Wizz_return_uses_latest_departure_of_the_day_for_time_there()
    {
        var outs = new[] { F("W6", "WAW", "MXP", "2027-01-16 06:00", 90, arr: "2027-01-16 08:10") };
        var backs = new[] { F("W6", "MXP", "WAW", "2027-01-17 09:00", 30, "EUR", null, "09:00", "20:00") };
        var t = Assert.Single(Weekend.Combine(outs, backs, "WAW", Pln));
        Assert.Equal(217.50m, t.TotalPln);                    // PLN 90 + EUR 30 × 4.25
        Assert.Equal(35.8, t.HoursThere);                    // to the last departure 20:00 on Sunday
    }

    [Fact]
    public void Return_too_soon_after_landing_is_skipped()
    {
        var outs = new[] { F("FR", "WMI", "BTS", "2027-01-16 14:15", 66, arr: "2027-01-16 15:40") };
        var backs = new[] { F("FR", "BTS", "WMI", "2027-01-16 18:00", 60), F("FR", "BTS", "WMI", "2027-01-17 18:00", 90) };
        var t = Assert.Single(Weekend.Combine(outs, backs, "WMI", Pln));
        Assert.Equal(156m, t.TotalPln);
        Assert.Empty(Weekend.Combine(outs, backs.Take(1), "WMI", Pln));
    }

    [Fact]
    public void Unknown_currency_is_skipped()
    {
        var outs = new[] { F("W6", "WAW", "LTN", "2027-01-16 07:00", 20, "GBP") };
        var backs = new[] { F("W6", "LTN", "WAW", "2027-01-17 19:00", 100) };
        Assert.Empty(Weekend.Combine(outs, backs, "WAW", Pln));
    }

    [Fact]
    public void Trip_window_checks_dates_and_lists_months()
    {
        var today = new DateOnly(2026, 12, 15);
        var w = new TripWindow(new(2027, 1, 28), new(2027, 1, 30), new(2027, 2, 2), new(2027, 2, 4));
        Assert.Null(w.Problem(today));
        Assert.Equal([new DateOnly(2027, 1, 1), new DateOnly(2027, 2, 1)], w.Months());
        Assert.True(w.IsOut(new(2027, 1, 29)) && !w.IsOut(new(2027, 1, 31)) && w.IsBack(new(2027, 2, 4)));
        Assert.Equal(new TripWindow(new(2026, 12, 18), new(2026, 12, 19), new(2026, 12, 20), new(2026, 12, 21)), Weekend.Upcoming(today)[0].Trip);

        Assert.Equal("Powrót nie może być przed wylotem.", new TripWindow(new(2027, 1, 5), new(2027, 1, 6), new(2027, 1, 3), new(2027, 1, 7)).Problem(today)?.Pl);
        Assert.NotNull(new TripWindow(new(2027, 1, 5), new(2027, 1, 3), new(2027, 1, 6), new(2027, 1, 7)).Problem(today));    // range backwards
        Assert.NotNull(new TripWindow(new(2027, 1, 1), new(2027, 1, 9), new(2027, 1, 10), new(2027, 1, 11)).Problem(today));   // 9-day window
        Assert.NotNull(new TripWindow(new(2027, 1, 1), new(2027, 1, 2), new(2027, 2, 10), new(2027, 2, 11)).Problem(today));   // 41 days
        Assert.NotNull(new TripWindow(new(2026, 12, 1), new(2026, 12, 2), new(2026, 12, 3), new(2026, 12, 4)).Problem(today)); // past
    }

    [Fact]
    public void Day_pairs_of_a_trip_window_never_return_before_leaving()
    {
        var w = new TripWindow(new DateOnly(2027, 1, 15), new DateOnly(2027, 1, 16), new DateOnly(2027, 1, 16), new DateOnly(2027, 1, 17));
        Assert.Equal([(new DateOnly(2027, 1, 15), new DateOnly(2027, 1, 16)), (new DateOnly(2027, 1, 15), new DateOnly(2027, 1, 17)),
            (new DateOnly(2027, 1, 16), new DateOnly(2027, 1, 16)), (new DateOnly(2027, 1, 16), new DateOnly(2027, 1, 17))], w.DayPairs());
    }
}
