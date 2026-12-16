using System.Net.Http.Json;
using System.Text.Json;
using Domain;

namespace Tests;

public class TravelpayoutsTests
{
    [Fact]
    public void Prices_for_dates_give_one_direct_flight_per_day_in_local_time()
    {
        var fares = TravelpayoutsJson.Prices(Fixture.Read("tp-waw-lis.json"), "pln", Fixture.Now);
        Assert.Equal(28, fares.Count);
        var tap = fares.Where(f => f.Airline == "TP").MinBy(f => f.Price)!;
        Assert.Equal(("WAW", "LIS", "TP1207", 437m, "PLN"), (tap.From, tap.To, tap.FlightNumber, tap.Price, tap.Currency));
        Assert.Equal(new DateTime(2027, 1, 22, 17, 55, 0), tap.Departure);
        Assert.Equal(FareSource.Travelpayouts, tap.Source);
    }

    [Fact]
    public void Direct_destinations_map_city_codes_to_airports()
    {
        var links = TravelpayoutsJson.Direct(Fixture.Read("tp-direct-waw.json"), "WAW");
        Assert.Contains(new RouteLink("WAW", "AMS", "LO"), links);
        Assert.Contains(new RouteLink("WAW", "LHR", "FR"), links);    // "LON" → Heathrow as the city's airport
        Assert.DoesNotContain(links, l => l.To == "LON");
    }

    [Theory]
    [InlineData("WMI", "WAW")]
    [InlineData("STN", "LON")]
    [InlineData("BGY", "MIL")]
    [InlineData("LIS", "LIS")]
    public void Cities_with_several_airports_are_asked_as_a_whole(string airport, string city) =>
        Assert.Equal(city, TravelpayoutsJson.City(airport));

    static async Task<JsonElement> Json(HttpClient c, string url) => await c.GetFromJsonAsync<JsonElement>(url);

    [Fact]
    public async Task Route_prices_add_other_airlines_with_a_google_flights_link()
    {
        using var f = new ApiFactory();
        var month = await Json(f.CreateClient(), "/api/month?from=WAW&to=LIS&month=2027-01");
        var outbound = month.GetProperty("outbound").EnumerateArray().ToList();
        Assert.Equal(25, outbound.Count);                                   // TAP 15 + LOT 1 + 9 Wizz Air stand-ins; Ryanair always live
        var wizz = outbound.Where(x => x.GetProperty("airline").GetString() == "W6").ToList();
        Assert.Equal(9, wizz.Count);                                        // no live Wizz Air prices on this route in the saved data
        Assert.All(wizz, x => Assert.Equal("Travelpayouts", x.GetProperty("source").GetString()));
        Assert.DoesNotContain(outbound, x => x.GetProperty("airline").GetString() == "FR");
        var tap = outbound.Where(x => x.GetProperty("airline").GetString() == "TP").MinBy(x => x.GetProperty("pln").GetDecimal());
        Assert.Equal(437m, tap.GetProperty("pln").GetDecimal());
        Assert.Equal("TAP Air Portugal", tap.GetProperty("airlineName").GetString());
        Assert.Equal("Travelpayouts", tap.GetProperty("source").GetString());
        Assert.StartsWith("https://www.google.com/travel/flights?hl=en", tap.GetProperty("link").GetString());
        Assert.Equal(28, month.GetProperty("inbound").GetArrayLength());     // TAP 10 + LOT 6 + Wizz Air 12
        // the token is sent in a header – never in the address
        Assert.DoesNotContain(f.Web.Calls, c => c.Contains("token", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Destinations_include_lot_routes()
    {
        using var f = new ApiFactory();
        var routes = await Json(f.CreateClient(), "/api/routes/WAW");
        var ams = routes.GetProperty("destinations").EnumerateArray().Single(d => d.GetProperty("airport").GetProperty("iata").GetString() == "AMS");
        Assert.Contains(ams.GetProperty("airlines").EnumerateArray(), a => a.GetProperty("name").GetString() == "LOT");
    }

    [Fact]
    public async Task Without_a_token_travelpayouts_is_never_asked()
    {
        using var f = new ApiFactory { Token = "" };
        var c = f.CreateClient();
        await Json(c, "/api/routes/WAW");
        await Json(c, "/api/month?from=WAW&to=LIS&month=2027-01");
        Assert.DoesNotContain(f.Web.Calls, x => x.Contains("travelpayouts"));
    }
}
