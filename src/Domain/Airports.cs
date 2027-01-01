namespace Domain;

/// <summary>
/// An airport. City and Name in English (as the airlines write them, keeping diacritics from OurAirports where the names match);
/// CityPl and NamePl – Polish names from the Polish airline sites, used only for search ("walencja" finds Valencia).
/// </summary>
/// Listed – on the Ryanair / Wizz Air airport lists (the airports shown in the picker before typing).
public record Airport(string Iata, string Name, string City, string Country, double Lat, double Lon, string Size, string? CityPl = null, string? NamePl = null, bool Listed = false);

/// <summary>Airports from OurAirports (IATA code, scheduled service) – search by code, city (English or Polish) and airport name.</summary>
public sealed class AirportBook
{
    readonly Dictionary<string, Airport> byIata;

    public AirportBook(IEnumerable<Airport> airports) =>
        byIata = airports.GroupBy(a => a.Iata.ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<Airport> All => byIata.Values;

    /// <summary>Airports on the airline lists, A–Z by city – the picker's list before typing.</summary>
    public IReadOnlyList<Airport> Listed => byIata.Values.Where(a => a.Listed).OrderBy(a => a.City, StringComparer.Create(System.Globalization.CultureInfo.InvariantCulture, true)).ThenBy(a => a.Name).ToList();

    public Airport? Find(string? iata) => iata is null ? null : byIata.GetValueOrDefault(iata.Trim());

    /// <summary>
    /// airports CSV: iata,name,city,country,lat,lon,size (OurAirports);
    /// optional names CSV: iata,city_en,airport_en,city_pl,airport_pl (airline airport lists). Both with a header line.
    /// </summary>
    public static AirportBook FromCsv(TextReader reader, TextReader? names = null)
    {
        var known = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        if (names is not null)
        {
            names.ReadLine();
            while (names.ReadLine() is { } line)
                if (Csv.Split(line) is { Count: >= 5 } n) known[n[0]] = [.. n];
        }
        var list = new List<Airport>();
        reader.ReadLine();
        while (reader.ReadLine() is { } line)
        {
            var f = Csv.Split(line);
            if (f.Count < 7) continue;
            var lat = double.Parse(f[4], System.Globalization.CultureInfo.InvariantCulture);
            var lon = double.Parse(f[5], System.Globalization.CultureInfo.InvariantCulture);
            string name = f[1], city = f[2];
            string? cityPl = null, namePl = null;
            if (known.TryGetValue(f[0], out var n))
            {
                // airline spelling (Warsaw Modlin, not "Nowy Dwór Mazowiecki"), but keep OurAirports diacritics when it is the same name (Rzeszów)
                if (n[1].Length > 0) city = Text.Normalize(n[1]) == Text.Normalize(f[2]) ? f[2] : n[1];
                if (n[2].Length > 0) name = Text.Normalize(n[2]) == Text.Normalize(city) ? city : n[2];
                cityPl = n[3].Length > 0 ? n[3] : null;
                namePl = n[4].Length > 0 ? n[4] : null;
            }
            list.Add(new Airport(f[0], name, city, f[3], lat, lon, f[6], cityPl, namePl, n is not null));
        }
        return new AirportBook(list);
    }

    /// <summary>Polish city names → the English city name in the data (for airports without a Polish name on file).</summary>
    static readonly Dictionary<string, string> PolishCities = new()
    {
        ["warszawa"] = "warsaw", ["krakow"] = "krakow", ["wroclaw"] = "wroclaw", ["gdansk"] = "gdansk", ["poznan"] = "poznan",
        ["lodz"] = "lodz", ["rzym"] = "rome", ["mediolan"] = "milan", ["londyn"] = "london", ["paryz"] = "paris",
        ["wieden"] = "vienna", ["praga"] = "prague", ["monachium"] = "munich", ["walencja"] = "valencia", ["lizbona"] = "lisbon",
        ["ateny"] = "athens", ["sztokholm"] = "stockholm", ["kopenhaga"] = "copenhagen", ["bruksela"] = "brussels",
        ["neapol"] = "naples", ["wenecja"] = "venice", ["florencja"] = "florence", ["sewilla"] = "seville", ["madryt"] = "madrid",
        ["edynburg"] = "edinburgh", ["budapeszt"] = "budapest", ["bratyslawa"] = "bratislava", ["belgrad"] = "belgrade",
        ["bukareszt"] = "bucharest", ["wilno"] = "vilnius", ["ryga"] = "riga", ["tallin"] = "tallinn", ["stambul"] = "istanbul",
        ["zagrzeb"] = "zagreb", ["lublana"] = "ljubljana", ["kolonia"] = "cologne", ["genewa"] = "geneva", ["zurych"] = "zurich",
        ["mediolan bergamo"] = "bergamo", ["turyn"] = "turin", ["genua"] = "genoa", ["bolonia"] = "bologna", ["piza"] = "pisa",
        ["palermo"] = "palermo", ["katania"] = "catania", ["teneryfa"] = "tenerife", ["majorka"] = "palma", ["malaga"] = "malaga",
        ["salonki"] = "thessaloniki", ["saloniki"] = "thessaloniki", ["kiszyniow"] = "chisinau", ["tirana"] = "tirana", ["sarajewo"] = "sarajevo",
        ["podgorica"] = "podgorica", ["skopje"] = "skopje", ["hamburg"] = "hamburg", ["drezno"] = "dresden",
        ["lipsk"] = "leipzig", ["norymberga"] = "nuremberg", ["dusseldorf"] = "dusseldorf", ["marsylia"] = "marseille",
        ["nicea"] = "nice", ["tuluza"] = "toulouse", ["bazylea"] = "basel", ["luksemburg"] = "luxembourg",
        ["reykjavik"] = "reykjavik", ["kowno"] = "kaunas", ["lwow"] = "lviv", ["kijow"] = "kyiv", ["tbilisi"] = "tbilisi",
        ["kutaisi"] = "kutaisi", ["erywan"] = "yerevan", ["baku"] = "baku", ["larnaka"] = "larnaca", ["pafos"] = "paphos",
        ["korfu"] = "kerkyra", ["kreta"] = "heraklion", ["rodos"] = "rhodes", ["split"] = "split", ["dubrownik"] = "dubrovnik",
    };

    public IReadOnlyList<Airport> Search(string? query, int limit = 10)
    {
        var q = Text.Normalize(query);
        if (q.Length < 2) return [];
        var city = PolishCities.GetValueOrDefault(q);
        var scored = new List<(Airport A, int Score)>();
        foreach (var a in byIata.Values)
        {
            string[] cities = [Text.Normalize(a.City), Text.Normalize(a.CityPl)];
            string[] names = [Text.Normalize(a.Name), Text.Normalize(a.NamePl)];
            var score =
                a.Iata.Equals(q, StringComparison.OrdinalIgnoreCase) ? 100 :
                city is not null && cities.Contains(city) ? 90 :
                cities.Contains(q) ? 85 :
                // "rzym" is Rome, not San Salvador's "Romero"; "mediolan" is Milan first, then "Milan Bergamo"
                city is not null && names.Any(n => $" {n.Replace('-', ' ')} ".Contains($" {city} ")) ? 75 :
                cities.Any(c => c.Length > 0 && c.StartsWith(q)) ? 70 :
                names.Any(n => n.Length > 0 && n.Contains(q)) ? 50 : 0;
            if (score == 0) continue;
            score += a.Size switch { "large" => 6, "medium" => 3, _ => 0 };
            scored.Add((a, score));
        }
        return scored.OrderByDescending(x => x.Score).ThenBy(x => x.A.Name).Take(limit).Select(x => x.A).ToList();
    }
}

/// <summary>Airports of one city – "Warsaw" is Chopin and Modlin. A flight to either counts as the same city.</summary>
public static class Metro
{
    static readonly string[][] Groups =
    [
        ["WAW", "WMI"], ["LHR", "LGW", "STN", "LTN", "LCY", "SEN"], ["MXP", "LIN", "BGY"], ["FCO", "CIA"],
        ["CDG", "ORY", "BVA"], ["ARN", "BMA", "NYO", "VST"], ["BRU", "CRL"], ["OSL", "TRF", "RYG"], ["IST", "SAW"],
        ["VCE", "TSF"], ["OTP", "BBU"], ["SVO", "DME", "VKO"], ["TFS", "TFN"], ["KEF", "RKV"], ["GLA", "PIK"], ["BFS", "BHD"],
    ];

