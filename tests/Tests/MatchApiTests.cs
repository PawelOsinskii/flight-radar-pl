using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text.Json;
using static Tests.ApiTests;

namespace Tests;

/// <summary>"Fly to a match" through the API, on saved data: Inter – Juventus at San Siro, 10 Jan 2027, 20:45, from Warsaw.</summary>
public class MatchApiTests
{
    const string SanSiro = "lat=45.4781&lon=9.124&country=IT&kickoff=2027-01-10T20:45";

    [Fact]
    public async Task Team_fixtures_come_with_local_kickoff_and_the_stadium()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var teams = (await Json(c, "/api/match/teams")).EnumerateArray().ToList();
        Assert.True(teams.Count > 500);
        var inter = teams.Single(t => t.GetProperty("name").GetString() is "Inter Milan");
        var j = await Json(c, $"/api/match/fixtures?team={inter.GetProperty("id").GetString()}");
        var list = j.GetProperty("fixtures").EnumerateArray().ToList();
        var juve = list.Single(x => x.GetProperty("away").GetString() == "Juventus");
        Assert.Equal("2027-01-10T20:45:00", juve.GetProperty("kickoffLocal").GetString());
        Assert.True(juve.GetProperty("kickoffKnown").GetBoolean());
        Assert.Equal(inter.GetProperty("id").GetString(), juve.GetProperty("homeTeam").GetProperty("id").GetString());
        // "Parma – Internazionale" on 17 Jan has no time yet
        Assert.False(list.Single(x => x.GetProperty("home").GetString()!.StartsWith("Parma")).GetProperty("kickoffKnown").GetBoolean());
    }

    [Fact]
    public async Task Fixtures_of_another_club_come_from_memory_without_reading_the_feeds_again()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var teams = (await Json(c, "/api/match/teams")).EnumerateArray().ToList();
        string Id(string name) => teams.Single(t => t.GetProperty("name").GetString() == name).GetProperty("id").GetString()!;
        await Json(c, $"/api/match/fixtures?team={Id("Inter Milan")}");
        var feeds = f.Web.Calls.Count;
        Assert.True(feeds > 0);
        var juve = await Json(c, $"/api/match/fixtures?team={Id("Juventus")}");
        Assert.NotEmpty(juve.GetProperty("fixtures").EnumerateArray());
        Assert.Equal(feeds, f.Web.Calls.Count);   // nothing fetched again for the second club
        // and nothing read from the database either: the parsed lists are kept in memory
        var memory = f.Services.GetRequiredService<Api.FixtureMemory>();
        var now = f.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        Assert.NotNull(memory.Get(now));
        Assert.Null(memory.Get(now + Api.FixtureMemory.Keep));
    }

    [Fact]
    public async Task Flights_land_before_kickoff_and_leave_after_the_match()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var j = await UntilReady(c, $"/api/match/flights?{SanSiro}&fromCity=WMI&radius=100");

        var near = j.GetProperty("near").EnumerateArray().ToList();
        var bgy = near.Single(n => n.GetProperty("airport").GetProperty("iata").GetString() == "BGY");
        Assert.Equal(50, bgy.GetProperty("km").GetDouble());
        Assert.Equal(110, bgy.GetProperty("marginMinutes").GetInt32());
        Assert.Equal("2027-01-10T18:55:00", bgy.GetProperty("landBy").GetString());
        Assert.StartsWith("https://www.google.com/maps/dir/?api=1&travelmode=transit", bgy.GetProperty("directions").GetString());

        static string Dep(JsonElement journey) => journey.GetProperty("legs")[0].GetProperty("departure").GetString()!;
        var there = j.GetProperty("there").EnumerateArray().Select(Dep).ToList();
        Assert.Contains("2027-01-10T14:10:00", there);   // lands 16:15
        Assert.Contains("2027-01-09T08:20:00", there);   // the day before
        Assert.DoesNotContain(there, d => d.StartsWith("2027-01-11"));
        var back = j.GetProperty("back").EnumerateArray().Select(Dep).ToList();
        Assert.Contains("2027-01-11T15:05:00", back);
        Assert.DoesNotContain("2027-01-10T16:40:00", back);   // before the match
        var trip = j.GetProperty("trips")[0];
        Assert.Equal("2027-01-08T16:20:00", Dep(trip.GetProperty("out")));   // cheapest way there: 2 days before, 120 zł
        Assert.Equal(Math.Round(120.42m + 143.24m, 2), trip.GetProperty("totalPln").GetDecimal());
        Assert.False(j.GetProperty("changes").GetBoolean());
    }

    [Fact]
    public async Task Flying_out_of_one_place_and_back_to_another()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        // out of Modlin only, back to Chopin only: Modlin's flights there stay, nothing comes back to Chopin
        var j = await UntilReady(c, $"/api/match/flights?{SanSiro}&fromCity=WMI&fromOnly=true&toCity=WAW&toOnly=true&radius=100&changes=no");
        Assert.False(j.GetProperty("sameCity").GetBoolean());
        Assert.Equal(["WAW"], j.GetProperty("returnTo").EnumerateArray().Select(a => a.GetProperty("iata").GetString()));
        Assert.NotEmpty(j.GetProperty("there").EnumerateArray());
        Assert.Empty(j.GetProperty("back").EnumerateArray());
        Assert.Empty(j.GetProperty("trips").EnumerateArray());

        // Warsaw ± 200 km: Łódź and Lublin fly too
        var wide = await UntilReady(c, $"/api/match/flights?{SanSiro}&fromCity=WAW&fromKm=200&radius=100&changes=no");
        var home = wide.GetProperty("home").EnumerateArray().Select(a => a.GetProperty("iata").GetString()).ToList();
        Assert.Contains("LCJ", home);
        Assert.Contains("WMI", home);
        Assert.True(wide.GetProperty("sameCity").GetBoolean());
    }

    [Fact]
    public async Task Trips_say_where_to_sleep_with_a_booking_link_for_the_travellers()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var j = await UntilReady(c, $"/api/match/flights?{SanSiro}&fromCity=WMI&radius=100&changes=no&travellers=2");
        var stays = j.GetProperty("trips").EnumerateArray().Append(j.GetProperty("straights")[0])
            .Where(t => t.ValueKind != JsonValueKind.Null && t.GetProperty("stay").ValueKind != JsonValueKind.Null)
            .Select(t => t.GetProperty("stay")).ToList();
        Assert.NotEmpty(stays);
        Assert.All(stays, s =>
        {
            Assert.StartsWith("https://www.booking.com/searchresults.html?ss=", s.GetProperty("booking").GetString());
            Assert.Contains("group_adults=2", s.GetProperty("booking").GetString());
            Assert.True(s.GetProperty("nights").GetInt32() >= 1);
        });
    }

    [Fact]
    public async Task One_way_shows_only_flights_there()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var j = await UntilReady(c, $"/api/match/flights?{SanSiro}&fromCity=WMI&radius=100&changes=no&oneWay=true");
        Assert.True(j.GetProperty("oneWay").GetBoolean());
        Assert.NotEmpty(j.GetProperty("there").EnumerateArray());
        Assert.Empty(j.GetProperty("back").EnumerateArray());
        Assert.Empty(j.GetProperty("trips").EnumerateArray());
        Assert.Empty(j.GetProperty("returnTo").EnumerateArray());
        var straight = j.GetProperty("straights")[0];
        if (straight.ValueKind != JsonValueKind.Null) Assert.Equal(JsonValueKind.Null, straight.GetProperty("back").ValueKind);
    }

    [Fact]
    public async Task Only_back_shows_flights_home_after_the_match()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var j = await UntilReady(c, $"/api/match/flights?{SanSiro}&fromCity=WMI&radius=100&changes=no&backOnly=true&after=2");
        Assert.True(j.GetProperty("backOnly").GetBoolean());
        Assert.False(j.GetProperty("oneWay").GetBoolean());
        foreach (var none in new[] { "there", "trips", "straights" }) Assert.Empty(j.GetProperty(none).EnumerateArray());
        var back = j.GetProperty("back").EnumerateArray().ToList();
        Assert.NotEmpty(back);
        Assert.All(back, x =>
        {
            Assert.Equal("WMI", x.GetProperty("legs").EnumerateArray().Last().GetProperty("to").GetProperty("iata").GetString());   // home is where "from" says
            Assert.True(string.CompareOrdinal(x.GetProperty("legs")[0].GetProperty("departure").GetString(), "2027-01-10T20:45") > 0);
        });
        // days later: none on the days before the span
        var later = await UntilReady(c, $"/api/match/flights?{SanSiro}&fromCity=WMI&radius=100&changes=no&backOnly=true&after=5&afterFrom=2");
        Assert.All(later.GetProperty("back").EnumerateArray(), x => Assert.InRange(DateOnly.Parse(x.GetProperty("legs")[0].GetProperty("departure").GetString()![..10]), new DateOnly(2027, 1, 12), new DateOnly(2027, 1, 15)));
    }

    [Fact]
    public async Task Leaving_home_on_match_day_drops_earlier_flights_and_trips()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var j = await UntilReady(c, $"/api/match/flights?{SanSiro}&fromCity=WMI&radius=100&before=0");
        static string Dep(JsonElement journey) => journey.GetProperty("legs")[0].GetProperty("departure").GetString()!;
        var there = j.GetProperty("there").EnumerateArray().Select(Dep).ToList();
        Assert.Contains("2027-01-10T14:10:00", there);
        Assert.All(there, d => Assert.StartsWith("2027-01-10", d));
        Assert.All(j.GetProperty("trips").EnumerateArray(), t => Assert.StartsWith("2027-01-10", Dep(t.GetProperty("out"))));

        var j2 = await UntilReady(c, $"/api/match/flights?{SanSiro}&fromCity=WMI&radius=100&after=0");
        Assert.All(j2.GetProperty("back").EnumerateArray().Select(Dep), d => Assert.StartsWith("2027-01-10", d));
    }

    [Fact]
    public async Task Bus_to_the_stadium_from_the_free_timetables_or_nothing()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var t = await Json(c, $"/api/match/transit?airport=BGY&{SanSiro}");
        Assert.Equal(83, t.GetProperty("minutes").GetInt32());
        Assert.True(t.GetProperty("typical").GetBoolean());   // timetables reach only ~2 weeks ahead
        Assert.Contains("FlixBus 480", t.GetProperty("lines").EnumerateArray().Select(x => x.GetString()));
        var none = await c.GetAsync($"/api/match/transit?airport=MXP&{SanSiro}");
        Assert.Equal(HttpStatusCode.NoContent, none.StatusCode);
    }

    [Theory]
    [InlineData("lat=45.4781&lon=9.124&country=IT&kickoff=2026-12-01T20:45", "That match has been played.")]
    [InlineData("lat=45.4781&lon=9.124&country=IT&kickoff=2027-01-10", "Give the match day and kickoff time.")]
    [InlineData("country=IT&kickoff=2027-01-10T20:45", "Pick the stadium.")]
    public async Task Clear_errors(string query, string message)
    {
        using var f = new ApiFactory();
        var r = await f.CreateClient().GetAsync($"/api/match/flights?{query}");
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains(message, await r.Content.ReadAsStringAsync());
    }

    static string Tp(params (string Airline, string From, string To, string Dep, int Price, int No)[] f) =>
        JsonSerializer.Serialize(new { success = true, data = f.Select(x => new
        {
            flight_number = x.No.ToString(), origin_airport = x.From, destination_airport = x.To, departure_at = x.Dep + ":00+01:00",
            airline = x.Airline, price = x.Price, transfers = 0,
        }) });
    static string Direct(string to, string airline) => JsonSerializer.Serialize(new { success = true, data = new Dictionary<string, object> { [to] = new Dictionary<string, object> { ["0"] = new { airline, price = 500 } } } });

    [Fact]
    public async Task Sarajevo_with_one_change_on_other_airlines_seen_on_aviasales()
    {
        using var f = new ApiFactory();
        // no Ryanair or Wizz Air to Sarajevo: LOT to Vienna, Austrian on to Sarajevo – and back the next day
        f.Web.Extra["v1/prices/direct?origin=WAW&"] = Direct("VIE", "LO");
        f.Web.Extra["v1/prices/direct?origin=SJJ&"] = Direct("VIE", "OS");
        f.Web.Extra["prices_for_dates?origin=WAW&destination=VIE&departure_at=2027-01&"] = Tp(("LO", "WAW", "VIE", "2027-01-16T06:30", 300, 631));
        f.Web.Extra["prices_for_dates?origin=VIE&destination=SJJ&departure_at=2027-01&"] = Tp(("OS", "VIE", "SJJ", "2027-01-16T11:30", 200, 761));
        f.Web.Extra["prices_for_dates?origin=SJJ&destination=VIE&departure_at=2027-01&"] = Tp(("OS", "SJJ", "VIE", "2027-01-17T08:00", 210, 762));
        f.Web.Extra["prices_for_dates?origin=VIE&destination=WAW&departure_at=2027-01&"] = Tp(("LO", "VIE", "WAW", "2027-01-17T13:00", 310, 632));
        var c = f.CreateClient();
        var j = await UntilReady(c, "/api/match/flights?lat=43.8692&lon=18.4097&country=BA&kickoff=2027-01-16T20:00&fromCity=WAW&radius=100&changes=yes");

        Assert.Contains(j.GetProperty("near").EnumerateArray(), n => n.GetProperty("airport").GetProperty("iata").GetString() == "SJJ");
        static string Route(JsonElement x) => string.Join(" ", x.GetProperty("legs").EnumerateArray().Select(l =>
            $"{l.GetProperty("airline").GetString()}:{l.GetProperty("from").GetProperty("iata").GetString()}-{l.GetProperty("to").GetProperty("iata").GetString()}"));
        Assert.Contains("LO:WAW-VIE OS:VIE-SJJ", j.GetProperty("there").EnumerateArray().Select(Route));
        Assert.Contains("OS:SJJ-VIE LO:VIE-WAW", j.GetProperty("back").EnumerateArray().Select(Route));
        var trip = j.GetProperty("trips").EnumerateArray().First();
        Assert.Equal(1020m, trip.GetProperty("totalPln").GetDecimal());
    }
}
