using System.Globalization;
using System.Text.Json;

namespace Domain;

/// <summary>The cheapest return ticket Aviasales users found to one destination city (any number of changes).</summary>
public record CheapestTo(string City, int Changes, decimal Price, string Airline, DateTime Departure, DateTime? Return);

/// <summary>One one-way ticket, possibly with changes (Aviasales). Link – the Aviasales search for this very ticket.</summary>
public record AnyFare(string Airline, string From, string To, DateTime Departure, int Changes, int Minutes, decimal Price, string? Link);

/// <summary>
/// "Cheapest to a country": flights with changes too, from the Travelpayouts (Aviasales) Data API.
/// Prices are from searches made by Aviasales users in the last days – a good guide, not a live price.
/// </summary>
public static class FarAway
{
    /// <summary>v1/prices/cheap with destination=-: per destination city the cheapest ticket for 0, 1 and 2 changes – the cheapest one is kept.</summary>
    public static List<CheapestTo> Cheapest(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object) return [];
        var list = new List<CheapestTo>();
        foreach (var city in data.EnumerateObject())
        {
            CheapestTo? best = null;
            foreach (var option in city.Value.EnumerateObject())
            {
                if (!int.TryParse(option.Name, out var changes)) continue;
                var x = option.Value;
                var price = x.GetProperty("price").GetDecimal();
                if (best is not null && best.Price <= price) continue;
                best = new CheapestTo(city.Name.ToUpperInvariant(), changes, price, x.GetProperty("airline").GetString() ?? "",
                    Local(x, "departure_at") ?? default, Local(x, "return_at"));
            }
            if (best is not null) list.Add(best);
        }
        return list.OrderBy(c => c.Price).ToList();
    }

    /// <summary>aviasales/v3/prices_for_dates with direct=false: one-way tickets, cheapest first.</summary>
    public static List<AnyFare> OneWay(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) return [];
        var list = new List<AnyFare>();
        foreach (var x in data.EnumerateArray())
        {
            var link = x.TryGetProperty("link", out var l) && l.GetString() is { Length: > 0 } s && s.StartsWith('/') ? "https://www.aviasales.com" + s : null;
            list.Add(new AnyFare(x.GetProperty("airline").GetString() ?? "", x.GetProperty("origin_airport").GetString()!, x.GetProperty("destination_airport").GetString()!,
                Local(x, "departure_at") ?? default, x.TryGetProperty("transfers", out var t) ? t.GetInt32() : 0,
                x.TryGetProperty("duration_to", out var d) ? d.GetInt32() : 0, x.GetProperty("price").GetDecimal(), link));
        }
        return list.OrderBy(f => f.Price).ThenBy(f => f.Departure).ToList();
    }

    /// <summary>The cities of one country to look at closer: the cheapest first, at most `max`.</summary>
    public static List<CheapestTo> InCountry(IEnumerable<CheapestTo> all, Func<string, string?> countryOf, string country, int max) =>
        all.Where(c => string.Equals(countryOf(c.City), country, StringComparison.OrdinalIgnoreCase)).OrderBy(c => c.Price).Take(max).ToList();

    // local time at the airport, as Aviasales gives it
    static DateTime? Local(JsonElement x, string name) =>
        x.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(v.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d.DateTime : null;
}
