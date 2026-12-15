namespace Domain;

/// <summary>Zaobserwowana cena (zł) jednego dnia lotu na trasie między miastami (klucze Metro).</summary>
public record PriceSample(string Airline, string FromKey, string ToKey, DateOnly Day, decimal Pln, DateTimeOffset ObservedAt);

public record PriceStats(int Count, decimal Min, decimal P25, decimal Median, decimal P75, decimal Max);

public enum Verdict { Unknown, Great, Good, Typical, Expensive }

/// <summary>Ocena ceny: CheaperThan – w ilu procentach zaobserwowanych cen ta jest niższa.</summary>
public record PriceRating(Verdict Verdict, int CheaperThan, PriceStats? Stats);

public static class Prices
{
    /// <summary>Najmniej cen, od których ocena ma sens.</summary>
    public const int MinSamples = 8;

    /// <summary>Okno dni wokół daty lotu, z którego bierzemy ceny do porównania.</summary>
    public const int WindowDays = 30;

    public static PriceStats? Stats(IEnumerable<decimal> prices)
    {
        var s = prices.Where(p => p > 0).OrderBy(p => p).ToList();
        if (s.Count == 0) return null;
        return new PriceStats(s.Count, s[0], Percentile(s, 0.25), Percentile(s, 0.5), Percentile(s, 0.75), s[^1]);
    }

    /// <summary>Percentyl z interpolacją liniową, zaokrąglony do grosza; lista posortowana rosnąco.</summary>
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
    /// Ceny do porównania: ta sama trasa (miasto → miasto), dni lotu ±30 dni od daty; z kilku obserwacji tego samego dnia
    /// i linii liczy się najnowsza (cena sprzed tygodnia nie waży tyle co dzisiejsza, ale nie dubluje dnia).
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
