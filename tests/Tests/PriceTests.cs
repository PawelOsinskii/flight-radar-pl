using Domain;

namespace Tests;

public class PriceTests
{
    static readonly decimal[] Ten = [100, 120, 140, 160, 180, 200, 220, 240, 260, 280];

    [Fact]
    public void Stats_with_median_and_quartiles()
    {
        var s = Prices.Stats(Ten)!;
        Assert.Equal((10, 100m, 280m), (s.Count, s.Min, s.Max));
        Assert.Equal(190m, s.Median);
        Assert.Equal(145m, s.P25);
        Assert.Equal(235m, s.P75);
        Assert.Null(Prices.Stats([]));
        Assert.Equal(99m, Prices.Stats([99m])!.Median);
    }

    [Theory]
    [InlineData(95, Verdict.Great, 100)]
    [InlineData(130, Verdict.Great, 80)]
    [InlineData(170, Verdict.Good, 60)]
    [InlineData(200, Verdict.Typical, 40)]
    [InlineData(250, Verdict.Expensive, 20)]
    [InlineData(300, Verdict.Expensive, 0)]
    public void Rating_says_how_good_a_price_is(decimal price, Verdict verdict, int cheaperThan)
    {
        var r = Prices.Rate(price, Ten);
        Assert.Equal((verdict, cheaperThan), (r.Verdict, r.CheaperThan));
        Assert.Equal(190m, r.Stats!.Median);
    }

    [Fact]
    public void Too_few_prices_to_rate()
    {
        var r = Prices.Rate(50, [100, 120, 140]);
        Assert.Equal(Verdict.Unknown, r.Verdict);
        Assert.Equal(3, r.Stats!.Count);
    }

    [Fact]
    public void Comparable_prices_same_city_route_within_30_days_latest_observation_per_day()
    {
        var day = new DateOnly(2027, 1, 16);
        var t1 = Fixture.Now.AddDays(-5);
        var t2 = Fixture.Now;
        PriceSample S(string from, string to, int dayShift, decimal pln, DateTimeOffset at, string airline = "FR") =>
            new(airline, Metro.Key(from), Metro.Key(to), day.AddDays(dayShift), pln, at);
        var samples = new[]
        {
            S("WMI", "BGY", 0, 300, t1), S("WMI", "BGY", 0, 150, t2),   // the same day – the newer one counts (150)
            S("WAW", "MXP", 3, 200, t2),                                    // inne lotniska tych samych miast
            S("WAW", "BGY", 0, 180, t2, "W6"),                              // inna linia tego dnia – osobno
            S("WMI", "BGY", 31, 999, t2),                                   // poza oknem 30 dni
            S("BGY", "WMI", 0, 999, t2),                                    // odwrotny kierunek
            S("WMI", "STN", 0, 999, t2),                                    // inne miasto
        };
        Assert.Equal([150m, 180m, 200m], Prices.Comparable(samples, "WAW", "MXP", day).Order().ToArray());
    }

    [Fact]
    public void Foreign_currency_to_pln_by_nbp_rate()
    {
        var rates = new Dictionary<string, decimal> { ["EUR"] = 4.2512m };
        Assert.Equal(42.51m, Money.Pln(10, "EUR", rates));
        Assert.Equal(10m, Money.Pln(10, "pln", rates));
        Assert.Null(Money.Pln(10, "GBP", rates));
    }
}
