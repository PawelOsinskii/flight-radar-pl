namespace Domain;

/// <summary>
/// A club with its own page for search engines ("How to fly to an Inter Milan match"). Names are written by hand, because Polish
/// needs the right form: GenPl goes after "mecz" ("mecz Interu Mediolan"). TeamId – the club in the team book (Wikidata);
/// Stadium – the name the club's own fans use, when the team book has another one; Note – a line only a fan would know.
/// </summary>
public record ClubPage(string TeamId, string SlugEn, string SlugPl, string En, string Pl, string GenPl, string? Stadium = null, InBoth? Note = null);

/// <summary>A sentence in both languages.</summary>
public record InBoth(string En, string Pl);

/// <param name="ToPoland">Polish airports with a direct Ryanair or Wizz Air flight, the biggest cities first.</param>
/// <param name="Countries">Every country with direct flights (ISO → its airports), the most airports first.</param>
public record NearAirport(Airport Airport, double Km, TimeSpan Margin, IReadOnlyList<DirectFrom> ToPoland, IReadOnlyList<(string Country, IReadOnlyList<DirectFrom> From)> Countries);

/// <param name="Since">Only when the route has not started yet.</param>
public record DirectFrom(Airport Airport, IReadOnlyList<string> Airlines, DateOnly? Since);

