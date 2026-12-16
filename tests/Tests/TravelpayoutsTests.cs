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

    [Fact]
    public void Return_tickets_split_the_price_over_both_legs_and_skip_transfers()
    {
        var trips = TravelpayoutsJson.RoundTrips(Fixture.Read("tp-return-waw.json"), "pln", Fixture.Now);
        Assert.Equal(88, trips.Count);
        var osl = trips.First(t => t.Out.To == "TRF");
        Assert.Equal(343m, osl.Price);
        Assert.Equal(171.5m, osl.Out.Price);
        Assert.Equal(("WAW", "TRF", "W61515"), (osl.Out.From, osl.Out.To, osl.Out.FlightNumber));
        Assert.Equal(("TRF", "WAW"), (osl.Back.From, osl.Back.To));
        Assert.Equal(new DateTime(2027, 1, 15, 9, 5, 0), osl.Out.Arrival);       // 07:05 + 120 min
        Assert.Equal(new DateTime(2027, 1, 17, 9, 40, 0), osl.Back.Departure);

        var withChange = """{"data":[{"origin_airport":"WAW","destination_airport":"OSL","departure_at":"2027-01-15T07:05:00+01:00","return_at":"2027-01-17T09:40:00+01:00","airline":"LO","price":300,"transfers":0,"return_transfers":1}]}""";
        Assert.Empty(TravelpayoutsJson.RoundTrips(withChange, "pln", Fixture.Now));
    }

    [Fact]
    public void Return_tickets_join_single_flight_pairs_cheapest_per_city()
    {
        var at = Fixture.Now;
        Fare F(string a, string from, string to, int day, int hour, decimal price) =>
            new(a, from, to, new DateTime(2027, 1, day, hour, 0, 0), new DateTime(2027, 1, day, hour + 2, 0, 0), null, price, "PLN", FareSource.Ryanair, at);
        var singles = new List<Trip>
        {
            new(F("FR", "WMI", "BCN", 15, 8, 100), F("FR", "BCN", "WMI", 17, 18, 100), 200, 56),
            new(F("W6", "WAW", "FCO", 15, 8, 150), F("W6", "FCO", "WAW", 17, 18, 150), 300, 56),
        };
        RoundTrip R(string a, string to, decimal price, int backHour = 18) =>
            new(F(a, "WAW", to, 15, 8, price / 2), F(a, to, "WAW", 17, backHour, price / 2), price);
        var res = Weekend.WithReturnTickets(singles, [
            R("LO", "BCN", 180),        // cheaper than the Ryanair pair → wins
            R("W6", "FCO", 250),        // a Wizz Air stand-in, but a live Wizz Air pair exists → ignored
            R("FR", "STN", 50),         // Ryanair prices are live already → ignored
            R("LO", "AMS", 400),        // a new city
            R("LO", "OSL", 300, backHour: 11),   // back 11:00 on the 17th – still 49 h there
        ], "WAW", minHours: 6);
        Assert.Equal(["BCN", "FCO", "OSL", "AMS"], res.Select(t => t.Out.To));
        Assert.True(res[0].PricedTogether);
        Assert.Equal(180m, res[0].TotalPln);
        Assert.False(res[1].PricedTogether);
        Assert.Empty(Weekend.WithReturnTickets([], [R("LO", "AMS", 400)], "WAW", minHours: 60));   // only 48 h there
    }
}
