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
}
