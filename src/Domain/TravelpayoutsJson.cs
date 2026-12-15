using System.Globalization;
using System.Text.Json;

namespace Domain;

/// <summary>
/// Parsing of the Travelpayouts (Aviasales) Data API. Prices come from searches made by Aviasales users in the last days –
/// the cheapest direct flight of each day, any airline. Good for spotting routes and typical prices, but may be a few days old.
/// </summary>
public static class TravelpayoutsJson
{
    // Travelpayouts uses city codes for cities with several airports
    static readonly Dictionary<string, string> CityToAirport = new(StringComparer.OrdinalIgnoreCase)
    {
        ["LON"] = "LHR", ["PAR"] = "CDG", ["MIL"] = "MXP", ["ROM"] = "FCO", ["STO"] = "ARN", ["MOW"] = "SVO", ["BUH"] = "OTP",
        ["REK"] = "KEF", ["TCI"] = "TFS", ["NYC"] = "JFK", ["CHI"] = "ORD", ["WAS"] = "IAD", ["YTO"] = "YYZ", ["TYO"] = "NRT",
        ["BJS"] = "PEK", ["SEL"] = "ICN", ["OSA"] = "KIX", ["SAO"] = "GRU", ["RIO"] = "GIG", ["BAK"] = "GYD", ["ANK"] = "ESB",
        ["BER"] = "BER", ["IST"] = "IST", ["OSL"] = "OSL", ["BRU"] = "BRU", ["VCE"] = "VCE",
    };
    static readonly Dictionary<string, string> AirportToCity =
        CityToAirport.Where(x => x.Key != x.Value).ToDictionary(x => x.Value, x => x.Key, StringComparer.OrdinalIgnoreCase);

    /// <summary>A city code → its main airport ("LON" → "LHR"); an airport code stays as it is.</summary>
    public static string Airport(string code) => CityToAirport.GetValueOrDefault(code) ?? code.ToUpperInvariant();

    /// <summary>The code to ask Travelpayouts about: the whole city where there are several airports ("STN" → "LON", "WMI" → "WAW").</summary>
    public static string City(string iata)
    {
        var key = Metro.Key(iata);
        return AirportToCity.GetValueOrDefault(key) ?? key;
    }

    /// <summary>aviasales/v3/prices_for_dates: the cheapest direct one-way flight per day (prices in the requested currency).</summary>
    public static List<Fare> Prices(string json, string currency, DateTimeOffset fetchedAt)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) return [];
        var fares = new List<Fare>();
        foreach (var x in data.EnumerateArray())
        {
            if (x.TryGetProperty("transfers", out var t) && t.GetInt32() != 0) continue;
            var airline = x.GetProperty("airline").GetString()!;
            var departure = DateTimeOffset.Parse(x.GetProperty("departure_at").GetString()!, CultureInfo.InvariantCulture).DateTime; // local time at the airport
            var number = x.TryGetProperty("flight_number", out var n) ? airline + (n.ValueKind == JsonValueKind.Number ? n.GetInt32().ToString(CultureInfo.InvariantCulture) : n.GetString()) : null;
            fares.Add(new Fare(airline, x.GetProperty("origin_airport").GetString()!, x.GetProperty("destination_airport").GetString()!,
                departure, null, number, x.GetProperty("price").GetDecimal(), currency.ToUpperInvariant(), FareSource.Travelpayouts, fetchedAt));
        }
        return fares;
    }

    /// <summary>v1/prices/direct: destinations with a direct flight from the city (one airline per destination – the cheapest seen).</summary>
    public static List<RouteLink> Direct(string json, string from)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object) return [];
        var links = new List<RouteLink>();
        foreach (var dest in data.EnumerateObject())
            foreach (var offer in dest.Value.EnumerateObject())
                if (offer.Value.TryGetProperty("airline", out var a) && a.GetString() is { Length: > 0 } airline)
                    links.Add(new RouteLink(from, Airport(dest.Name), airline));
        return links.DistinctBy(l => (l.To, l.Airline)).ToList();
    }
}
