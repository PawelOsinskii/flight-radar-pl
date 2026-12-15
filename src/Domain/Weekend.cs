namespace Domain;

/// <summary>Weekend: wylot w piątek albo sobotę, powrót w niedzielę albo poniedziałek.</summary>
public record WeekendWindow(DateOnly Friday)
{
    public DateOnly Saturday => Friday.AddDays(1);
    public DateOnly Sunday => Friday.AddDays(2);
    public DateOnly Monday => Friday.AddDays(3);
}

/// <summary>Wyjazd tam i z powrotem; linie mogą być różne (tam Ryanair, z powrotem Wizz Air).</summary>
public record Trip(Fare Out, Fare Back, decimal TotalPln, double HoursThere);

public static class Weekend
{
    /// <summary>Najbliższe weekendy. W sobotę – jeszcze bieżący (wylot dziś), od niedzieli – następny.</summary>
    public static IReadOnlyList<WeekendWindow> Upcoming(DateOnly today, int count = 6)
    {
        var offset = ((int)DayOfWeek.Friday - (int)today.DayOfWeek + 7) % 7;
        var friday = today.DayOfWeek == DayOfWeek.Saturday ? today.AddDays(-1) : today.AddDays(offset);
        return Enumerable.Range(0, count).Select(i => new WeekendWindow(friday.AddDays(7 * i))).ToList();
    }

    /// <summary>
    /// Łączy loty tam (z miasta startu) z lotami z powrotem (do tego samego miasta, z tego samego miasta docelowego),
    /// także różnymi liniami i z różnych lotnisk miasta. Powrót musi być co najmniej minHours po przylocie.
    /// Dla każdego kierunku zostaje najtańsza para; wynik od najtańszego.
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

    /// <summary>Wizz Air podaje wszystkie godziny dnia – do pobytu liczymy najpóźniejszy powrót tego dnia.</summary>
    static DateTime Latest(Fare f) => f.Times is { Count: > 0 } t ? f.Day.ToDateTime(t.Max()) : f.Departure;
}