    static readonly Dictionary<string, string[]> ByIata =
        Groups.SelectMany(g => g.Select(i => (i, g))).ToDictionary(x => x.i, x => x.g);

    /// <summary>All airports of the city: "WAW" → WAW, WMI. An airport outside the groups – just itself.</summary>
    public static IReadOnlyList<string> Airports(string iata) =>
        ByIata.TryGetValue(iata.ToUpperInvariant(), out var g) ? g : [iata.ToUpperInvariant()];

    /// <summary>Common city key: "WMI" and "WAW" → "WAW".</summary>
    public static string Key(string iata) =>
        ByIata.TryGetValue(iata.ToUpperInvariant(), out var g) ? g[0] : iata.ToUpperInvariant();

    public static bool SameCity(string a, string b) => Key(a) == Key(b);
}

public static class Geo
{
    /// <summary>Great-circle distance in km.</summary>
    public static double Km(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371;
        double Rad(double d) => d * Math.PI / 180;
        var dLat = Rad(lat2 - lat1);
        var dLon = Rad(lon2 - lon1);
        var h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * R * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    public static double Km(Airport a, Airport b) => Km(a.Lat, a.Lon, b.Lat, b.Lon);
}

public static class Csv
{
    public static List<string> Split(string line)
    {
        var res = new List<string>();
        var sb = new System.Text.StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else sb.Append(c);
            }
            else if (c == '"' && sb.Length == 0) quoted = true;
            else if (c == ',') { res.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        res.Add(sb.ToString());
        return res;
    }
}
