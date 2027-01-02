using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Domain;

/// <summary>
/// A club of a European top division with its home stadium (Wikidata). Country – ISO code, the UK nations as GB-ENG, GB-SCT, GB-WLS, GB-NIR.
/// Aliases – how fixture lists write the club ("Internazionale", "Man Utd").
/// </summary>
public record Team(string Id, string Name, string Country, string League, string? Venue, string? City, double Lat, double Lon,
    IReadOnlyList<string>? Aliases = null, string? NamePl = null, string? Site = null);

/// <summary>A match from a fixture list. Kickoff – UTC; KickoffKnown false when the time is not set yet (only the day).</summary>
public record Fixture(string Competition, DateTime KickoffUtc, bool KickoffKnown, string Home, string Away, string Venue,
    Team? HomeTeam, Team? AwayTeam);

/// <summary>A fixture list from fixturedownload.com (free, no key): leagues, UEFA club competitions.</summary>
public record Competition(string Slug, string Name, string? Country);

public static class Competitions
{
    /// <summary>The feeds used; Country – the league's country (helps matching), null for international competitions.</summary>
    public static readonly IReadOnlyList<Competition> All =
    [
        new("epl", "Premier League", "GB-ENG"), new("championship", "Championship", "GB-ENG"),
        new("la-liga", "La Liga", "ES"), new("serie-a", "Serie A", "IT"), new("bundesliga", "Bundesliga", "DE"),
        new("ligue-1", "Ligue 1", "FR"), new("eredivisie", "Eredivisie", "NL"), new("primeira-liga", "Primeira Liga", "PT"),
        new("scottish-premiership", "Scottish Premiership", "GB-SCT"), new("super-lig", "Süper Lig", "TR"),
        new("champions-league", "Champions League", null), new("europa-league", "Europa League", null),
        new("conference-league", "Conference League", null),   // no national teams: "Portugal" is not the club Casa de Portugal
    ];

    /// <summary>The season of a date: a season starts in July ("2026" = 2026/27).</summary>
    public static int Season(DateOnly today) => today.Month >= 7 ? today.Year : today.Year - 1;

    public static string FeedUrl(Competition c, int season) => $"https://fixturedownload.com/feed/json/{c.Slug}-{season}";
}

public static class FixtureJson
{
    /// <summary>Matches of one feed; a kickoff of exactly 00:00 (UTC or at the stadium) means "time not set yet".</summary>
    public static List<Fixture> Parse(string json, Competition c, TeamBook teams)
    {
        var list = new List<Fixture>();
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;
        foreach (var m in doc.RootElement.EnumerateArray())
        {
            if (!DateTime.TryParse(m.GetProperty("DateUtc").GetString(), CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var at)) continue;
            var home = m.GetProperty("HomeTeam").GetString() ?? "";
            var away = m.GetProperty("AwayTeam").GetString() ?? "";
            var venue = (m.TryGetProperty("Location", out var l) ? l.GetString() : null)?.Trim() ?? "";
            if (home.Length == 0 || away.Length == 0) continue;
            // Cardiff, Swansea and Wrexham play in the English leagues
            Team? Club(string name, string? ground) => teams.Match(name, ground, c.Country) ?? (c.Country == "GB-ENG" ? teams.Match(name, ground, "GB-WLS") : null);
            var (h, g) = (Club(home, venue), Club(away, null));
            // some leagues mean midnight where the match is played (23:00 UTC in France)
            var known = at.TimeOfDay != TimeSpan.Zero && ((c.Country ?? h?.Country) is not { } land || Zones.ToLocal(at, land).TimeOfDay != TimeSpan.Zero);
            list.Add(new Fixture(c.Name, at, known, home, away, venue, h, g));
        }
        return list;
    }
}

/// <summary>Clubs with their stadiums; finds a club by the name a fixture list uses.</summary>
public sealed class TeamBook
{
    readonly Dictionary<string, Team> byId;
    readonly Dictionary<string, List<Team>> byAlias = new(StringComparer.Ordinal);

    public TeamBook(IEnumerable<Team> teams)
    {
        byId = teams.GroupBy(t => t.Id).ToDictionary(g => g.Key, g => g.First());
        foreach (var t in byId.Values)
            foreach (var a in (t.Aliases ?? []).Append(t.Name))
            {
                var key = Text.Normalize(a);
                if (!byAlias.TryGetValue(key, out var list)) byAlias[key] = list = [];
                if (!list.Contains(t)) list.Add(t);
            }
    }

    public IReadOnlyCollection<Team> All => byId.Values;
    public Team? Find(string? id) => id is null ? null : byId.GetValueOrDefault(id);