public static class ClubPages
{
    /// <summary>Clubs fans from Poland fly to. More come when search engines have taken these in – many thin pages at once do harm.</summary>
    public static readonly IReadOnlyList<ClubPage> All =
    [
        new("Q631", "inter-milan", "inter-mediolan", "Inter Milan", "Inter Mediolan", "Interu Mediolan", Stadium: "Giuseppe Meazza",
            Note: new("Inter fans say Giuseppe Meazza, Milan fans say San Siro – it is one and the same stadium.", "Kibice Interu mówią „Giuseppe Meazza”, a kibice Milanu „San Siro”, choć to jeden i ten sam stadion.")),
        new("Q1543", "ac-milan", "ac-milan", "AC Milan", "AC Milan", "AC Milan", Stadium: "San Siro",
            Note: new("Milan fans say San Siro, Inter fans say Giuseppe Meazza – it is one and the same stadium.", "Kibice Milanu mówią „San Siro”, a kibice Interu „Giuseppe Meazza”, choć to jeden i ten sam stadion.")),
        new("Q1422", "juventus", "juventus", "Juventus", "Juventus", "Juventusu", Stadium: "Allianz Stadium"),
        new("Q2641", "napoli", "napoli", "Napoli", "Napoli", "Napoli"),
        new("Q2739", "as-roma", "as-roma", "AS Roma", "AS Roma", "Romy"),
        new("Q2609", "lazio", "lazio", "Lazio", "Lazio", "Lazio"),
        new("Q1886", "atalanta", "atalanta", "Atalanta", "Atalanta", "Atalanty", Stadium: "Stadio di Bergamo"),
        new("Q1893", "bologna", "bologna", "Bologna", "Bologna", "Bologny"),
        new("Q2052", "fiorentina", "fiorentina", "Fiorentina", "Fiorentina", "Fiorentiny"),
        new("Q1120838", "como", "como", "Como", "Como", "Como"),
        new("Q8682", "real-madrid", "real-madryt", "Real Madrid", "Real Madryt", "Realu Madryt", Stadium: "Santiago Bernabéu"),
        new("Q7156", "fc-barcelona", "fc-barcelona", "FC Barcelona", "FC Barcelona", "FC Barcelony"),
        new("Q8701", "atletico-madrid", "atletico-madryt", "Atlético Madrid", "Atlético Madryt", "Atlético Madryt", Stadium: "Metropolitano"),
        new("Q10333", "valencia", "valencia", "Valencia", "Valencia", "Valencii", Stadium: "Mestalla"),
        new("Q12297", "villarreal", "villarreal", "Villarreal", "Villarreal", "Villarrealu"),
        new("Q10329", "sevilla", "sevilla", "Sevilla", "Sevilla", "Sevilli", Stadium: "Ramón Sánchez-Pizjuán"),
        new("Q8687", "athletic-bilbao", "athletic-bilbao", "Athletic Bilbao", "Athletic Bilbao", "Athletic Bilbao", Stadium: "San Mamés"),
        new("Q8857", "malaga", "malaga", "Málaga", "Malaga", "Malagi", Stadium: "La Rosaleda"),
        new("Q1130849", "liverpool", "liverpool", "Liverpool", "Liverpool", "Liverpoolu"),
        new("Q18656", "manchester-united", "manchester-united", "Manchester United", "Manchester United", "Manchesteru United"),
        new("Q50602", "manchester-city", "manchester-city", "Manchester City", "Manchester City", "Manchesteru City"),
        new("Q9617", "arsenal", "arsenal", "Arsenal", "Arsenal", "Arsenalu"),
        new("Q9616", "chelsea", "chelsea", "Chelsea", "Chelsea", "Chelsea"),
        new("Q18741", "tottenham", "tottenham", "Tottenham", "Tottenham", "Tottenhamu"),
        new("Q18716", "newcastle-united", "newcastle-united", "Newcastle United", "Newcastle United", "Newcastle United"),
        new("Q5794", "everton", "everton", "Everton", "Everton", "Evertonu"),
        new("Q18711", "aston-villa", "aston-villa", "Aston Villa", "Aston Villa", "Aston Villi"),
        new("Q1128631", "leeds-united", "leeds-united", "Leeds United", "Leeds United", "Leeds United"),
        new("Q19593", "celtic", "celtic", "Celtic", "Celtic", "Celticu"),
        new("Q19597", "rangers", "rangers", "Rangers", "Rangers", "Glasgow Rangers"),
        new("Q15789", "bayern-munich", "bayern-monachium", "Bayern Munich", "Bayern Monachium", "Bayernu Monachium"),
        new("Q41420", "borussia-dortmund", "borussia-dortmund", "Borussia Dortmund", "Borussia Dortmund", "Borussii Dortmund", Stadium: "Signal Iduna Park"),
        new("Q104761", "bayer-leverkusen", "bayer-leverkusen", "Bayer Leverkusen", "Bayer Leverkusen", "Bayeru Leverkusen"),
        new("Q38245", "eintracht-frankfurt", "eintracht-frankfurt", "Eintracht Frankfurt", "Eintracht Frankfurt", "Eintrachtu Frankfurt", Stadium: "Deutsche Bank Park"),
        new("Q104770", "fc-koln", "fc-koln", "1. FC Köln", "1. FC Köln", "1. FC Köln", Stadium: "RheinEnergieStadion"),
        new("Q81888", "ajax", "ajax-amsterdam", "Ajax", "Ajax Amsterdam", "Ajaksu Amsterdam"),
        new("Q134241", "feyenoord", "feyenoord", "Feyenoord", "Feyenoord", "Feyenoordu"),
        new("Q11938", "psv-eindhoven", "psv-eindhoven", "PSV Eindhoven", "PSV Eindhoven", "PSV Eindhoven"),
        new("Q131499", "benfica", "benfica", "Benfica", "Benfica", "Benfiki"),
        new("Q75729", "sporting-cp", "sporting-lizbona", "Sporting CP", "Sporting Lizbona", "Sportingu Lizbona"),
        new("Q128446", "fc-porto", "fc-porto", "FC Porto", "FC Porto", "FC Porto"),
        new("Q483020", "psg", "psg", "Paris Saint-Germain", "PSG", "PSG"),
        new("Q132885", "marseille", "olympique-marsylia", "Marseille", "Olympique Marsylia", "Olympique Marsylia"),
        // the second set, 2.01.2027: search engines had taken in 82 of the first 90 pages
        new("Q704", "lyon", "olympique-lyon", "Lyon", "Olympique Lyon", "Olympique Lyon", Stadium: "Groupama Stadium"),
        new("Q19516", "lille", "lille", "Lille", "Lille", "Lille"),
        new("Q185163", "nice", "ogc-nice", "Nice", "OGC Nice", "OGC Nice"),
        new("Q180305", "monaco", "as-monaco", "AS Monaco", "AS Monaco", "AS Monaco"),
        new("Q8723", "real-betis", "real-betis", "Real Betis", "Real Betis", "Realu Betis"),
        new("Q10315", "real-sociedad", "real-sociedad", "Real Sociedad", "Real Sociedad", "Realu Sociedad"),
        new("Q2768", "torino", "torino", "Torino", "Torino", "Torino"),
        new("Q2074", "genoa", "genoa", "Genoa", "Genoa", "Genoi"),
        new("Q18747", "west-ham", "west-ham", "West Ham", "West Ham", "West Hamu"),
        new("Q19490", "nottingham-forest", "nottingham-forest", "Nottingham Forest", "Nottingham Forest", "Nottingham Forest"),
        new("Q18529", "wrexham", "wrexham", "Wrexham", "Wrexham", "Wrexhamu"),
        new("Q702455", "rb-leipzig", "rb-lipsk", "RB Leipzig", "RB Lipsk", "RB Lipsk"),
        new("Q4512", "vfb-stuttgart", "vfb-stuttgart", "VfB Stuttgart", "VfB Stuttgart", "VfB Stuttgart"),
        new("Q51974", "hamburger-sv", "hamburger-sv", "Hamburger SV", "Hamburger SV", "Hamburger SV"),
        new("Q190916", "club-brugge", "club-brugge", "Club Brugge", "Club Brugge", "Club Brugge"),
        new("Q495299", "galatasaray", "galatasaray", "Galatasaray", "Galatasaray", "Galatasaray"),
        new("Q6601875", "fenerbahce", "fenerbahce", "Fenerbahçe", "Fenerbahçe", "Fenerbahçe"),
        new("Q172567", "besiktas", "besiktas", "Beşiktaş", "Beşiktaş", "Beşiktaşu"),
        new("Q19628", "olympiacos", "olympiakos", "Olympiacos", "Olympiakos", "Olympiakosu"),
        new("Q204888", "paok", "paok", "PAOK", "PAOK", "PAOK-u"),
        new("Q173009", "red-star-belgrade", "crvena-zvezda", "Red Star Belgrade", "Crvena zvezda", "Crvenej zvezdy"),
        new("Q172803", "dinamo-zagreb", "dinamo-zagrzeb", "Dinamo Zagreb", "Dinamo Zagrzeb", "Dinama Zagrzeb"),
        new("Q188430", "fc-copenhagen", "fc-kopenhaga", "FC Copenhagen", "FC Kopenhaga", "FC Kopenhagi"),
        new("Q208396", "ferencvaros", "ferencvaros", "Ferencváros", "Ferencváros", "Ferencvárosu"),
    ];

