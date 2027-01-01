using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Tests;

public class ApiTests
{
    internal static async Task<JsonElement> Json(HttpClient c, string url)
    {
        var r = await c.GetAsync(url);
        Assert.True(r.IsSuccessStatusCode, $"{url}: {(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
        return await r.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>Polls like the page does until the background work is done (pending = 0).</summary>
    internal static async Task<JsonElement> UntilReady(HttpClient c, string url)
    {
        for (var i = 0; i < 100; i++)
        {
            var j = await Json(c, url);
            if (j.GetProperty("pending").GetInt32() == 0) return j;
            await Task.Delay(100);
        }
        throw new TimeoutException(url);
    }

    static async Task<string> Error(HttpClient c, string url, HttpStatusCode status = HttpStatusCode.BadRequest)
    {
        var r = await c.GetAsync(url);
        Assert.Equal(status, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString()!;
    }

    [Fact]
    public async Task Airport_search_and_city_airports()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var found = await Json(c, "/api/airports?q=warszawa");
        // Chopin and Modlin first; then Radom ("Warsaw Radom Airport")
        Assert.Equal(["WAW", "WMI"], found.EnumerateArray().Take(2).Select(a => a.GetProperty("iata").GetString()).Order());
        Assert.Contains(found.EnumerateArray(), a => a.GetProperty("iata").GetString() == "RDO");
        var info = await Json(c, "/api/airports/WMI");
        Assert.Equal(["WAW", "WMI"], info.GetProperty("cityAirports").EnumerateArray().Select(a => a.GetProperty("iata").GetString()));
        Assert.Contains("XXX", await Error(c, "/api/airports/XXX", HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Answers_go_out_compressed_when_the_browser_accepts_it()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/airports/WAW");
        req.Headers.AcceptEncoding.ParseAdd("br, gzip");
        var r = await c.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("br", r.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task Return_link_for_two_flights_picked_in_the_calendars()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var both = await Json(c, "/api/return-link?outAirline=FR&outFrom=WMI&outTo=BGY&outDay=2027-01-16&backAirline=FR&backFrom=BGY&backTo=WMI&backDay=2027-01-18");
        Assert.Contains("isReturn=true", both.GetProperty("link").GetString());
        var apart = await Json(c, "/api/return-link?outAirline=FR&outFrom=WMI&outTo=BGY&outDay=2027-01-16&backAirline=W6&backFrom=BGY&backTo=WAW&backDay=2027-01-18");
        Assert.Equal(JsonValueKind.Null, apart.GetProperty("link").ValueKind);
        var r = await c.GetAsync("/api/return-link?outAirline=FR");
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Empty(f.Web.Calls);   // nothing asked from the airlines
    }

    [Fact]
    public async Task A_polish_page_gets_polish_city_names_and_messages()
    {
        using var f = new ApiFactory();
        var en = f.CreateClient();
        var pl = f.CreateClient();
        pl.DefaultRequestHeaders.Add("X-Lang", "pl");

        Assert.Equal("Milan", (await Json(en, "/api/airports/MXP")).GetProperty("airport").GetProperty("city").GetString());
        var mxp = (await Json(pl, "/api/airports/MXP")).GetProperty("airport");
        Assert.Equal("Mediolan", mxp.GetProperty("city").GetString());
        Assert.Equal("Mediolan-Malpensa", mxp.GetProperty("name").GetString());
        Assert.Equal("Nieznane lotnisko XXX.", await Error(pl, "/api/airports/XXX", HttpStatusCode.NotFound));
        Assert.Equal("Unknown airport XXX.", await Error(en, "/api/airports/XXX", HttpStatusCode.NotFound));
        Assert.Equal("Podaj datę (rrrr-mm-dd).", await Error(pl, "/api/day/WAW?date=jutro"));
    }

    [Fact]
    public async Task Routes_from_a_city_join_both_airports_and_airlines()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var j = await Json(c, "/api/routes/WAW");
        var dest = j.GetProperty("destinations").EnumerateArray().ToDictionary(d => d.GetProperty("airport").GetProperty("iata").GetString()!);
        Assert.True(dest.Count > 50);
        var bgy = dest["BGY"].GetProperty("airlines").EnumerateArray().Single();
        Assert.Equal(("Ryanair", "WMI"), (bgy.GetProperty("name").GetString(), bgy.GetProperty("from").GetString()));
        // Barcelona: Ryanair from Modlin and Wizz Air from Chopin
        var bcn = dest["BCN"].GetProperty("airlines").EnumerateArray().Select(a => $"{a.GetProperty("code").GetString()}:{a.GetProperty("from").GetString()}").ToList();
        Assert.Equal(["FR:WMI", "W6:WAW"], bcn);
        Assert.InRange(dest["BCN"].GetProperty("km").GetInt32(), 1800, 1900);
        var kms = j.GetProperty("destinations").EnumerateArray().Select(d => d.GetProperty("km").GetInt32()).ToList();
        Assert.Equal(kms.Order(), kms);
        Assert.Empty(j.GetProperty("notes").EnumerateArray());
    }

    [Fact]
    public async Task Day_shows_ryanair_at_once_and_wizz_after_background_fetch()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var first = await Json(c, "/api/day/WAW?date=2027-01-16");
        Assert.Equal(17, first.GetProperty("fares").GetArrayLength());           // Ryanair at once
        // queued: 3 Wizz Air routes (prices) and 51 Ryanair calendars from Modlin (for price ratings)
        Assert.Equal(3 + 51, first.GetProperty("pending").GetInt32());

        var j = await UntilReady(c, "/api/day/WAW?date=2027-01-16");
        var fares = j.GetProperty("fares").EnumerateArray().ToList();
        Assert.Equal(18, fares.Count);
        var plns = fares.Select(x => x.GetProperty("pln").GetDecimal()).ToList();
        Assert.Equal(plns.Order(), plns);                                        // cheapest first
        var cheapest = fares[0];
        Assert.Equal(66.88m, cheapest.GetProperty("price").GetDecimal());
        Assert.StartsWith("https://www.ryanair.com/gb/en/trip/flights/select?", cheapest.GetProperty("link").GetString());

        var wizz = fares.Single(x => x.GetProperty("airline").GetString() == "W6");
        Assert.Equal(("WAW", "BCN", 469m), (wizz.GetProperty("from").GetProperty("iata").GetString(), wizz.GetProperty("to").GetProperty("iata").GetString(), wizz.GetProperty("pln").GetDecimal()));
        Assert.Equal(["06:20", "15:05"], wizz.GetProperty("times").EnumerateArray().Select(t => t.GetString()));
        Assert.Equal("https://www.wizzair.com/en-gb/booking/select-flight/WAW/BCN/2027-01-16/null/1/0/0/null", wizz.GetProperty("link").GetString());
        // PLN 469 is one of the most expensive Wizz Air prices to Barcelona in January (31 days in history)
        var rating = wizz.GetProperty("rating");
        Assert.Equal("Expensive", rating.GetProperty("verdict").GetString());
        Assert.True(rating.GetProperty("count").GetInt32() >= 31);
        Assert.Equal(209m, rating.GetProperty("median").GetDecimal());
    }

    [Fact]
    public async Task Answers_are_saved_so_airlines_are_asked_once()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        await UntilReady(c, "/api/day/WAW?date=2027-01-16");
        var before = f.Web.Calls.Count;
        await UntilReady(c, "/api/day/WAW?date=2027-01-16");
        Assert.True(before == f.Web.Calls.Count, string.Join("\n", f.Web.Calls.Skip(before)));
        // another day of the same month: Ryanair is asked about the new day, Wizz Air already has the whole month
        await UntilReady(c, "/api/day/WAW?date=2027-01-23");
        Assert.DoesNotContain(f.Web.Calls.Skip(before), x => x.StartsWith("POST"));
    }

    [Fact]
    public async Task Broken_wizz_route_does_not_block_the_search()
    {
        using var f = new ApiFactory();
        f.Web.Broken.Add("\"arrivalStation\":\"FCO\"");
        var c = f.CreateClient();
        var j = await UntilReady(c, "/api/day/WAW?date=2027-01-16");
        Assert.Equal(18, j.GetProperty("fares").GetArrayLength());
    }

    [Fact]
    public async Task Ryanair_down_gives_a_note_not_an_error()
    {
        using var f = new ApiFactory();
        f.Web.Broken.Add("services-api.ryanair.com");
        var c = f.CreateClient();
        var j = await Json(c, "/api/day/WAW?date=2027-01-16");
        Assert.Equal(0, j.GetProperty("fares").GetArrayLength());
        Assert.Contains("Ryanair is not responding", j.GetProperty("notes")[0].GetString());
    }

    [Fact]
    public async Task New_wizz_api_version_is_picked_up_automatically()
    {
        using var f = new ApiFactory();
        f.Web.WizzOldVersionFirst = true;
        var c = f.CreateClient();
        var j = await Json(c, "/api/month?from=WAW&to=BCN&month=2027-01");
        Assert.Contains(j.GetProperty("outbound").EnumerateArray(), x => x.GetProperty("airline").GetString() == "W6");
    }

    [Fact]
    public async Task Month_calendar_both_directions_with_stats()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var j = await Json(c, "/api/month?from=WAW&to=BCN&month=2027-01");
        var o = j.GetProperty("outbound").EnumerateArray().ToList();
        var w = o.Where(x => x.GetProperty("airline").GetString() == "W6").ToList();
        Assert.Equal(31, w.Count);
        Assert.Equal(31, j.GetProperty("inbound").EnumerateArray().Count(x => x.GetProperty("airline").GetString() == "W6"));
        var dates = o.Select(x => x.GetProperty("departure").GetDateTime()).ToList();
        Assert.Equal(dates.Order(), dates);
        var stats = j.GetProperty("outboundStats");
        Assert.Equal(31, stats.GetProperty("count").GetInt32());

        // Ryanair: the Modlin → Bergamo calendar (28 days with a price, incl. PLN 156.11)
        var bgy = await Json(c, "/api/month?from=WAW&to=BGY&month=2027-01");
        var fr = bgy.GetProperty("outbound").EnumerateArray().Where(x => x.GetProperty("airline").GetString() == "FR").ToList();
        Assert.Equal(28, fr.Count);
        Assert.All(fr, x => Assert.Equal("WMI", x.GetProperty("from").GetProperty("iata").GetString()));
        Assert.Contains(fr, x => x.GetProperty("price").GetDecimal() == 156.11m);

        // one airport of the city picked: no flights from or to the other one
        var modlin = await Json(c, "/api/month?from=WMI&to=BGY&month=2027-01&only=true");
        Assert.All(modlin.GetProperty("outbound").EnumerateArray(), x => Assert.Equal("WMI", x.GetProperty("from").GetProperty("iata").GetString()));
        Assert.All(modlin.GetProperty("inbound").EnumerateArray(), x => Assert.Equal("WMI", x.GetProperty("to").GetProperty("iata").GetString()));
    }

    [Fact]
    public async Task Month_errors_are_readable()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        Assert.Equal("Departure and arrival are the same city.", await Error(c, "/api/month?from=WAW&to=WMI&month=2027-01"));
        Assert.Equal("That month has passed.", await Error(c, "/api/month?from=WAW&to=BCN&month=2026-11"));
        Assert.Equal("Give a month (yyyy-mm).", await Error(c, "/api/month?from=WAW&to=BCN&month=styczen"));
        Assert.Equal("Pick the departure and arrival airport.", await Error(c, "/api/month?from=WAW&month=2027-01"));
    }

