using System.Text.Json;
using System.Text.RegularExpressions;

namespace Domain;

/// <summary>
/// A second fixture list with far more leagues, fetched once a day from an address in the settings. It gives every club under one id and most
/// matches with the stadium's position, so a club is ours only when both the name and the place agree – an uncertain one is left out.
/// </summary>
public static partial class ExtraFixtures
{
    /// <param name="C">Competition; L – its country, empty or "EU" when international; T – is the time set; Hid, Aid – the clubs' ids in that list; V – stadium.</param>
    public sealed record Row(string C, string L, DateTime K, bool T, string Hid, string H, string Aid, string A, string? V, double? Lat, double? Lon);

    /// <summary>What is kept of a match: our clubs by their ids (null – a club we do not have).</summary>
    public sealed record Slim(string C, DateTime K, bool T, string H, string A, string? V, string? Home, string? Away);

    /// <summary>The list is ready in the morning; before that yesterday's is still the newest.</summary>
    public static readonly TimeSpan Ready = new(6, 30, 0);
    public static DateTime LastReady(DateTime local) => local.TimeOfDay >= Ready ? local.Date + Ready : local.Date.AddDays(-1) + Ready;

    const double SameGround = 3, Nearby = 1, Elsewhere = 10;   // km

    // names of the list no rule would join with ours; the ground still has to agree
    static readonly Dictionary<string, string> Known = new()
    {
        ["QPR"] = "Queens Park Rangers F.C.", ["Olympiakos Piraeus"] = "Olympiacos F.C.", ["Guimaraes"] = "Vitória S.C.", ["St. Truiden"] = "Sint-Truidense V.V.", ["Waasland-Beveren"] = "Sportkring Beveren",
        ["Brondby"] = "Brøndby IF", ["Sonderjyske"] = "Sønderjyske Fodbold", ["HJK Helsinki"] = "Helsingin Jalkapalloklubi", ["KuPS"] = "Kuopion Palloseura", ["SJK Seinajoki"] = "Seinäjoen Jalkapallokerho",
        ["HamKam"] = "Hamarkameratene", ["Breidablik"] = "Breiðablik men's football", ["FH hafnarfjordur"] = "Fimleikafélag Hafnarfjarðar", ["IA Akranes"] = "Íþróttabandalag Akraness",
        ["IBV Vestmannaeyjar"] = "Íþróttabandalag Vestmannaeyja", ["Kaspiy"] = "Kaspii Aqtau", ["Qabala"] = "Gabala FC", ["BVSC"] = "Budapesti VSC",
    };

    static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    /// <summary>The list as it comes → the matches of our clubs. Matches played far from the home club's ground (finals, neutral places) are left out: the trip leads to the ground.</summary>
    public static List<Slim> Read(string json, TeamBook teams)
    {
        var rows = (JsonSerializer.Deserialize<List<Row>>(json, Web) ?? []).Where(r => r is { H.Length: > 0, A.Length: > 0, Hid: not null, Aid: not null }).ToList();
        var ours = Clubs(rows, teams);
        var list = new List<Slim>();
        foreach (var r in rows)
        {
            var (home, away) = (ours.GetValueOrDefault((r.Hid, r.H)), ours.GetValueOrDefault((r.Aid, r.A)));
            if (home is null && away is null) continue;
            if (home is not null && (r.Lat is { } lat && r.Lon is { } lon ? Geo.Km(lat, lon, home.Lat, home.Lon) > Elsewhere : r.C.Contains("Friendl", StringComparison.OrdinalIgnoreCase))) continue;
            list.Add(new(r.C.StartsWith("UEFA ") ? r.C[5..] : r is { C: "FA Cup", L: "GB-SCT" } ? "Scottish Cup" : r.C.Trim(), DateTime.SpecifyKind(r.K, DateTimeKind.Utc), r.T, r.H, r.A, r.V, home?.Id, away?.Id));
        }
        return OwnLeague(list);
    }

    /// <summary>
    /// A club plays one league. When nearly all opponents in one are ours and in another most are not, the other is somebody else's: a small club
    /// with a like name on the same ground ("Galata" at Galatasaray's). Cups, where everybody meets everybody, are not judged.
    /// </summary>
    static List<Slim> OwnLeague(List<Slim> list)
    {
        var at = list.Where(m => !Cup().IsMatch(m.C)).SelectMany(m => new[] { (Club: m.Home, m.C, Known: m.Away is not null), (Club: m.Away, m.C, Known: m.Home is not null) }).Where(x => x.Club is not null)
            .GroupBy(x => (Club: x.Club!, x.C)).ToDictionary(g => g.Key, g => g.Average(x => x.Known ? 1.0 : 0));
        var sure = at.Where(x => x.Value >= 0.8).Select(x => x.Key.Club).ToHashSet();
        bool Strange(string? club, string c) => club is not null && sure.Contains(club) && at.TryGetValue((club, c), out var share) && share < 0.5;
        return list.Where(m => !Strange(m.Home, m.C) && !Strange(m.Away, m.C)).ToList();
    }

    [GeneratedRegex(@"cup|copa|coppa|pokal|coupe|ta[cç]a|kupa|puchar|poh[aá]r|beker|shield|trophy|champions league|europa league|conference league|friendl", RegexOptions.IgnoreCase)]
    private static partial Regex Cup();

