namespace Domain;

/// <summary>The few matches of the next weeks most people would travel for – shown to a visitor who has not picked a club yet.</summary>
public static class HotMatches
{
    /// <summary>Days ahead: time enough to buy a flight and a ticket; the later ones only when the near ones are too few.</summary>
    public const int From = 3, Near = 21, Far = 45;

    /// <summary>They are two-day trips: there on match day, home the day after – so the kickoff has to leave time for a morning flight.</summary>
    public static readonly TimeSpan Earliest = TimeSpan.FromHours(14);

    // Wikidata ids of the clubs known all over Europe: 3 – the best known, 2 – known well
    static readonly Dictionary<string, int> Fame = new()
    {
        ["Q8682"] = 3, ["Q7156"] = 3, ["Q15789"] = 3, ["Q1130849"] = 3, ["Q18656"] = 3, ["Q50602"] = 3, ["Q9617"] = 3, ["Q9616"] = 3, ["Q483020"] = 3, ["Q1422"] = 3, ["Q631"] = 3, ["Q1543"] = 3,
        ["Q8701"] = 2, ["Q41420"] = 2, ["Q18741"] = 2, ["Q2641"] = 2, ["Q2739"] = 2, ["Q2609"] = 2, ["Q81888"] = 2, ["Q134241"] = 2, ["Q11938"] = 2, ["Q128446"] = 2, ["Q131499"] = 2, ["Q75729"] = 2,
        ["Q19593"] = 2, ["Q19597"] = 2, ["Q495299"] = 2, ["Q6601875"] = 2, ["Q172567"] = 2, ["Q132885"] = 2, ["Q8687"] = 2, ["Q10329"] = 2, ["Q8723"] = 2, ["Q18716"] = 2, ["Q5794"] = 2, ["Q32494"] = 2,
    };

    static readonly HashSet<(string, string)> Rivals =
    [
        .. new[]
        {
            ("Q8682", "Q7156"), ("Q8682", "Q8701"), ("Q10329", "Q8723"), ("Q631", "Q1543"), ("Q631", "Q1422"), ("Q2739", "Q2609"), ("Q18656", "Q1130849"), ("Q18656", "Q50602"), ("Q1130849", "Q5794"),
            ("Q9617", "Q18741"), ("Q15789", "Q41420"), ("Q41420", "Q32494"), ("Q483020", "Q132885"), ("Q81888", "Q134241"), ("Q81888", "Q11938"), ("Q134241", "Q11938"), ("Q131499", "Q75729"),
            ("Q131499", "Q128446"), ("Q19593", "Q19597"), ("Q495299", "Q6601875"), ("Q495299", "Q172567"), ("Q6601875", "Q172567"),
        }.SelectMany(p => new[] { p, (p.Item2, p.Item1) }),
    ];

    /// <summary>How much a match draws; 0 – not one to show.</summary>
    static int Heat(Fixture f)
    {
        if (f.HomeTeam is not { } h || f.AwayTeam is not { } a || !Fame.TryGetValue(h.Id, out var x) || !Fame.TryGetValue(a.Id, out var y)) return 0;
        return x + y + (Rivals.Contains((h.Id, a.Id)) ? 4 : 0) + (f.Competition == "Champions League" ? 1 : 0);
    }

    static string Land(string country) => country.Split('-')[0];

    /// <summary>
    /// At most <paramref name="count"/> matches, by date. Only with a set kickoff in the afternoon or evening; no club twice; each in another country while there
    /// is a choice; none in the country the visitor flies from.
    /// </summary>
    public static List<Fixture> Pick(IEnumerable<Fixture> fixtures, DateTime nowUtc, string? flyFrom, int count = 3)
    {
        var good = fixtures.Where(f => f.KickoffKnown && f.KickoffUtc >= nowUtc.AddDays(From) && f.KickoffUtc <= nowUtc.AddDays(Far) && Heat(f) > 0
                && Zones.ToLocal(f.KickoffUtc, Land(f.HomeTeam!.Country)).TimeOfDay >= Earliest
                && !string.Equals(Land(f.HomeTeam!.Country), flyFrom, StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f.KickoffUtc > nowUtc.AddDays(Near)).ThenByDescending(Heat).ThenBy(f => f.KickoffUtc).ToList();
        var picked = new List<Fixture>();
        foreach (var otherLand in new[] { true, false })
            foreach (var f in good)
            {
                if (picked.Count == count) break;
                if (picked.Any(p => Clubs(p).Intersect(Clubs(f)).Any() || otherLand && Land(p.HomeTeam!.Country) == Land(f.HomeTeam!.Country))) continue;
                picked.Add(f);
            }
        return picked.OrderBy(f => f.KickoffUtc).ToList();

        static string[] Clubs(Fixture f) => [f.HomeTeam!.Id, f.AwayTeam!.Id];
    }
}
