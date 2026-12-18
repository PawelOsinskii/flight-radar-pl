using System.Net.Http.Json;
using System.Text.Json;
using Domain;

namespace Tests;

public class FarAwayTests
{
    [Fact]
    public void Per_city_the_cheapest_ticket_is_kept_whatever_the_changes()
    {
        var json = """
            {"success":true,"data":{
              "YTO":{"1":{"airline":"BA","departure_at":"2027-03-29T10:00:00+02:00","return_at":"2027-04-05T18:00:00-04:00","price":2919},
                     "2":{"airline":"W6","departure_at":"2027-03-03T06:20:00+01:00","price":2500}},
              "PAR":{"0":{"airline":"FR","departure_at":"2027-03-12T14:10:00+01:00","price":238}}}}
            """;
        var list = FarAway.Cheapest(json);
        Assert.Equal(["PAR", "YTO"], list.Select(c => c.City));                 // cheapest first
        var yto = list[1];
        Assert.Equal((2, 2500m, "W6", new DateTime(2027, 3, 3, 6, 20, 0), (DateTime?)null), (yto.Changes, yto.Price, yto.Airline, yto.Departure, yto.Return));
    }

    [Fact]
    public void One_way_tickets_keep_the_changes_and_the_aviasales_link()
    {
        var fares = FarAway.OneWay(Fixture.Read("tp-waw-yto.json"));
        var first = fares[0];
        Assert.Equal(("W4", "WAW", "YYZ", 2, 1408m), (first.Airline, first.From, first.To, first.Changes, first.Price));
        Assert.StartsWith("https://www.aviasales.com/search/WAW0303YTO1", first.Link);
        Assert.Equal(fares.OrderBy(f => f.Price).Select(f => f.Price), fares.Select(f => f.Price));
    }

    [Fact]
    public void Only_the_cheapest_cities_of_the_country_are_looked_at()
    {
        var all = new[] { new CheapestTo("NYC", 1, 2054, "LO", default, null), new CheapestTo("LAX", 2, 2852, "W6", default, null),
            new CheapestTo("CHI", 1, 2219, "BA", default, null), new CheapestTo("PAR", 0, 238, "FR", default, null) };
        string? Country(string c) => c == "PAR" ? "FR" : "US";
        Assert.Equal(["NYC", "CHI"], FarAway.InCountry(all, Country, "us", 2).Select(c => c.City));
    }

    static async Task<JsonElement> Json(HttpClient c, string url) => await c.GetFromJsonAsync<JsonElement>(url);

    [Fact]
    public async Task Countries_far_away_are_listed_and_a_country_shows_its_cities_with_changes()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var all = await Json(c, "/api/far/WAW");
        var codes = all.GetProperty("countries").EnumerateArray().Select(x => x.GetProperty("code").GetString()).ToList();
        Assert.Contains("CA", codes);
        Assert.Contains("US", codes);
        var ca = all.GetProperty("countries").EnumerateArray().Single(x => x.GetProperty("code").GetString() == "CA");
        Assert.Equal(2, ca.GetProperty("cities").GetInt32());                    // Toronto and Montreal
        Assert.Empty(all.GetProperty("places").EnumerateArray());

        var canada = await Json(c, "/api/far/WAW?country=CA");
        var places = canada.GetProperty("places").EnumerateArray().ToList();
        Assert.Equal(["YYZ", "YUL"], places.Select(p => p.GetProperty("airport").GetProperty("iata").GetString()));   // cheapest return first
        var toronto = places[0].GetProperty("fares").EnumerateArray().ToList();
        Assert.Equal(3, toronto.Count);
        Assert.Equal((1408m, 2), (toronto[0].GetProperty("pln").GetDecimal(), toronto[0].GetProperty("changes").GetInt32()));
        Assert.StartsWith("https://www.aviasales.com/search/", toronto[0].GetProperty("link").GetString());
        Assert.Equal("W4", toronto[0].GetProperty("airline").GetString());     // Wizz Air's first leg – still compared on travel sites
        Assert.Equal(3, toronto[0].GetProperty("compare").GetArrayLength());
        Assert.Empty(places[1].GetProperty("fares").EnumerateArray());          // no one-way search saved for Montreal – the return price still shows
        Assert.Equal(3092m, places[1].GetProperty("returnPln").GetDecimal());
        Assert.StartsWith("https://www.google.com/travel/flights", places[1].GetProperty("searchLink").GetString());
    }

    [Fact]
    public async Task Without_a_token_far_away_says_why_and_asks_nobody()
    {
        using var f = new ApiFactory { Token = "" };
        var r = await Json(f.CreateClient(), "/api/far/WAW?country=CA");
        Assert.Empty(r.GetProperty("countries").EnumerateArray());
        Assert.Contains("Travelpayouts", r.GetProperty("notes")[0].GetString());
        Assert.DoesNotContain(f.Web.Calls, x => x.Contains("travelpayouts"));
    }
}