    /// <summary>
    /// Which club of ours each club of the list is, the best pair first. One id of the list may hide two clubs (a club and its second team), so every name is
    /// checked on its own; a club of ours takes the names of one id only.
    /// </summary>
    public static Dictionary<(string Id, string Name), Team> Clubs(IReadOnlyList<Row> rows, TeamBook teams)
    {
        var pairs = new List<((string Id, string Name) Key, Team Team, double Score)>();
        foreach (var club in rows.SelectMany(r => new[] { (Id: r.Hid, Name: r.H, Row: r, Home: true), (Id: r.Aid, Name: r.A, Row: r, Home: false) }).GroupBy(x => (x.Id, x.Name)))
        {
            var name = club.Key.Name;
            var land = club.Where(x => x.Row.L is not ("" or "EU")).GroupBy(x => x.Row.L).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
            var ground = club.Where(x => x.Home && x.Row is { Lat: not null, Lon: not null }).GroupBy(x => (Lat: x.Row.Lat!.Value, Lon: x.Row.Lon!.Value)).OrderByDescending(g => g.Count()).Select(g => ((double Lat, double Lon)?)g.Key).FirstOrDefault();
            foreach (var t in teams.All)
            {
                // Welsh clubs play in the English leagues
                var abroad = land is not null && t.Country != land;
                if (abroad && !(land == "GB-ENG" && t.Country == "GB-WLS") || Second().IsMatch(name) != Second().IsMatch(t.Name)) continue;
                var km = ground is { } g ? Geo.Km(g.Lat, g.Lon, t.Lat, t.Lon) : (double?)null;
                if ((land is null || abroad) && km is not <= SameGround) continue;
                var (exact, alike, whole) = teams.Likeness(name, t);
                exact |= Known.GetValueOrDefault(name) == t.Name;
                if (!exact && TeamBook.OnlyTown(name, t)) continue;
                var same = km is null ? exact : exact && km <= 40 || alike >= 0.99 && km <= SameGround || alike >= 0.5 && whole >= 0.3 && km <= Nearby;
                if (same) pairs.Add((club.Key, t, (exact ? 2 : 0) + whole + (km is <= SameGround ? 0.5 : 0)));
            }
        }
        var found = new Dictionary<(string Id, string Name), Team>();
        var taken = new Dictionary<string, string>();
        foreach (var p in pairs.OrderByDescending(p => p.Score).ThenBy(p => p.Key.Id, StringComparer.Ordinal).ThenBy(p => p.Key.Name, StringComparer.Ordinal))
            if (!found.ContainsKey(p.Key) && (taken.TryAdd(p.Team.Id, p.Key.Id) || taken[p.Team.Id] == p.Key.Id)) found[p.Key] = p.Team;
        return found;
    }

    [GeneratedRegex(@"(?:\s(?:II|III|B|C|2|3)|\bU-?\d\d|\bReserves?|\bAmateure)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex Second();

    /// <summary>
    /// Both lists as one. A match in both stays under the name it had and takes the newer date and time; the closest dates of the same two clubs go together
    /// (a league plays some pairs twice). The rest of the second list is added.
    /// </summary>
    public static List<Fixture> Merge(IReadOnlyList<Fixture> basic, IReadOnlyList<Slim> extra, TeamBook teams)
    {
        var byPair = extra.Select((e, i) => (e, i)).Where(x => x.e is { Home: not null, Away: not null }).ToLookup(x => (x.e.Home!, x.e.Away!));
        var close = basic.SelectMany((b, n) => b is { HomeTeam: { } h, AwayTeam: { } a } ? byPair[(h.Id, a.Id)].Select(x => (n, x.i, Days: Math.Abs((x.e.K - b.KickoffUtc).TotalDays))) : []).Where(x => x.Days <= 60).OrderBy(x => x.Days);
        var (used, partner) = (new HashSet<int>(), new Dictionary<int, int>());
        foreach (var x in close)
            if (!partner.ContainsKey(x.n) && used.Add(x.i)) partner[x.n] = x.i;
        // the same two clubs on the same day with the home side swapped: one match, and the second list is the newer one
        bool Swapped(Fixture b, int n) => !partner.ContainsKey(n) && b is { HomeTeam: { } h, AwayTeam: { } a } && byPair[(a.Id, h.Id)].Any(x => Math.Abs((x.e.K - b.KickoffUtc).TotalHours) < 24);
        var list = basic.Select((b, n) => Swapped(b, n) ? null : !partner.TryGetValue(n, out var i) ? b
            : extra[i].T || !b.KickoffKnown ? b with { KickoffUtc = extra[i].K, KickoffKnown = extra[i].T } : b).OfType<Fixture>().ToList();
        foreach (var (e, i) in extra.Select((e, i) => (e, i)))
        {
            if (used.Contains(i)) continue;
            var (home, away) = (teams.Find(e.Home), teams.Find(e.Away));
            // one of the clubs is not ours: the same day and the other club tell that the first list has it
            if ((home is null || away is null) && basic.Any(b => Math.Abs((b.KickoffUtc - e.K).TotalHours) < 24 && (home is not null ? b.HomeTeam?.Id == home.Id : b.AwayTeam?.Id == away?.Id))) continue;
            list.Add(new Fixture(e.C, e.K, e.T, e.H, e.A, e.V ?? "", home, away));
        }
        return list.OrderBy(f => f.KickoffUtc).ToList();
    }
}