    public const double RadiusKm = 200;
    const int MostAirports = 5;

    public static ClubPage? Find(string slug, bool pl) => All.FirstOrDefault(c => (pl ? c.SlugPl : c.SlugEn) == slug.ToLowerInvariant());
    public static string Path(ClubPage c, bool pl) => pl ? $"/pl/mecz/{c.SlugPl}" : $"/en/match/{c.SlugEn}";
    public static string ListPath(bool pl) => pl ? "/pl/mecze" : "/en/matches";
    public static string HomePath(bool pl) => pl ? "/pl/" : "/";
    /// <summary>A link to the app that keeps the language of the page ("/" alone opens in the last one used).</summary>
    public static string HomeLink(bool pl) => pl ? "/pl/" : "/?lang=en";

    /// <summary>The airports whose flights are worth asking about: the nearest ones the cheap airlines use, on the same land.</summary>
    public static IReadOnlyList<(Airport Airport, double Km)> Around(AirportBook book, Team t) =>
        MatchTravel.NearStadium(book, t.Lat, t.Lon, RadiusKm).Take(MostAirports).ToList();

    /// <summary>Joins the direct routes with the airports: by country, Poland on its own.</summary>
    public static NearAirport Airports(AirportBook book, Airport near, double km, IEnumerable<RouteLink> routes, DateOnly today)
    {
        var from = routes.Select(r => (Other: string.Equals(r.From, near.Iata, StringComparison.OrdinalIgnoreCase) ? r.To : r.From, r.Airline, r.Since))
            .Select(r => (Airport: book.Find(r.Other), r.Airline, r.Since)).Where(r => r.Airport is not null)
            .GroupBy(r => r.Airport!.Iata)
            .Select(g => new DirectFrom(g.First().Airport!, g.Select(r => Airlines.Info(Airlines.IsRyanair(r.Airline) ? "FR" : Airlines.IsWizz(r.Airline) ? "W6" : r.Airline).Name).Distinct().Order().ToList(),
                g.Any(r => !Airlines.IsNew(r.Since, today)) ? null : g.Min(r => r.Since)))
            .OrderBy(d => d.Airport.City, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.Airport.Name).ToList();
        var countries = from.GroupBy(d => d.Airport.Country).Select(g => (g.Key, (IReadOnlyList<DirectFrom>)g.ToList()))
            .OrderByDescending(c => c.Item2.Count).ThenBy(c => c.Key, StringComparer.Ordinal).ToList();
        // to the next five minutes: nobody plans 1 h 12 min
        var margin = TimeSpan.FromMinutes(Math.Ceiling(MatchTravel.Margin(km).TotalMinutes / 5) * 5);
        return new(near, km, margin, from.Where(d => d.Airport.Country == "PL").ToList(), countries);
    }

