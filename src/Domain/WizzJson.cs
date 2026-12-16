using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Domain;

/// <summary>Parsing of the Wizz Air search responses (be.wizzair.com – the same backend their website uses).</summary>
public static partial class WizzJson
{
    /// <summary>The API version from the home page (apiUrl:"https://be.wizzair.com/29.32.1/Api").</summary>
    public static string? ApiVersion(string html) => VersionRx().Match(html) is { Success: true } m ? m.Groups[1].Value : null;

    [GeneratedRegex(@"be\.wizzair\.com/(\d+(?:\.\d+)+)/Api")]
    private static partial Regex VersionRx();

    /// <summary>/Api/asset/map – every Wizz Air airport and its direct routes.</summary>
    public static List<RouteLink> Routes(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var res = new List<RouteLink>();
        if (!doc.RootElement.TryGetProperty("cities", out var cities)) return res;
        foreach (var c in cities.EnumerateArray())
        {
            var from = c.GetProperty("iata").GetString();
            if (string.IsNullOrEmpty(from) || !c.TryGetProperty("connections", out var conns)) continue;
            foreach (var k in conns.EnumerateArray())
            {
                if (k.TryGetProperty("isDirectFlight", out var direct) && direct.ValueKind == JsonValueKind.False) continue;
                var to = k.GetProperty("iata").GetString();
                if (string.IsNullOrEmpty(to)) continue;
                DateOnly? since = k.TryGetProperty("operationStartDate", out var s) && s.ValueKind == JsonValueKind.String &&
                                  DateTime.TryParse(s.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                    ? DateOnly.FromDateTime(d) : null;
                res.Add(new RouteLink(from, to, "W6", since));
            }
        }
        return res;
    }

    /// <summary>/Api/search/timetable – the lowest price for every day and the departure times (both ways, if asked).</summary>
    /// <summary>search/flightDates: the days with a flight in the asked range ({"flightDates":["2027-01-02T00:00:00", …]}).</summary>
    public static List<DateOnly> FlightDates(string json)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("flightDates", out var d) || d.ValueKind != System.Text.Json.JsonValueKind.Array) return [];
        return d.EnumerateArray().Select(e => e.GetString()).Where(s => s is { Length: >= 10 })
            .Select(s => DateOnly.ParseExact(s![..10], "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)).Order().ToList();
    }

    public static List<Fare> Timetable(string json, DateTimeOffset fetchedAt)
    {
        using var doc = JsonDocument.Parse(json);
        var res = new List<Fare>();
        foreach (var list in new[] { "outboundFlights", "returnFlights" })
        {
            if (!doc.RootElement.TryGetProperty(list, out var flights) || flights.ValueKind != JsonValueKind.Array) continue;
            foreach (var f in flights.EnumerateArray())
            {
                if (f.TryGetProperty("priceType", out var pt) && pt.GetString() != "price") continue;
                if (!f.TryGetProperty("price", out var p) || p.ValueKind != JsonValueKind.Object) continue;
                var amount = p.GetProperty("amount").GetDecimal();
                if (amount <= 0) continue;
                var times = new List<DateTime>();
                if (f.TryGetProperty("departureDates", out var dd) && dd.ValueKind == JsonValueKind.Array)
                    foreach (var x in dd.EnumerateArray())
                        if (DateTime.TryParse(x.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) times.Add(t);
                if (times.Count == 0 && DateTime.TryParse(f.GetProperty("departureDate").GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                    times.Add(day);
                if (times.Count == 0) continue;
                times.Sort();
                res.Add(new Fare("W6", f.GetProperty("departureStation").GetString()!, f.GetProperty("arrivalStation").GetString()!,
                    times[0], null, null, amount, p.GetProperty("currencyCode").GetString() ?? "PLN", FareSource.WizzAir, fetchedAt,
                    times.Select(TimeOnly.FromDateTime).ToList()));
            }
        }
        return res;
    }
}
