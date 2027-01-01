using System.Text.RegularExpressions;

namespace Domain;

/// <summary>Names as people say them: "Chelsea" (not "Chelsea F.C."), London (not Fulham), and the Polish names of cities.</summary>
public static partial class PlaceNames
{
    // the district or county the ground is in (Wikidata) → the city people travel to
    static readonly Dictionary<string, string> Districts = new()
    {
        ["London Borough of Islington"] = "London", ["Fulham"] = "London", ["Tottenham"] = "London", ["Brentford"] = "London", ["South Norwood"] = "London",
        ["Anfield"] = "Liverpool", ["City of Liverpool"] = "Liverpool", ["Moulsecoomb and Bevendean"] = "Brighton", ["Rushcliffe"] = "Nottingham", ["Kingston upon Hull"] = "Hull", ["Newcastle upon Tyne"] = "Newcastle",
        ["City of Edinburgh"] = "Edinburgh", ["East Ayrshire"] = "Kilmarnock", ["North Lanarkshire"] = "Motherwell", ["Renfrewshire"] = "Paisley", ["Perth and Kinross"] = "Perth", ["West Lothian"] = "Livingston", ["Derry City and Strabane"] = "Derry",
        ["13th arrondissement of Paris"] = "Paris", ["16th arrondissement of Paris"] = "Paris", ["8th arrondissement of Marseille"] = "Marseille", ["Décines-Charpieu"] = "Lyon", ["Villeneuve-d'Ascq"] = "Lille", ["Fontvieille"] = "Monaco",
        ["La Maternitat i Sant Ramon"] = "Barcelona", ["Cornellà de Llobregat"] = "Barcelona", ["La Rosaleda"] = "Málaga", ["Schwabing-Freimann"] = "Munich", ["Müngersdorf"] = "Cologne", ["Bad Cannstatt"] = "Stuttgart", ["Gelsenkirchen-Nord"] = "Gelsenkirchen",
        ["Frankfurt-Süd"] = "Frankfurt", ["Altona"] = "Hamburg", ["Östliche Vorstadt"] = "Bremen", ["Treptow-Köpenick"] = "Berlin", ["Freiburg im Breisgau"] = "Freiburg", ["Lumiar"] = "Lisbon", ["São Domingos de Benfica"] = "Lisbon", ["Campanhã"] = "Porto",
        ["Kadıköy"] = "Istanbul", ["Beşiktaş"] = "Istanbul", ["Başakşehir"] = "Istanbul", ["Sarıyer"] = "Istanbul", ["Eryaman"] = "Ankara", ["Konak"] = "İzmir", ["Vršovice"] = "Prague", ["Prague 7"] = "Prague", ["Penzing"] = "Vienna", ["Liebenau"] = "Graz",
        ["Wals-Siezenheim"] = "Salzburg", ["Maksimir"] = "Zagreb", ["Karaburma"] = "Belgrade", ["Čukarica City Municipality"] = "Belgrade", ["Grbavica"] = "Sarajevo", ["Centar Municipality"] = "Skopje", ["Čair"] = "Skopje", ["Forest"] = "Brussels", ["Anderlecht"] = "Brussels",
        ["Śródmieście"] = "Warsaw", ["Stary Widzew"] = "Łódź", ["Solna Municipality"] = "Stockholm", ["Municipality of Peristeri"] = "Athens", ["Nea Filadelfeia-Nea Chalkidona Municipality"] = "Athens", ["Laugardalur"] = "Reykjavík", ["Vesturbær"] = "Reykjavík",
        ["Hlíðar"] = "Reykjavík", ["Budapest District IV"] = "Budapest", ["Budapest District IX"] = "Budapest", ["Slezská Ostrava"] = "Ostrava", ["Královo Pole"] = "Brno", ["Edam-Volendam"] = "Volendam", ["Velsen"] = "IJmuiden", ["Real, Dume e Semelhe"] = "Braga",
        ["Preobrazhenskoye District"] = "Moscow", ["Pokrovskoye-Streshnevo District"] = "Moscow", ["Canton of Zurich"] = "Zurich", ["Canton of Berne"] = "Bern", ["Canton of St. Gallen"] = "St. Gallen", ["Canton of Ticino"] = "Lugano", ["Canton of Valais"] = "Sion",
        ["Tallaght"] = "Dublin", ["Drumcondra"] = "Dublin", ["Madeira"] = "Funchal", ["Aberdeen City"] = "Aberdeen", ["Dundee City"] = "Dundee", ["Glasgow City"] = "Glasgow",
    };

    // too large or not a town at all: better no city than a wrong one
    static readonly HashSet<string> NotTowns = ["Azerbaijan", "Lucanians", "Vorarlberg", "Minsk region", "Brest region", "Vitebsk Region", "Mogilev Region", "Gomel Region", "Grodno Region", "Zenica-Doboj Canton"];

    static readonly Dictionary<string, string> Clubs = new() { ["Manchester United F.C."] = "Manchester" };

