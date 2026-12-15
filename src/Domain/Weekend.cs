namespace Domain;

/// <summary>A weekend: out on Friday or Saturday, back on Sunday or Monday.</summary>
public record WeekendWindow(DateOnly Friday)
{
    public DateOnly Saturday => Friday.AddDays(1);
    public DateOnly Sunday => Friday.AddDays(2);
    public DateOnly Monday => Friday.AddDays(3);
}

/// <summary>A round trip; the airlines may differ (out with Ryanair, back with Wizz Air).</summary>
public record Trip(Fare Out, Fare Back, decimal TotalPln, double HoursThere);

public static class Weekend
{
    /// <summary>The upcoming weekends. On Saturday – still the current one (fly today), from Sunday – the next one.</summary>
    public static IReadOnlyList<WeekendWindow> Upcoming(DateOnly today, int count = 6)
    {
        var offset = ((int)DayOfWeek.Friday - (int)today.DayOfWeek + 7) % 7;
        var friday = today.DayOfWeek == DayOfWeek.Saturday ? today.AddDays(-1) : today.AddDays(offset);
        return Enumerable.Range(0, count).Select(i => new WeekendWindow(friday.AddDays(7 * i))).ToList();
    }

    /// <summary>
    /// Pairs outbound flights (from the origin city) with return flights (back to the same city, from the same destination city),
    /// also across airlines and different airports of a city. The return must be at least minHours after arrival.
    /// The cheapest pair per destination is kept; the result is sorted cheapest first.
    /// </summary>
    public static IReadOnlyList<Trip> Combine(IEnumerable<Fare> outs, IEnumerable<Fare> backs, string origin,
        Func<Fare, decimal?> pln, double minHours = 6)
    {
        var home = Metro.Key(origin);
        var backsByCity = backs.Where(b => Metro.Key(b.To) == home)
            .GroupBy(b => Metro.Key(b.From)).ToDictionary(g => g.Key, g => g.ToList());
        var res = new List<Trip>();
        foreach (var group in outs.Where(o => Metro.Key(o.From) == home).GroupBy(o => Metro.Key(o.To)))
        {
            if (!backsByCity.TryGetValue(group.Key, out var options)) continue;
            Trip? best = null;
            foreach (var o in group)
            {
                if (pln(o) is not { } po) continue;
                var landed = o.Arrival ?? o.Departure.AddHours(2);
                foreach (var b in options)
                {
                    var hours = (Latest(b) - landed).TotalHours;
                    if (hours < minHours || pln(b) is not { } pb) continue;
                    var total = po + pb;
                    if (best is null || total < best.TotalPln) best = new Trip(o, b, total, Math.Round(hours, 1));
                }
            }
            if (best is not null) res.Add(best);
        }
        return res.OrderBy(t => t.TotalPln).ToList();
    }

    /// <summary>Wizz Air gives all departure times of the day – the time there counts to the latest return that day.</summary>
    static DateTime Latest(Fare f) => f.Times is { Count: > 0 } t ? f.Day.ToDateTime(t.Max()) : f.Departure;
}
