using System.Text.Json;
using Domain;

namespace Tests;

public class ExtraFixturesTests
{
    static readonly Team Reds = new("Q1", "FC Reds", "PL", "Liga", "Red Park", "Town", 52.00, 21.00), RedsUnited = new("Q2", "Reds United", "PL", "Liga", "United Ground", "Town", 52.002, 21.002),
        Blues = new("Q3", "Blues Kyiv", "UA", "Liga", "Blue Arena", "Kyiv", 50.45, 30.52, ["Blues"]), Whites = new("Q4", "SV Whites", "DE", "Liga", "White Arena", "Ort", 51.0, 10.0);
    static readonly TeamBook Teams = new([Reds, RedsUnited, Blues, Whites]);
    static readonly DateTime Day = new(2027, 3, 6, 17, 0, 0, DateTimeKind.Utc);

    static ExtraFixtures.Row Row(string hid, string h, string aid, string a, double? lat, double? lon, string league = "Liga", string land = "PL", int day = 0, bool timed = true) =>
        new(league, land, Day.AddDays(day), timed, hid, h, aid, a, lat is null ? null : "Ground", lat, lon);

    static List<ExtraFixtures.Slim> Read(params ExtraFixtures.Row[] rows) => ExtraFixtures.Read(JsonSerializer.Serialize(rows), Teams);

    [Fact]
    public void Neighbours_of_like_names_are_told_apart_by_the_name_and_the_ground()
    {
        var m = Assert.Single(Read(Row("a", "Reds", "b", "Reds United", 52.00, 21.00), Row("b", "Reds United", "x", "Nobody", 52.002, 21.002)), m => m.Away is not null);
        Assert.Equal(("Q1", "Q2"), (m.Home, m.Away));
    }

    [Fact]
    public void A_second_team_under_the_clubs_id_stays_out_and_another_spelling_comes_in()
    {
        var m = Read(Row("a", "FC Reds", "x", "Nobody", 52.00, 21.00), Row("a", "Reds II", "y", "Other", 52.00, 21.00, "Liga 3", day: 1), Row("a", "Reds", "z", "Third", 52.00, 21.00, day: 2));
        Assert.Equal([0, 2], m.Select(x => (x.K - Day).Days));
    }

    [Fact]
    public void A_small_club_with_a_like_name_on_the_same_ground_is_not_ours_but_a_cup_stays()
    {
        var m = Read(Row("a", "FC Reds", "b", "Reds United", 52.00, 21.00), Row("b", "Reds United", "a", "FC Reds", 52.002, 21.002, day: 7),
            Row("a", "FC Reds", "x", "Nobody", 52.00, 21.00, "Liga 3", day: 1), Row("a", "FC Reds", "x", "Nobody", 52.00, 21.00, "Puchar", day: 2));
        Assert.Equal([0, 2, 7], m.Select(x => (x.K - Day).Days).Order());
    }

    [Fact]
    public void Welsh_clubs_are_found_in_the_english_leagues()
    {
        var teams = new TeamBook([new("Q5", "Wrexham A.F.C.", "GB-WLS", "Premier", "Racecourse", "Wrexham", 53.05, -3.0, ["Wrexham"]), Reds]);
        const string json = """[{"DateUtc":"2027-01-16 15:00:00Z","Location":"Racecourse","HomeTeam":"Wrexham","AwayTeam":"Nobody"}]""";
        Assert.Equal("Q5", FixtureJson.Parse(json, new("championship", "Championship", "GB-ENG"), teams)[0].HomeTeam?.Id);
    }

    [Theory]
    [InlineData("Reds II", 52.00, 21.00)]       // the second team plays next door
    [InlineData("Reds", 50.00, 19.00)]          // the name alone, in another town
    [InlineData("Greens", 52.00, 21.00)]        // the ground alone
    public void An_uncertain_club_is_left_out(string name, double lat, double lon) => Assert.Empty(Read(Row("a", name, "x", "Nobody", lat, lon)));

    [Theory]
    [InlineData("Vardar Skopje", "FK Skopje", true)]
    [InlineData("Vardar Skopje", "FK Vardar", false)]
    [InlineData("Skopje", "FK Skopje", false)]
    public void The_same_town_alone_is_not_the_same_club(string name, string club, bool onlyTown) =>
        Assert.Equal(onlyTown, TeamBook.OnlyTown(name, new Team("Q9", club, "MK", "Liga", null, "Skopje", 42, 21)));

    [Fact]
    public void A_match_far_from_the_home_ground_and_a_friendly_without_a_place_are_left_out()
    {
        var home = Row("b", "Blues", "x", "Nobody", 50.45, 30.52, land: "UA");
        Assert.Equal([0], Read(home, Row("b", "Blues", "y", "Other", 41.0, 29.0, "Conference League", "", 7), Row("b", "Blues", "y", "Other", null, null, "Club Friendly", "", 9)).Select(m => (m.K - Day).Days));
    }

    [Fact]
    public void The_second_list_corrects_the_time_and_adds_the_rest()
    {
        var basic = new List<Domain.Fixture> { new("Premier", Day.Date, false, "Reds", "Whites", "Red Park", Reds, Whites), new("Premier", Day.AddDays(20), true, "Whites", "Reds", "White Arena", Whites, Reds), new("Nations", Day, true, "Aland", "Beland", "", null, null) };
        var extra = new List<ExtraFixtures.Slim>
        {
            new("Liga", Day.AddDays(1), true, "FC Reds", "SV Whites", null, "Q1", "Q4"), new("Liga", Day.AddDays(20).Date, false, "SV Whites", "FC Reds", null, "Q4", "Q1"),
            new("Cup", Day.AddDays(3), true, "Blues", "FC Reds", "Blue Arena", "Q3", "Q1"),
        };
        var all = ExtraFixtures.Merge(basic, extra, Teams);
        Assert.Equal(["Nations", "Premier", "Cup", "Premier"], all.Select(f => f.Competition));
        Assert.Equal((Day.AddDays(1), true), (all[1].KickoffUtc, all[1].KickoffKnown));
        Assert.Equal((Day.AddDays(20), true), (all[3].KickoffUtc, all[3].KickoffKnown));   // a known time is not lost
        Assert.Equal("Q3", all[2].HomeTeam?.Id);
    }

    [Fact]
    public void A_match_with_the_home_side_swapped_is_one_match()
    {
        var basic = new List<Domain.Fixture> { new("Liga", Day, false, "Whites", "Reds", "White Arena", Whites, Reds) };
        var only = Assert.Single(ExtraFixtures.Merge(basic, [new("Liga", Day.AddHours(17), false, "FC Reds", "SV Whites", null, "Q1", "Q4")], Teams));
        Assert.Equal("Q1", only.HomeTeam?.Id);
    }

    [Fact]
    public void A_match_against_a_club_we_do_not_have_is_not_doubled()
    {
        var basic = new List<Domain.Fixture> { new("Europe", Day, true, "Reds", "Nobody FC", "", Reds, null) };
        Assert.Single(ExtraFixtures.Merge(basic, [new("Europe", Day.AddHours(2), true, "FC Reds", "Nobody", null, "Q1", null)], Teams));
    }

    [Theory]
    [InlineData("2027-01-02T06:29", "2027-01-01T06:30")]
    [InlineData("2027-01-02T06:30", "2027-01-02T06:30")]
    public void The_list_is_new_every_morning(string now, string ready) => Assert.Equal(DateTime.Parse(ready), ExtraFixtures.LastReady(DateTime.Parse(now)));
}
