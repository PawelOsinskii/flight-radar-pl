using System.Globalization;
using System.Text.Json;

namespace Domain;

/// <summary>A public transport connection from the airport to the stadium (Transitous): how long, which lines, how many changes.</summary>
public record Transit(DateTime DepartUtc, DateTime ArriveUtc, int Minutes, int Changes, IReadOnlyList<string> Lines);

/// <summary>
/// Transitous (transitous.org) – free, community-run journey planner with bus and train timetables of most of Europe (MOTIS API).
/// Timetables reach only a few weeks ahead, so for a later match we ask for the same weekday soon and call it "typical".
/// </summary>
public static class TransitJson
{
    static readonly Dictionary<string, string> Names = new()
    {
        ["BUS"] = "bus", ["COACH"] = "coach", ["TRAM"] = "tram", ["SUBWAY"] = "metro", ["METRO"] = "metro", ["FERRY"] = "ferry",
        ["RAIL"] = "train", ["REGIONAL_RAIL"] = "train", ["REGIONAL_FAST_RAIL"] = "train", ["HIGHSPEED_RAIL"] = "train",
        ["LONG_DISTANCE"] = "train", ["NIGHT_RAIL"] = "train", ["SUBURBAN"] = "train", ["FUNICULAR"] = "funicular", ["CABLE_CAR"] = "cable car",
    };

    public static string Url(Airport from, double lat, double lon, DateTime arriveByUtc) =>
        "https://api.transitous.org/api/v5/plan" +
        $"?fromPlace={from.Lat.ToString(CultureInfo.InvariantCulture)},{from.Lon.ToString(CultureInfo.InvariantCulture)}" +
        $"&toPlace={lat.ToString(CultureInfo.InvariantCulture)},{lon.ToString(CultureInfo.InvariantCulture)}" +
        $"&time={arriveByUtc.ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture)}&arriveBy=true&maxPreTransitTime=1800";

    /// <summary>
    /// The day to ask about: the match day while timetables reach it (2 weeks), otherwise the same weekday next week –
    /// the timetable is then only typical.
    /// </summary>
    public static (DateTime ArriveByUtc, bool Typical) AskFor(DateTime arriveByUtc, DateOnly today)
    {
        var day = DateOnly.FromDateTime(arriveByUtc);
        if (day <= today.AddDays(14)) return (arriveByUtc, false);
        var d = today.AddDays(1);
        while (d.DayOfWeek != day.DayOfWeek) d = d.AddDays(1);
        return (d.ToDateTime(TimeOnly.FromDateTime(arriveByUtc), DateTimeKind.Utc), true);
    }

    /// <summary>
    /// The connection to take: by public transport only (never a flight), arriving in time, leaving the latest
    /// and then the quickest. Null – no connection found.
    /// </summary>
    public static Transit? Best(string json, DateTime arriveByUtc, double km = double.PositiveInfinity)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("itineraries", out var its)) return null;
        var list = new List<Transit>();
        foreach (var it in its.EnumerateArray())
        {
            var legs = it.GetProperty("legs").EnumerateArray().ToList();
            var modes = legs.Select(l => l.GetProperty("mode").GetString() ?? "").ToList();
            if (modes.Any(m => m is "AIRPLANE" or "FLIGHT")) continue;
            var rides = legs.Where(l => Names.ContainsKey(l.GetProperty("mode").GetString() ?? "")).ToList();
            if (rides.Count == 0) continue;
            var start = Utc(it.GetProperty("startTime").GetString());
            var end = Utc(it.GetProperty("endTime").GetString());
            if (end > arriveByUtc) continue;
            var lines = rides.Select(l =>
            {
                var kind = Names[l.GetProperty("mode").GetString()!];
                // only names with a number help at the stop ("X3", "M4"); "EMR" or "Circle" say little to a visitor
                var name = l.TryGetProperty("routeShortName", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
                if (name is null || !name.Any(char.IsDigit)) return kind;
                return name.Contains(kind, StringComparison.OrdinalIgnoreCase) || name.Contains(' ') ? name : $"{kind} {name}";   // "FlixBus 480" says it all
            }).ToList();
            list.Add(new Transit(start, end, (int)Math.Round(it.GetProperty("duration").GetDouble() / 60), Math.Max(0, rides.Count - 1), lines));
        }
        return list.Where(t => Sensible(t.Minutes, km)).OrderByDescending(t => t.DepartUtc).ThenBy(t => t.Minutes).FirstOrDefault();
    }

    /// <summary>
    /// A ride far longer than the way (5 h 23 min for 12 km, when the free timetables lack a line) is worse than none: over 90 minutes
    /// and over 3 times the drive, counted as a minute a km. The page then sends to Google Maps.
    /// </summary>
    public static bool Sensible(int minutes, double km) => minutes <= Math.Max(90, 3 * km);

    static readonly Dictionary<string, string> InPolish = new()
    {
        ["bus"] = "autobus", ["coach"] = "autokar", ["tram"] = "tramwaj", ["metro"] = "metro", ["ferry"] = "prom", ["train"] = "pociąg", ["funicular"] = "kolejka", ["cable car"] = "kolejka linowa",
    };

    /// <summary>"bus X3" → "autobus X3".</summary>
    public static string Polish(string line) =>
        InPolish.Where(x => line == x.Key || line.StartsWith(x.Key + " ", StringComparison.Ordinal)).OrderByDescending(x => x.Key.Length).Select(x => x.Value + line[x.Key.Length..]).FirstOrDefault() ?? line;

    static DateTime Utc(string? s) =>
        DateTime.Parse(s!, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
}
