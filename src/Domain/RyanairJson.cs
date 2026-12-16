using System.Globalization;
using System.Text.Json;

namespace Domain;

/// <summary>Parsing of Ryanair's public responses (the route and cheapest-fare search used on ryanair.com).</summary>
public static class RyanairJson
{
    /// <summary>/api/views/locate/searchWidget/routes/pl/airport/{X} – direct routes from the airport.</summary>
    public static List<RouteLink> Routes(string json, string from)
    {
        using var doc = JsonDocument.Parse(json);
        var res = new List<RouteLink>();
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return res;
        foreach (var r in doc.RootElement.EnumerateArray())
        {
            if (r.TryGetProperty("connectingAirport", out var c) && c.ValueKind != JsonValueKind.Null) continue;
            var to = r.GetProperty("arrivalAirport").GetProperty("code").GetString();
            if (string.IsNullOrEmpty(to)) continue;
            var op = r.TryGetProperty("operator", out var o) && o.ValueKind == JsonValueKind.String ? o.GetString()! : "FR";
            res.Add(new RouteLink(from.ToUpperInvariant(), to, op));
        }
        return res;
    }

    /// <summary>/farfnd/v4/oneWayFares – the cheapest flight to every destination on the given days.</summary>
    public static List<Fare> OneWay(string json, DateTimeOffset fetchedAt)
    {
        using var doc = JsonDocument.Parse(json);
        var res = new List<Fare>();
        if (!doc.RootElement.TryGetProperty("fares", out var fares)) return res;
        foreach (var f in fares.EnumerateArray())
            if (Leg(f.GetProperty("outbound"), fetchedAt) is { } fare) res.Add(fare);
        return res;
    }

    /// <summary>/farfnd/v4/roundTripFares – the cheapest out-and-back pair to every destination.</summary>
    public static List<(Fare Out, Fare Back)> RoundTrips(string json, DateTimeOffset fetchedAt)
    {
        using var doc = JsonDocument.Parse(json);
        var res = new List<(Fare, Fare)>();
        if (!doc.RootElement.TryGetProperty("fares", out var fares)) return res;
        foreach (var f in fares.EnumerateArray())
            if (Leg(f.GetProperty("outbound"), fetchedAt) is { } o && Leg(f.GetProperty("inbound"), fetchedAt) is { } b)
                res.Add((o, b));
        return res;
    }

    /// <summary>/farfnd/v4/oneWayFares/{from}/{to}/cheapestPerDay – a price for every day of the month (sold-out days skipped).</summary>
    /// <summary>availabilities: every day with a flight on the route (["2027-03-28", …]).</summary>
    public static List<DateOnly> Dates(string json)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Array) return [];
        return doc.RootElement.EnumerateArray().Select(e => e.GetString()).Where(s => s is { Length: >= 10 })
            .Select(s => DateOnly.ParseExact(s![..10], "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)).Order().ToList();
    }

    public static List<Fare> PerDay(string json, string from, string to, DateTimeOffset fetchedAt)
    {
        using var doc = JsonDocument.Parse(json);
        var res = new List<Fare>();
        if (!doc.RootElement.TryGetProperty("outbound", out var ob) || !ob.TryGetProperty("fares", out var fares)) return res;
        foreach (var f in fares.EnumerateArray())
        {
            if (Bool(f, "soldOut") || Bool(f, "unavailable")) continue;
            if (!f.TryGetProperty("price", out var p) || p.ValueKind != JsonValueKind.Object) continue;
            var dep = Date(f, "departureDate");
            if (dep is null) continue;
            res.Add(new Fare("FR", from.ToUpperInvariant(), to.ToUpperInvariant(), dep.Value, Date(f, "arrivalDate"), null,
                p.GetProperty("value").GetDecimal(), p.GetProperty("currencyCode").GetString() ?? "PLN", FareSource.Ryanair, fetchedAt));
        }
        return res;
    }

    static Fare? Leg(JsonElement leg, DateTimeOffset fetchedAt)
    {
        if (leg.ValueKind != JsonValueKind.Object || !leg.TryGetProperty("price", out var p) || p.ValueKind != JsonValueKind.Object) return null;
        var dep = Date(leg, "departureDate");
        if (dep is null) return null;
        var number = leg.TryGetProperty("flightNumber", out var n) ? n.GetString() : null;
        var airline = number is { Length: > 2 } ? number[..2] : "FR";
        return new Fare(airline,
            leg.GetProperty("departureAirport").GetProperty("iataCode").GetString()!,
            leg.GetProperty("arrivalAirport").GetProperty("iataCode").GetString()!,
            dep.Value, Date(leg, "arrivalDate"), number,
            p.GetProperty("value").GetDecimal(), p.GetProperty("currencyCode").GetString() ?? "PLN", FareSource.Ryanair, fetchedAt);
    }

    static bool Bool(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    static DateTime? Date(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String &&
        DateTime.TryParse(v.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
}