    // English → Polish, besides the names from the airlines' Polish sites
    static readonly Dictionary<string, string> Polish = new()
    {
        ["London"] = "Londyn", ["Edinburgh"] = "Edynburg", ["Paris"] = "Paryż", ["Marseille"] = "Marsylia", ["Nice"] = "Nicea", ["Toulouse"] = "Tuluza", ["Strasbourg"] = "Strasburg", ["Milan"] = "Mediolan", ["Rome"] = "Rzym", ["Naples"] = "Neapol",
        ["Venice"] = "Wenecja", ["Turin"] = "Turyn", ["Genoa"] = "Genua", ["Bologna"] = "Bolonia", ["Florence"] = "Florencja", ["Madrid"] = "Madryt", ["Valencia"] = "Walencja", ["Seville"] = "Sewilla", ["Lisbon"] = "Lizbona", ["Munich"] = "Monachium",
        ["Cologne"] = "Kolonia", ["Frankfurt"] = "Frankfurt", ["Bremen"] = "Brema", ["Mainz"] = "Moguncja", ["Leipzig"] = "Lipsk", ["Augsburg"] = "Augsburg", ["Mönchengladbach"] = "Mönchengladbach", ["Vienna"] = "Wiedeń", ["Prague"] = "Praga", ["Plzeň"] = "Pilzno", ["Olomouc"] = "Ołomuniec",
        ["Athens"] = "Ateny", ["Piraeus"] = "Pireus", ["Thessaloniki"] = "Saloniki", ["Istanbul"] = "Stambuł", ["Brussels"] = "Bruksela", ["Bruges"] = "Brugia", ["Ghent"] = "Gandawa", ["Antwerp"] = "Antwerpia", ["Copenhagen"] = "Kopenhaga", ["Stockholm"] = "Sztokholm",
        ["Gothenburg"] = "Göteborg", ["Göteborg"] = "Göteborg", ["The Hague"] = "Haga", ["Zurich"] = "Zurych", ["Geneva"] = "Genewa", ["Basel"] = "Bazylea", ["Lausanne"] = "Lozanna", ["Bern"] = "Berno", ["Lucerne"] = "Lucerna", ["Zagreb"] = "Zagrzeb", ["Belgrade"] = "Belgrad",
        ["Sarajevo"] = "Sarajewo", ["Ljubljana"] = "Lublana", ["Budapest"] = "Budapeszt", ["Bratislava"] = "Bratysława", ["Košice"] = "Koszyce", ["Bucharest"] = "Bukareszt", ["Cluj"] = "Kluż-Napoka", ["Cluj-Napoca"] = "Kluż-Napoka", ["Constanța"] = "Konstanca", ["Craiova"] = "Krajowa",
        ["Sofia"] = "Sofia", ["Plovdiv"] = "Płowdiw", ["Varna"] = "Warna", ["Vilnius"] = "Wilno", ["Kaunas"] = "Kowno", ["Riga"] = "Ryga", ["Tallinn"] = "Tallinn", ["Kyiv"] = "Kijów", ["Lviv"] = "Lwów", ["Kharkiv"] = "Charków", ["Minsk"] = "Mińsk", ["Moscow"] = "Moskwa",
        ["Beijing"] = "Pekin", ["Cairo"] = "Kair", ["Chania"] = "Chania (Kreta)", ["Souda"] = "Chania (Kreta)", ["Heraklion"] = "Heraklion (Kreta)", ["Baku"] = "Baku", ["Tbilisi"] = "Tbilisi", ["Yerevan"] = "Erywań", ["Jerusalem"] = "Jerozolima", ["Tel Aviv"] = "Tel Awiw", ["Tel Aviv-Yafo"] = "Tel Awiw",
        ["Dubai"] = "Dubaj", ["Doha"] = "Doha", ["Seoul"] = "Seul", ["Tokyo"] = "Tokio", ["Singapore"] = "Singapur", ["New Delhi"] = "Nowe Delhi", ["New York"] = "Nowy Jork", ["Havana"] = "Hawana", ["Mexico City"] = "Meksyk", ["Tunis"] = "Tunis", ["Algiers"] = "Algier", ["Marrakesh"] = "Marrakesz", ["Marrakech"] = "Marrakesz",
        ["Luxembourg"] = "Luksemburg", ["Larnaca"] = "Larnaka", ["Paphos"] = "Pafos", ["Corfu"] = "Korfu", ["Rhodes"] = "Rodos", ["Chișinău"] = "Kiszyniów", ["Dresden"] = "Drezno", ["Nuremberg"] = "Norymberga", ["Warsaw"] = "Warszawa",
    };

    [GeneratedRegex(@"^(City of|Municipality of) | ([Mm]unicipality|Rural Municipality|City Municipality|City|[Dd]istrict|District)$")]
    private static partial Regex Office();
    [GeneratedRegex(@"\s+(A\.?\s?)?F\.?C\.?$")]
    private static partial Regex LastFc();

    /// <summary>"Chelsea F.C." → "Chelsea", "F.C. Copenhagen" → "FC Copenhagen".</summary>
    public static string Club(string name) =>
        name == "Paris FC" ? name :   // "Paris" alone is what the cups call Paris Saint-Germain
        LastFc().Replace(name, "") is { Length: > 3 } s ? s.Replace("A.F.C.", "AFC").Replace("F.C.", "FC").Trim() : name;

    /// <summary>The city of a club's ground; null when all we know is a region.</summary>
    public static string? City(Team t, bool polish = false)
    {
        var city = Clubs.GetValueOrDefault(t.Name) ?? t.City;
        if (city is null || NotTowns.Contains(city)) return null;
        city = Districts.GetValueOrDefault(city) ?? Office().Replace(city, "");
        return polish ? Pl(city) : city;
    }

    public static string Pl(string city) => Polish.GetValueOrDefault(city, city);
}