    /// <summary>The airports to show: the nearest one, and those with flights that matter to the reader.</summary>
    public static IReadOnlyList<NearAirport> Useful(IReadOnlyList<NearAirport> all, bool pl) =>
        all.Where((a, i) => i == 0 || (pl ? a.ToPoland.Count > 0 : a.Countries.Count > 0)).ToList();

    /// <summary>Where the prices on a club's page are from: readers come from many places. The club's own country is left out.</summary>
    public static IReadOnlyList<string> PricesFrom(Team t, bool pl) =>
        (pl ? new[] { "PL", "GB", "IE", "DE" } : ["GB", "IE", "DE", "PL"]).Where(c => c != Zones.Country(t.Country)).ToList();

    /// <summary>The next home match one can still plan a flight to: for a match in a day or two there are hardly any seats and no way back.</summary>
    public static Fixture? ToFlyTo(IEnumerable<Fixture> fixtures, Team t, DateTime nowUtc, int daysAhead = 3) =>
        Home(fixtures, t, nowUtc.AddDays(daysAhead), 1).FirstOrDefault();

    /// <summary>The match to fly to of every club with a page, when it is near enough for its flights to be worth looking up every day.</summary>
    public static IReadOnlyList<(Team Team, Fixture Match)> ToPrice(TeamBook teams, IReadOnlyList<Fixture> fixtures, string from, DateTime nowUtc, int days = 60) =>
        All.Select(c => teams.Find(c.TeamId)).OfType<Team>().Where(t => PricesFrom(t, true).Contains(from))
            .Select(t => (Team: t, Match: ToFlyTo(fixtures, t, nowUtc))).Where(x => x.Match is not null && x.Match.KickoffUtc < nowUtc.AddDays(days))
            .Select(x => (x.Team, x.Match!)).OrderBy(x => x.Item2.KickoffUtc).ToList();

    /// <summary>The next home matches with a known club stadium.</summary>
    public static IReadOnlyList<Fixture> Home(IEnumerable<Fixture> fixtures, Team t, DateTime nowUtc, int most = 8) =>
        fixtures.Where(f => f.HomeTeam?.Id == t.Id && f.KickoffUtc > nowUtc).OrderBy(f => f.KickoffUtc).Take(most).ToList();

    /// <summary>Other clubs worth a visit on the same trip: the nearest stadiums.</summary>
    public static IReadOnlyList<(ClubPage Club, double Km)> Close(TeamBook teams, ClubPage club, int most = 5)
    {
        if (teams.Find(club.TeamId) is not { } here) return [];
        return All.Where(c => c != club).Select(c => (Club: c, Team: teams.Find(c.TeamId))).Where(x => x.Team is not null)
            .Select(x => (x.Club, Km: Geo.Km(here.Lat, here.Lon, x.Team!.Lat, x.Team.Lon))).OrderBy(x => x.Km).Take(most).ToList();
    }
}
