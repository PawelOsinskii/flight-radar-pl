namespace Domain;

/// <summary>
/// Which land an airport is on, so that "near the stadium" never means across the sea: Ibiza is 160 km from Valencia
/// but no bus gets there, and London is 220 km from Lille. Airports not listed here are on the mainland of Europe.
/// </summary>
public static class Islands
{
    const string Mainland = "mainland";

    static readonly Dictionary<string, string> ByAirport = Group(
        ("Mallorca", "PMI"), ("Ibiza", "IBZ"), ("Menorca", "MAH"),
        ("Tenerife", "TFS TFN"), ("Gran Canaria", "LPA"), ("Lanzarote", "ACE"), ("Fuerteventura", "FUE"), ("La Palma", "SPC"),
        ("Madeira", "FNC PXO"), ("Azores", "PDL TER HOR"),
        ("Sardinia", "CAG OLB AHO"), ("Sicily", "PMO CTA TPS CIY"), ("Corsica", "AJA BIA CLY FSC"),
        ("Crete", "HER CHQ"), ("Rhodes", "RHO"), ("Corfu", "CFU"), ("Kos", "KGS"), ("Zakynthos", "ZTH"), ("Kefalonia", "EFL"),
        ("Santorini", "JTR"), ("Mykonos", "JMK"), ("Samos", "SMI"), ("Lesbos", "MJT"), ("Chios", "JKH"), ("Skiathos", "JSI"),
        ("Brac", "BWK"), ("Bornholm", "RNN"), ("Gotland", "VBY"), ("Jersey", "JER"), ("Guernsey", "GCI"), ("Isle of Man", "IOM"),
        ("Ireland", "BFS BHD LDY"), ("Orkney", "KOI"), ("Shetland", "LSI SUM"), ("Lewis", "SYY"), ("Svalbard", "LYR"));

    static readonly Dictionary<string, string> ByCountry = new()
    {
        ["GB"] = "Great Britain", ["IE"] = "Ireland", ["IS"] = "Iceland", ["MT"] = "Malta", ["CY"] = "Cyprus", ["FO"] = "Faroe Islands",
    };

    static Dictionary<string, string> Group(params (string Island, string Codes)[] list) =>
        list.SelectMany(x => x.Codes.Split(' ').Select(c => (c, x.Island))).ToDictionary(x => x.c, x => x.Island);

    public static string Of(Airport a) =>
        ByAirport.GetValueOrDefault(a.Iata) ?? ByCountry.GetValueOrDefault(a.Country.Split('-')[0]) ?? Mainland;

    /// <summary>The land a place is on: that of the nearest airport within 100 km, otherwise the mainland.</summary>
    public static string At(AirportBook book, double lat, double lon)
    {
        var nearest = book.All.Select(a => (a, Km: Geo.Km(lat, lon, a.Lat, a.Lon))).Where(x => x.Km <= 100).OrderBy(x => x.Km).FirstOrDefault();
        return nearest.a is null ? Mainland : Of(nearest.a);
    }
}
