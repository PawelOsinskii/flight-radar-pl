using Domain;

namespace Tests;

public class WeekendTests
{
    [Theory]
    [InlineData("2026-12-16", "2026-12-18")] // środa → ten piątek
    [InlineData("2026-12-18", "2026-12-18")] // piątek → dziś
    [InlineData("2026-12-19", "2026-12-18")] // sobota → bieżący weekend (wylot dziś)
    [InlineData("2026-12-20", "2026-12-25")] // niedziela → następny
    public void Next_weekends_start_on_friday(string today, string friday)
    {
        var w = Weekend.Upcoming(DateOnly.Parse(today), 3);
        Assert.Equal(DateOnly.Parse(friday), w[0].Friday);
        Assert.Equal(DateOnly.Parse(friday).AddDays(14), w[2].Friday);
        Assert.Equal(DayOfWeek.Monday, w[0].Monday.DayOfWeek);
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
            F("FR", "WMI", "CIA", "2027-01-16 07:00", 40),                         // brak powrotu z Rzymu
        };
        var backs = new[]
        {
            F("FR", "BGY", "WMI", "2027-01-18 08:00", 100),
            F("W6", "MXP", "WAW", "2027-01-17 20:00", 30, "EUR", null, "09:00", "20:00"), // 127,50 zł
            F("W6", "LTN", "WAW", "2027-01-17 12:00", 300),
            F("FR", "STN", "KRK", "2027-01-17 12:00", 10),                         // do innego miasta
        };
        var trips = Weekend.Combine(outs, backs, "WAW", Pln);
        Assert.Equal(["MXP", "STN"], trips.Select(t => t.Out.To));
        Assert.Equal(350m, trips[1].TotalPln);               // Londyn: tam STN, z powrotem z innego lotniska (LTN)
        var milan = trips[0];
        // Mediolan: tam Wizz Air 90 zł (WAW → MXP), z powrotem Ryanair 100 zł (BGY → WMI) – taniej niż każda linia osobno
        Assert.Equal(190m, milan.TotalPln);
        Assert.Equal(("W6", "FR"), (milan.Out.Airline, milan.Back.Airline));
        Assert.Equal(47.8, milan.HoursThere);                // od przylotu 08:10 w sobotę do wylotu 08:00 w poniedziałek
    }

    [Fact]
    public void Wizz_return_uses_latest_departure_of_the_day_for_time_there()
    {
        var outs = new[] { F("W6", "WAW", "MXP", "2027-01-16 06:00", 90, arr: "2027-01-16 08:10") };
        var backs = new[] { F("W6", "MXP", "WAW", "2027-01-17 09:00", 30, "EUR", null, "09:00", "20:00") };
        var t = Assert.Single(Weekend.Combine(outs, backs, "WAW", Pln));
        Assert.Equal(217.50m, t.TotalPln);                    // 90 zł + 30 € × 4,25
        Assert.Equal(35.8, t.HoursThere);                    // do ostatniego wylotu 20:00 w niedzielę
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
}
