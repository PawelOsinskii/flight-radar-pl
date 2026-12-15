namespace Domain;

/// <summary>An observed price (PLN) for one flight day on a city-to-city route (Metro keys).</summary>
public record PriceSample(string Airline, string FromKey, string ToKey, DateOnly Day, decimal Pln, DateTimeOffset ObservedAt);

public record PriceStats(int Count, decimal Min, decimal P25, decimal Median, decimal P75, decimal Max);

public enum Verdict { Unknown, Great, Good, Typical, Expensive }

/// <summary>A price rating: CheaperThan – the share (%) of observed prices this one is lower than.</summary>
public record PriceRating(Verdict Verdict, int CheaperThan, PriceStats? Stats);

public static class Prices
{
    /// <summary>The fewest prices for a rating to make sense.</summary>
    public const int MinSamples = 8;

    /// <summary>The window of days around the flight date that comparable prices come from.</summary>
    public const int WindowDays = 30;

    public static PriceStats? Stats(IEnumerable<decimal> prices)
    {
        var s = prices.Where(p => p > 0).OrderBy(p => p).ToList();
        if (s.Count == 0) return null;
        return new PriceStats(s.Count, s[0], Percentile(s, 0.25), Percentile(s, 0.5), Percentile(s, 0.75), s[^1]);
    }

    /// <summary>A percentile with linear interpolation, rounded to 0.01; the list is sorted ascending.</summary>
    public static decimal Percentile(IReadOnlyList<decimal> sorted, double p)
    {
        if (sorted.Count == 1) return sorted[0];
        var pos = (sorted.Count - 1) * p;
        var lo = (int)Math.Floor(pos);
        var hi = Math.Min(lo + 1, sorted.Count - 1);
        var v = sorted[lo] + (sorted[hi] - sorted[lo]) * (decimal)(pos - lo);
        return Math.Round(v, 2);
    }

    /// <summary>
    /// Comparable prices: the same route (city → city), flight days within ±30 days of the date; of several observations of the same day
    /// and airline the newest one counts (an older price must not count twice for the same day).
    /// </summary>
    public static IReadOnlyList<decimal> Comparable(IEnumerable<PriceSample> samples, string from, string to, DateOnly day)
    {
        var f = Metro.Key(from);
        var t = Metro.Key(to);
        return samples
            .Where(s => s.FromKey == f && s.ToKey == t && Math.Abs(s.Day.DayNumber - day.DayNumber) <= WindowDays)
            .GroupBy(s => (s.Airline, s.Day))
            .Select(g => g.MaxBy(s => s.ObservedAt)!.Pln)
            .ToList();
    }

    public static PriceRating Rate(decimal price, IReadOnlyCollection<decimal> comparable)
    {
        var stats = Stats(comparable);
        if (stats is null || stats.Count < MinSamples) return new PriceRating(Verdict.Unknown, 0, stats);
        var cheaperThan = (int)Math.Round(100.0 * comparable.Count(p => p > price) / comparable.Count);
        var verdict = cheaperThan >= 80 ? Verdict.Great
            : cheaperThan >= 55 ? Verdict.Good
            : price > stats.P75 ? Verdict.Expensive
            : Verdict.Typical;
        return new PriceRating(verdict, cheaperThan, stats);
    }
}
