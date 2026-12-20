using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api;

namespace Tests;

public class VisitTests
{
    [Theory]
    [InlineData(null, "direct")]
    [InlineData("", "direct")]
    [InlineData("https://www.google.com/", "google")]
    [InlineData("https://www.google.pl/search?q=loty", "google")]
    [InlineData("https://l.facebook.com/l.php?u=x", "facebook.com")]
    [InlineData("https://m.facebook.com/", "facebook.com")]
    [InlineData("https://www.reddit.com/r/soccer", "reddit.com")]
    [InlineData("not a <script> url", "other")]
    public void Only_the_host_of_the_linking_site_is_kept(string? referrer, string host) => Assert.Equal(host, Visits.Host(referrer));

    [Fact]
    public void Unknown_values_are_counted_as_other_so_the_table_stays_small()
    {
        var c = Visits.Counters(new VisitDto("hacked-tab", Page: true, FirstToday: true, Device: "fridge", Lang: "de", Ref: null)).ToList();
        Assert.Equal([("tab", "other"), ("view", ""), ("visitor", ""), ("device", "other"), ("lang", "other"), ("ref", "direct")], c);
        Assert.Equal([("tab", "match")], Visits.Counters(new VisitDto("match")).ToList());   // a tab switch counts only the tab
    }

    [Fact]
    public async Task Visits_are_counted_per_day_and_the_numbers_need_the_key()
    {
        using var f = new ApiFactory { Settings = { ["Stats:Key"] = " test-key-123\n" } };
        var c = f.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsJsonAsync("/api/visit", new { tab = "routes", page = true, firstToday = true, device = "phone", lang = "pl", @ref = "https://www.google.com/" })).StatusCode);
        await c.PostAsJsonAsync("/api/visit", new { tab = "routes", page = true, firstToday = false, device = "desktop", lang = "en" });
        await c.PostAsJsonAsync("/api/visit", new { tab = "match" });

        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/stats")).StatusCode);
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/stats?days=7");
        req.Headers.Add("X-Stats-Key", "test-key-123 ");   // stray spaces on either side do not matter
        var j = JsonDocument.Parse(await (await c.SendAsync(req)).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(2, j.GetProperty("views").GetInt32());
        Assert.Equal(1, j.GetProperty("visitors").GetInt32());
        var days = j.GetProperty("days").EnumerateArray().ToList();
        Assert.Equal(7, days.Count);
        Assert.Equal("2026-12-15", days[0].GetProperty("day").GetString());           // today first
        Assert.Equal(2, days[0].GetProperty("views").GetInt32());
        var tabs = j.GetProperty("by").GetProperty("tab").EnumerateArray().Select(x => (x.GetProperty("key").GetString(), x.GetProperty("value").GetInt32())).ToList();
        Assert.Equal([("routes", 2), ("match", 1)], tabs);
        Assert.Contains(j.GetProperty("by").GetProperty("ref").EnumerateArray(), x => x.GetProperty("key").GetString() == "google");

        using var none = new ApiFactory();
        Assert.Equal(HttpStatusCode.NotFound, (await none.CreateClient().GetAsync("/api/stats")).StatusCode);   // no key set – no stats page
    }
}