    /// <param name="sites">The clubs' official sites (id → address, from Wikidata): where match tickets are sold.</param>
    public static TeamBook FromJson(string json, string? sites = null)
    {
        var teams = JsonSerializer.Deserialize<List<Team>>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];
        var of = sites is null ? [] : JsonSerializer.Deserialize<Dictionary<string, string>>(sites) ?? [];
        return new(teams.Select(t => of.TryGetValue(t.Id, out var s) ? t with { Site = s } : t));
    }

    // words that say nothing about which club it is
    static readonly HashSet<string> Filler =
    [
        "fc", "afc", "cf", "ac", "as", "ss", "ssc", "sc", "sv", "fk", "sk", "bk", "if", "ff", "cd", "ud", "rcd", "rc", "sd", "ca",
        "club", "calcio", "de", "del", "the", "football", "futbol", "united", "city", "a", "of", "spor", "kulubu", "jk", "fsv", "tsv",
        "vfb", "vfl", "tsg", "sl", "cp", "hsc", "ogc", "losc", "estac", "athletic", "kv", "krc", "rsc",
    ];

    static List<string> Words(string? s) =>
        Regex.Split(Text.Normalize(s), "[^a-z0-9]+").Where(w => w.Length > 0 && !Filler.Contains(w) && !Regex.IsMatch(w, "^(18|19|20)\\d\\d$")).ToList();

    /// <summary>How well two names agree, 0–1: shared words, also shortened ones ("Nott'm" ~ "Nottingham").</summary>
    static double Similar(string? a, string? b)
    {
        var (x, y) = (Words(a), Words(b));
        return Shared(x, y) / Math.Max(1, Math.Min(x.Count, y.Count));
    }

    // words that do tell clubs of one city apart: Dundee and Dundee United, Manchester City and Manchester United
    static readonly HashSet<string> Telling = ["united", "city", "athletic"];

    /// <summary>The same, but every word of both names counts: "Paris Saint-Germain" is less like "Paris FC" than like "Paris Saint-Germain FC".</summary>
    static double Whole(string? a, string? b)
    {
        var (x, y) = (All(a), All(b));
        return Shared(x, y) / Math.Max(1, Math.Max(x.Count, y.Count));
        static List<string> All(string? s) => [.. Words(s).Where(w => w.Length > 1), .. Regex.Split(Text.Normalize(s), "[^a-z0-9]+").Where(Telling.Contains)];
    }

    /// <summary>How a name agrees with a club: one of its exact names; the shared words (0–1) of the shorter name; the same when every word of both counts.</summary>
    public (bool Exact, double Alike, double Whole) Likeness(string name, Team t)
    {
        var names = (t.Aliases ?? []).Append(t.Name).ToList();
        return (byAlias.TryGetValue(Text.Normalize(name), out var list) && list.Contains(t), names.Max(n => Similar(name, n)), names.Max(n => Whole(name, n)));
    }

    /// <summary>Only the town is the same: "Vardar Skopje" is not "FK Skopje".</summary>
    public static bool OnlyTown(string name, Team t)
    {
        var (town, club) = (Words(t.City), Words(t.Name));
        var words = Words(name);
        return words.Any(w => w.Length >= 4 && !town.Contains(w) && Shared([w], club) == 0) && !words.Any(w => !town.Contains(w) && Shared([w], club) > 0);
    }

    static double Shared(List<string> x, List<string> y)
    {
        double hit = 0;
        foreach (var w in x)
            if (y.Contains(w)) hit += 1;
            else if (w.Length >= 3 && y.Any(v => v.Length >= 3 && (v.StartsWith(w) || w.StartsWith(v)))) hit += 0.8;
        return hit;
    }

    /// <summary>
    /// The club a fixture list means: an exact alias first, then the best name match (in the league's country when known),
    /// with the stadium name as a second clue. Null when nothing matches well enough – better no stadium than a wrong one.
    /// </summary>
    public Team? Match(string name, string? venue, string? country)
    {
        // an exact name – of a club in the league's country when the league has one; a name two clubs share needs that country
        if (byAlias.TryGetValue(Text.Normalize(name), out var exact))
        {
            var fit = country is null ? exact : exact.Where(t => t.Country == country).ToList();
            if (fit.Count == 1) return fit[0];
        }
        Team? best = null;
        double top = 0, rank = double.MinValue;
        foreach (var t in byId.Values)
        {
            if (country is not null && t.Country != country) continue;
            var s = Similar(name, t.Name);
            var place = venue is { Length: > 0 } && t.Venue is not null ? Similar(venue, t.Venue) : 0;
            s = Math.Max(s, 0.9 * place + (s > 0 ? 0.1 : 0));
            // a tie goes to the right stadium ("Arsenal": Arsenal F.C. and FC Arsenal Dzerzhinsk), then to the name that agrees as a whole
            var r = s + 0.02 * place + 0.01 * (t.Aliases ?? []).Append(t.Name).Max(n => Whole(name, n));
            if (s > 0 && r > rank) (top, rank, best) = (s, r, t);
        }
        return top >= 0.99 ? best : null;
    }
}
