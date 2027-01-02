namespace Domain;

/// <summary>A weekend: out on Friday or Saturday, back on Sunday or Monday. Earliest – a Friday that is today is too late to leave on.</summary>
public record WeekendWindow(DateOnly Friday, DateOnly? Earliest = null)
{
    public DateOnly OutFrom => Earliest is { } e && e > Friday ? e : Friday;
    public DateOnly Saturday => Friday.AddDays(1);
    public DateOnly Sunday => Friday.AddDays(2);
    public DateOnly Monday => Friday.AddDays(3);
    public TripWindow Trip => new(OutFrom, Saturday, Sunday, Monday);
}

/// <summary>Any trip: out on a day between OutFrom and OutTo, back on a day between BackFrom and BackTo.</summary>
public record TripWindow(DateOnly OutFrom, DateOnly OutTo, DateOnly BackFrom, DateOnly BackTo)
{
    public const int MaxWindowDays = 7;
    public const int MaxTripDays = 31;

    public bool IsOut(DateOnly d) => d >= OutFrom && d <= OutTo;
    public bool IsBack(DateOnly d) => d >= BackFrom && d <= BackTo;

    /// <summary>The first day of every month the trip touches (Wizz Air prices come per month).</summary>
    /// <summary>Every (outbound day, return day) pair of the window, the return not before the outbound.</summary>
    public IEnumerable<(DateOnly Out, DateOnly Back)> DayPairs()
    {
        for (var o = OutFrom; o <= OutTo; o = o.AddDays(1))
            for (var b = BackFrom; b <= BackTo; b = b.AddDays(1))
                if (b >= o) yield return (o, b);
    }

    public IReadOnlyList<DateOnly> Months()
    {
        var res = new List<DateOnly>();
        for (var m = new DateOnly(OutFrom.Year, OutFrom.Month, 1); m <= BackTo; m = m.AddMonths(1)) res.Add(m);
        return res;
    }

    /// <summary>Why the window can't be searched, or null when it is fine.</summary>
    public InBoth? Problem(DateOnly today)
    {
        if (OutTo < OutFrom || BackTo < BackFrom) return new("The end of a date range is before its start.", "Koniec zakresu dat jest przed jego początkiem.");
        if (OutTo < today) return new("Those dates have passed – pick today or later.", "Te daty już minęły – wybierz dzisiaj lub później.");
        if (BackFrom < OutFrom) return new("The return can't be before the outbound flight.", "Powrót nie może być przed wylotem.");
        if (OutTo.DayNumber - OutFrom.DayNumber >= MaxWindowDays || BackTo.DayNumber - BackFrom.DayNumber >= MaxWindowDays)
            return new($"Pick at most {MaxWindowDays} days for the outbound and for the return.", $"Wybierz najwyżej {MaxWindowDays} dni na wylot i {MaxWindowDays} dni na powrót.");
        if (BackTo.DayNumber - OutFrom.DayNumber > MaxTripDays) return new($"A trip can be at most {MaxTripDays} days long.", $"Wyjazd może trwać najwyżej {MaxTripDays} dni.");
        if (OutFrom > today.AddDays(365)) return new("Airlines sell flights at most a year ahead.", "Linie sprzedają loty najwyżej rok naprzód.");
        return null;
    }
}

/// <summary>A round trip; the airlines may differ (out with Ryanair, back with Wizz Air).</summary>
public record Trip(Fare Out, Fare Back, decimal TotalPln, double HoursThere, bool PricedTogether = false);

public static class Weekend
{
    /// <summary>The upcoming weekends, leaving tomorrow at the earliest: on Friday this one with a Saturday flight, from Saturday the next one.</summary>
    public static IReadOnlyList<WeekendWindow> Upcoming(DateOnly today, int count = 6)
    {
        var offset = ((int)DayOfWeek.Friday - (int)today.DayOfWeek + 7) % 7;
        var friday = today.AddDays(offset);
        return Enumerable.Range(0, count).Select(i => new WeekendWindow(friday.AddDays(7 * i), today.AddDays(1))).ToList();
    }

    /// <summary>Nobody gets to the airport in less time than this.</summary>
    public static readonly TimeSpan Reach = TimeSpan.FromHours(3);

    /// <summary>Only flights one can still catch; of a day with several departures (Wizz Air) the ones already gone are left out.</summary>
    public static IEnumerable<Fare> StillAhead(this IEnumerable<Fare> fares, DateTime now)
    {
        var from = now + Reach;
        foreach (var f in fares)
            if (f.Times is not { Count: > 0 } times) { if (f.Departure >= from) yield return f; }
            else if (times.Where(t => f.Day.ToDateTime(t) >= from).ToList() is { Count: > 0 } left) yield return left.Count == times.Count ? f : f with { Times = left };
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

    /// <summary>
    /// Adds return tickets priced as a whole (other airlines seen on Aviasales) to the pairs of single flights:
    /// per destination city the cheapest wins. A Wizz Air ticket from Aviasales is only a stand-in – dropped when a live Wizz Air pair exists.
    /// </summary>
    public static IReadOnlyList<Trip> WithReturnTickets(IReadOnlyList<Trip> singles, IEnumerable<RoundTrip> tickets, string origin, double minHours)
    {
        var home = Metro.Key(origin);
        var best = singles.ToDictionary(t => Metro.Key(t.Out.To));
        var liveWizz = singles.Where(t => Airlines.IsWizz(t.Out.Airline) || Airlines.IsWizz(t.Back.Airline)).Select(t => Metro.Key(t.Out.To)).ToHashSet();
        foreach (var r in tickets)
        {
            if (Metro.Key(r.Out.From) != home || Airlines.IsRyanair(r.Out.Airline)) continue;   // Ryanair prices are live already
            var city = Metro.Key(r.Out.To);
            if (Airlines.IsWizz(r.Out.Airline) && liveWizz.Contains(city)) continue;
            var hours = (r.Back.Departure - (r.Out.Arrival ?? r.Out.Departure.AddHours(2))).TotalHours;
            if (hours < minHours) continue;
            if (!best.TryGetValue(city, out var cur) || r.Price < cur.TotalPln)
                best[city] = new Trip(r.Out, r.Back, r.Price, Math.Round(hours, 1), PricedTogether: true);
        }
        return best.Values.OrderBy(t => t.TotalPln).ToList();
    }

    /// <summary>Wizz Air gives all departure times of the day – the time there counts to the latest return that day.</summary>
    static DateTime Latest(Fare f) => f.Times is { Count: > 0 } t ? f.Day.ToDateTime(t.Max()) : f.Departure;
}
