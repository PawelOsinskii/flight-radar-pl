namespace Domain;

public record AirlineInfo(string Code, string Name, string Color);

public static class Airlines
{
    static readonly Dictionary<string, AirlineInfo> Known = new[]
    {
        new AirlineInfo("FR", "Ryanair", "#073590"), new AirlineInfo("RK", "Ryanair UK", "#073590"),
        new AirlineInfo("AL", "Malta Air (Ryanair)", "#073590"), new AirlineInfo("OE", "Lauda (Ryanair)", "#073590"),
        new AirlineInfo("W6", "Wizz Air", "#C6007E"), new AirlineInfo("W4", "Wizz Air Malta", "#C6007E"),
        new AirlineInfo("W9", "Wizz Air UK", "#C6007E"), new AirlineInfo("LO", "LOT", "#11397E"),
        new AirlineInfo("U2", "easyJet", "#FF6600"), new AirlineInfo("LH", "Lufthansa", "#05164D"),
        new AirlineInfo("EN", "Air Dolomiti", "#05164D"), new AirlineInfo("KL", "KLM", "#00A1DE"),
        new AirlineInfo("AF", "Air France", "#002157"), new AirlineInfo("SK", "SAS", "#000A4E"),
        new AirlineInfo("DY", "Norwegian", "#D81939"), new AirlineInfo("VY", "Vueling", "#FFCC00"),
        new AirlineInfo("EW", "Eurowings", "#A6005C"), new AirlineInfo("TK", "Turkish Airlines", "#C70A0C"),
        new AirlineInfo("PC", "Pegasus", "#FDC300"), new AirlineInfo("BA", "British Airways", "#075AAA"),
        new AirlineInfo("IB", "Iberia", "#D7192D"), new AirlineInfo("TP", "TAP Air Portugal", "#00A88E"),
        new AirlineInfo("OS", "Austrian", "#E2001A"), new AirlineInfo("LX", "SWISS", "#E30613"),
        new AirlineInfo("A3", "Aegean", "#0D4C92"), new AirlineInfo("FI", "Icelandair", "#003A70"),
        new AirlineInfo("E4", "Enter Air", "#E30613"), new AirlineInfo("E6", "Eurowings Europe", "#A6005C"),
        new AirlineInfo("2L", "Helvetic Airways", "#7A1E2C"), new AirlineInfo("RR", "Buzz (Ryanair)", "#073590"),
        new AirlineInfo("XC", "Corendon", "#C8102E"), new AirlineInfo("XQ", "SunExpress", "#F7A800"),
        new AirlineInfo("QR", "Qatar Airways", "#5C0632"), new AirlineInfo("EY", "Etihad", "#BD8B13"),
        new AirlineInfo("G9", "Air Arabia", "#E31E24"), new AirlineInfo("CA", "Air China", "#E30613"),
        new AirlineInfo("BT", "airBaltic", "#A4BE19"), new AirlineInfo("RO", "TAROM", "#00205B"),
        new AirlineInfo("JU", "Air Serbia", "#002F6C"), new AirlineInfo("OU", "Croatia Airlines", "#0039A6"),
        new AirlineInfo("KM", "KM Malta Airlines", "#C8102E"), new AirlineInfo("AY", "Finnair", "#0B1560"),
        new AirlineInfo("EI", "Aer Lingus", "#006272"), new AirlineInfo("LS", "Jet2", "#D2112C"),
        new AirlineInfo("HV", "Transavia", "#00D66C"), new AirlineInfo("TO", "Transavia France", "#00D66C"),
        new AirlineInfo("V7", "Volotea", "#5B2A86"), new AirlineInfo("X3", "TUI fly", "#D40E14"),
        new AirlineInfo("DE", "Condor", "#FDB913"), new AirlineInfo("EK", "Emirates", "#D71921"),
        new AirlineInfo("FZ", "flydubai", "#1B3E6F"), new AirlineInfo("J2", "Azerbaijan Airlines", "#00B5E2"),
        new AirlineInfo("3Z", "Smartwings Poland", "#0067B1"), new AirlineInfo("QS", "Smartwings", "#0067B1"),
    }.ToDictionary(a => a.Code, StringComparer.OrdinalIgnoreCase);

    public static AirlineInfo Info(string code) => Known.GetValueOrDefault(code) ?? new AirlineInfo(code.ToUpperInvariant(), code.ToUpperInvariant(), "#6B7280");

