using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Tests;

public class WatchApiTests
{
    static object Leg(string airline, string from, string to, string dep, string? no = null) =>
        new { airline, from, to, departure = dep, flightNumber = no };

    [Fact]
    public async Task Watched_flights_get_todays_price_gone_or_past()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var r = await c.PostAsJsonAsync("/api/watch", new
        {
            legs = new[]
            {
                Leg("FR", "WMI", "BGY", "2027-01-10T14:10:00"),     // the cheapest of the day – the same flight
                Leg("FR", "WMI", "BGY", "2027-01-10T09:00:00"),     // another flight that day – its price is unknown, the day's cheapest is shown
                Leg("FR", "WMI", "BGY", "2027-01-12T10:00:00"),     // nothing that day any more
                Leg("FR", "WMI", "BGY", "2026-12-01T10:00:00"),     // already flown
                Leg("W6", "WAW", "BCN", "2027-01-16T15:05:00"),
            },
        });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var p = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("prices").EnumerateArray().ToList();
        Assert.Equal(["ok", "ok", "gone", "past", "ok"], p.Select(x => x.GetProperty("state").GetString()));
        Assert.True(p[0].GetProperty("exact").GetBoolean());
        Assert.Equal(264.84m, p[0].GetProperty("fare").GetProperty("pln").GetDecimal());
        Assert.False(p[1].GetProperty("exact").GetBoolean());
        Assert.Equal(264.84m, p[1].GetProperty("fare").GetProperty("pln").GetDecimal());
        Assert.True(p[4].GetProperty("exact").GetBoolean());
        Assert.Equal(469m, p[4].GetProperty("fare").GetProperty("pln").GetDecimal());
        Assert.Contains("wizzair.com", p[4].GetProperty("fare").GetProperty("link").GetString());
    }

    [Fact]
    public async Task A_silent_airline_is_unknown_not_sold_out()
    {
        using var f = new ApiFactory();
        f.Web.Broken.Add("/oneWayFares/WMI/BGY/cheapestPerDay");
        var c = f.CreateClient();
        var r = await c.PostAsJsonAsync("/api/watch", new { legs = new[] { Leg("FR", "WMI", "BGY", "2027-01-10T14:10:00"), Leg("LO", "WAW", "LIS", "2027-01-10T10:00:00") } });
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(["unknown", "unknown"], j.GetProperty("prices").EnumerateArray().Select(x => x.GetProperty("state").GetString()));
        Assert.Contains(j.GetProperty("notes").EnumerateArray(), n => n.GetString()!.StartsWith("Ryanair is not responding"));
    }

    [Fact]
    public async Task Asks_each_route_month_once_and_rejects_bad_requests()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var legs = Enumerable.Range(10, 5).Select(d => Leg("FR", "WMI", "BGY", $"2027-01-{d}T07:00:00")).ToArray();
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsJsonAsync("/api/watch", new { legs })).StatusCode);
        Assert.Single(f.Web.Calls, u => u.Contains("/oneWayFares/WMI/BGY/cheapestPerDay"));

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/watch", new { legs = Array.Empty<object>() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/watch", new { legs = new[] { Leg("FR", "XXX", "BGY", "2027-01-10T07:00:00") } })).StatusCode);
        var many = Enumerable.Range(0, 61).Select(_ => Leg("FR", "WMI", "BGY", "2027-01-10T07:00:00")).ToArray();
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/watch", new { legs = many })).StatusCode);
    }
}