    [Fact]
    public async Task Day_errors_are_readable()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        Assert.Equal("That date has passed – pick today or later.", await Error(c, "/api/day/WAW?date=2026-12-14"));
        Assert.Equal("Give a date (yyyy-mm-dd).", await Error(c, "/api/day/WAW?date=jutro"));
        Assert.Equal("Airlines sell flights at most a year ahead.", await Error(c, "/api/day/WAW?date=2028-01-01"));
    }

    [Fact]
    public async Task Weekend_mixes_ryanair_pairs_and_wizz_both_ways()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var weekends = await Json(c, "/api/weekends");
        Assert.Equal("2026-12-18", weekends[0].GetProperty("outFrom").GetString());
        Assert.Equal("2026-12-21", weekends[0].GetProperty("backTo").GetString());

        var j = await UntilReady(c, "/api/trip/WAW?outFrom=2027-01-15&outTo=2027-01-16&backFrom=2027-01-17&backTo=2027-01-18");
        Assert.Equal("2027-01-18", j.GetProperty("window").GetProperty("backTo").GetString());
        var trips = j.GetProperty("trips").EnumerateArray().ToList();
        var totals = trips.Select(t => t.GetProperty("totalPln").GetDecimal()).ToList();
        Assert.Equal(totals.Order(), totals);
        var bts = trips.Single(t => t.GetProperty("out").GetProperty("to").GetProperty("iata").GetString() == "BTS");
        Assert.Equal(133.76m, bts.GetProperty("totalPln").GetDecimal());
        Assert.Contains("isReturn=true", bts.GetProperty("returnLink").GetString());

        var bcn = trips.Single(t => t.GetProperty("out").GetProperty("to").GetProperty("iata").GetString() == "BCN");
        Assert.True(bcn.GetProperty("totalPln").GetDecimal() <= 378m);             // Wizz Fri 259 + Sun 119, or cheaper with Ryanair
        Assert.True(bcn.GetProperty("hoursThere").GetDouble() >= 6);

        Assert.Equal("Give the outbound and return dates (yyyy-mm-dd).", await Error(c, "/api/trip/WAW?outFrom=2027-01-15&outTo=2027-01-16"));
        Assert.Equal("Those dates have passed – pick today or later.",
            await Error(c, "/api/trip/WAW?outFrom=2026-12-11&outTo=2026-12-12&backFrom=2026-12-13&backTo=2026-12-14"));
        Assert.Equal("The return can't be before the outbound flight.",
            await Error(c, "/api/trip/WAW?outFrom=2027-01-15&outTo=2027-01-16&backFrom=2027-01-10&backTo=2027-01-18"));
    }

    [Fact]
    public async Task Only_this_airport_leaves_out_the_other_airports_of_the_city()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var all = await Json(c, "/api/routes/WMI");
        Assert.Equal(["WAW", "WMI"], all.GetProperty("airports").EnumerateArray().Select(a => a.GetProperty("iata").GetString()).Order());
        var only = await Json(c, "/api/routes/WMI?only=true");
        Assert.Equal(["WMI"], only.GetProperty("airports").EnumerateArray().Select(a => a.GetProperty("iata").GetString()));
        var froms = only.GetProperty("destinations").EnumerateArray()
            .SelectMany(d => d.GetProperty("airlines").EnumerateArray()).Select(a => a.GetProperty("from").GetString()).Distinct();
        Assert.Equal(["WMI"], froms);
    }

    [Fact]
    public async Task Picker_list_has_airline_airports_with_a_shared_city_key()
    {
        using var f = new ApiFactory();
        var list = (await Json(f.CreateClient(), "/api/airports/list")).EnumerateArray().ToList();
        Assert.True(list.Count > 200);
        var warsaw = list.Where(a => a.GetProperty("city").GetString() == "Warsaw").ToList();
        Assert.Equal(["WAW", "WMI"], warsaw.Select(a => a.GetProperty("iata").GetString()).Order());
        Assert.All(warsaw, a => Assert.Equal("WAW", a.GetProperty("cityKey").GetString()));
        var cities = list.Select(a => a.GetProperty("city").GetString()!).ToList();
        Assert.Equal(cities.Order(StringComparer.Create(System.Globalization.CultureInfo.InvariantCulture, true)), cities);   // A–Z, accents ignored
    }

    [Fact]
    public async Task Empty_month_tells_the_nearest_flight_or_that_nobody_flies_the_route()
    {
        using var f = new ApiFactory { Token = "" };
        var c = f.CreateClient();
        var lis = await Json(c, "/api/month?from=WAW&to=LIS&month=2027-02");
        Assert.Empty(lis.GetProperty("outbound").EnumerateArray());
        Assert.True(lis.GetProperty("routeKnown").GetBoolean());
        Assert.Equal("2027-03-28", lis.GetProperty("nextOutbound").GetString());   // Ryanair's first day with a flight
        Assert.Equal(JsonValueKind.Null, lis.GetProperty("nextInbound").ValueKind);   // Ryanair's routes from Lisbon aren't in the saved data

        var rome = await Json(c, "/api/month?from=WAW&to=FCO&month=2027-02");
        Assert.Equal("2027-03-02", rome.GetProperty("nextOutbound").GetString());   // Wizz Air's first day, asked window by window

        var cmb = await Json(c, "/api/month?from=WAW&to=CMB&month=2027-02");
        Assert.False(cmb.GetProperty("routeKnown").GetBoolean());
        Assert.Contains("No airline we check flies Warsaw – Colombo directly.", cmb.GetProperty("notes").EnumerateArray().Select(n => n.GetString()));
    }

    [Fact]
    public async Task Trip_adds_other_airlines_from_return_tickets_seen_on_aviasales()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var j = await UntilReady(c, "/api/trip/WAW?outFrom=2027-01-15&outTo=2027-01-16&backFrom=2027-01-17&backTo=2027-01-18&minHours=6");
        var trips = j.GetProperty("trips").EnumerateArray().ToList();
        var lot = trips.Where(t => t.GetProperty("out").GetProperty("airline").GetString() == "LO").ToList();
        Assert.NotEmpty(lot);
        Assert.All(lot, t => Assert.True(t.GetProperty("pricedTogether").GetBoolean()));
        Assert.Contains("returning%202027-01-17", lot[0].GetProperty("returnLink").GetString());     // Google Flights, return search
        var compare = lot[0].GetProperty("compare").EnumerateArray().Select(x => x.GetProperty("name").GetString()).ToList();
        Assert.Equal(["Skyscanner", "Google Flights", "Aviasales"], compare);
        Assert.All(trips.Where(t => !t.GetProperty("pricedTogether").GetBoolean()), t => Assert.Equal(JsonValueKind.Null, t.GetProperty("compare").ValueKind));
        Assert.Contains(f.Web.Calls, u => u.Contains("return_at=2027-01-17") && u.Contains("one_way=false"));
        Assert.DoesNotContain(trips, t => t.GetProperty("pricedTogether").GetBoolean() && t.GetProperty("out").GetProperty("airline").GetString() == "FR");

        // a wide window would need too many searches – a note instead
        using var g = new ApiFactory();
        var wide = await UntilReady(g.CreateClient(), "/api/trip/WAW?outFrom=2027-01-11&outTo=2027-01-15&backFrom=2027-01-15&backTo=2027-01-19");
        Assert.Contains(wide.GetProperty("notes").EnumerateArray(), n => n.GetString()!.StartsWith("Other airlines are searched for at most 16"));
    }

    [Fact]
    public async Task Explore_with_a_month_marks_destinations_with_flights_that_month()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var j = await UntilReady(c, "/api/routes/WAW?month=2027-01");
        Assert.Equal("2027-01", j.GetProperty("month").GetString());
        var d = j.GetProperty("destinations").EnumerateArray().ToDictionary(x => x.GetProperty("airport").GetProperty("iata").GetString()!);
        Assert.Equal("yes", d["BTS"].GetProperty("inMonth").GetString());
        Assert.Equal(66.88m, d["BTS"].GetProperty("fromPln").GetDecimal());       // the cheapest Ryanair flight in January
        Assert.Equal("no", d["CRL"].GetProperty("inMonth").GetString());          // Ryanair flies to Charleroi only from March
        Assert.Equal("unknown", d["AMS"].GetProperty("inMonth").GetString());      // LOT only – not seen on Aviasales that month
        Assert.Equal("yes", d["BCN"].GetProperty("inMonth").GetString());         // Wizz Air's January timetable

        var any = await Json(c, "/api/routes/WAW");
        Assert.All(any.GetProperty("destinations").EnumerateArray(), x => Assert.Equal(JsonValueKind.Null, x.GetProperty("inMonth").ValueKind));
        Assert.Equal("Give the month as yyyy-mm.", await Error(c, "/api/routes/WAW?month=jan"));
        Assert.Equal("Pick a month from now to a year ahead.", await Error(c, "/api/routes/WAW?month=2026-10"));
    }

    [Fact]
    public async Task Same_answer_saved_twice_at_once_keeps_later_saves_working()
    {
        using var f = new ApiFactory();
        using var scope = f.Services.CreateScope();
        var cache = scope.ServiceProvider.GetRequiredService<Api.CacheStore>();
        // another scope (like the background worker) saves the key while this one is still loading it
        var hit = await cache.GetOrLoad("race", TimeSpan.FromHours(1), async () =>
        {
            using var other = f.Services.CreateScope();
            await other.ServiceProvider.GetRequiredService<Api.CacheStore>().GetOrLoad("race", TimeSpan.FromHours(1), () => Task.FromResult("first"));
            return "second";
        });
        Assert.Equal("second", hit.Body);
        var db = scope.ServiceProvider.GetRequiredService<Api.Db>();
        db.Prices.Add(new Api.PriceRow { Airline = "FR", FromKey = "WAW", ToKey = "BCN", Day = new DateOnly(2027, 1, 16), Pln = 100, ObservedAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync();   // used to fail with "UNIQUE constraint failed: Cache.Key"
    }
}