    public static bool IsRyanair(string code) => code.ToUpperInvariant() is "FR" or "RK" or "AL" or "OE";
    public static bool IsWizz(string code) => code.ToUpperInvariant() is "W6" or "W4" or "W9";

    /// <summary>
    /// A link to the search on the airline's own site with the route and date filled in (Ryanair, Wizz Air). Other airlines – Google Flights
    /// with the same route and date (it shows every airline's offers and leads to the carrier's site).
    /// </summary>
    public static string BookingLink(string airline, string from, string to, DateOnly date, DateOnly? back = null)
    {
        var d = date.ToString("yyyy-MM-dd");
        var b = back?.ToString("yyyy-MM-dd");
        if (IsRyanair(airline))
            return "https://www.ryanair.com/gb/en/trip/flights/select?adults=1&teens=0&children=0&infants=0" +
                   $"&dateOut={d}&dateIn={b}&isConnectedFlight=false&discount=0&isReturn={(back is null ? "false" : "true")}" +
                   $"&promoCode=&originIata={from}&destinationIata={to}";
        if (IsWizz(airline))
            return $"https://www.wizzair.com/en-gb/booking/select-flight/{from}/{to}/{d}/{b ?? "null"}/1/0/0/null";
        var q = back is null ? $"Flights from {from} to {to} on {d} one way" : $"Flights from {from} to {to} on {d} returning {b}";
        return "https://www.google.com/travel/flights?hl=en&curr=PLN&q=" + Uri.EscapeDataString(q);
    }

    /// <summary>
    /// One return search for an outbound and a return flight picked separately – when the airline sells them together
    /// (both Ryanair, both Wizz Air, or the same other airline) and the return goes back between the same two airports, on the
    /// same day or later. Null otherwise: then each flight is booked on its own.
    /// </summary>
    public static string? ReturnLink(string outAirline, string outFrom, string outTo, DateOnly outDay,
                                     string backAirline, string backFrom, string backTo, DateOnly backDay)
    {
        var mirror = string.Equals(backFrom, outTo, StringComparison.OrdinalIgnoreCase) && string.Equals(backTo, outFrom, StringComparison.OrdinalIgnoreCase);
        var sameSeller = (IsRyanair(outAirline) && IsRyanair(backAirline)) || (IsWizz(outAirline) && IsWizz(backAirline))
                         || string.Equals(outAirline, backAirline, StringComparison.OrdinalIgnoreCase);
        return mirror && sameSeller && backDay >= outDay ? BookingLink(outAirline, outFrom, outTo, outDay, backDay) : null;
    }

    /// <summary>
    /// Live searches on price comparison sites with the route and dates filled in – for airlines whose price we only know
    /// from Aviasales searches made by others (it may be days old). Not for Ryanair and Wizz Air: their prices are live already.
    /// </summary>
    public static IReadOnlyList<(string Name, string Url)> CompareLinks(string airline, string from, string to, DateOnly date, DateOnly? back = null)
    {
        if (IsRyanair(airline) || IsWizz(airline)) return [];
        string Sky(DateOnly d) => d.ToString("yyMMdd", System.Globalization.CultureInfo.InvariantCulture);
        string Avia(DateOnly d) => d.ToString("ddMM", System.Globalization.CultureInfo.InvariantCulture);
        var sky = $"https://www.skyscanner.net/transport/flights/{from.ToLowerInvariant()}/{to.ToLowerInvariant()}/{Sky(date)}/" +
                  (back is { } b1 ? $"{Sky(b1)}/" : "") + "?adultsv2=1&cabinclass=economy&preferdirects=true&currency=PLN&locale=en-GB&market=PL";
        var avia = $"https://www.aviasales.com/search/{from.ToUpperInvariant()}{Avia(date)}{to.ToUpperInvariant()}" +
                   (back is { } b2 ? Avia(b2) : "") + "1";
        var q = back is null ? $"Flights from {from} to {to} on {date:yyyy-MM-dd} one way" : $"Flights from {from} to {to} on {date:yyyy-MM-dd} returning {back:yyyy-MM-dd}";
        return [("Skyscanner", sky), ("Google Flights", "https://www.google.com/travel/flights?hl=en&curr=PLN&q=" + Uri.EscapeDataString(q)), ("Aviasales", avia)];
    }
}
