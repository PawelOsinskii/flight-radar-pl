using Domain;
using static Tests.ApiTests;

namespace Tests;

/// <summary>The three matches shown before a club is picked.</summary>
public class HotMatchesTests
{
    static readonly DateTime Now = new(2026, 12, 27, 18, 0, 0);
    static Team Club(string id, string country) => new(id, id, country, "L", null, null, 50, 10);
    static readonly Team Inter = Club("Q631", "IT"), Juve = Club("Q1422", "IT"), Milan = Club("Q1543", "IT"), Roma = Club("Q2739", "IT"), Real = Club("Q8682", "ES"), Barca = Club("Q7156", "ES"),
        Liverpool = Club("Q1130849", "GB-ENG"), United = Club("Q18656", "GB-ENG"), Celtic = Club("Q19593", "GB-SCT"), Rangers = Club("Q19597", "GB-SCT"), Bayern = Club("Q15789", "DE"), Dortmund = Club("Q41420", "DE"),
        Small = Club("Q0", "FR");
    static Domain.Fixture F(Team h, Team a, int days, bool known = true) => new Domain.Fixture("Liga", Now.AddDays(days), known, h.Id, a.Id, "", h, a);
    static string[] Pick(string? from, params Domain.Fixture[] all) => HotMatches.Pick(all, Now, from).Select(f => f.Home + "-" + f.Away).ToArray();

    [Fact]
    public void Big_matches_of_the_next_weeks_by_date_each_in_another_country()
        => Assert.Equal(["Q631-Q1422", "Q1130849-Q18656", "Q8682-Q7156"],
            Pick("PL", F(Real, Barca, 20), F(Inter, Juve, 5), F(Milan, Roma, 6), F(Liverpool, United, 9), F(Small, Bayern, 7), F(Celtic, Rangers, 8)));

    [Fact]
    public void Nothing_from_the_country_the_visitor_flies_from()
    {
        Assert.Equal(["Q631-Q1422"], Pick("DE", F(Bayern, Dortmund, 7), F(Inter, Juve, 8)));
        Assert.Equal(["Q631-Q1422"], Pick("gb", F(Liverpool, United, 7), F(Celtic, Rangers, 7), F(Inter, Juve, 8)));
    }

    [Fact]
    public void A_match_already_played_and_one_too_early_in_the_day_are_left_out()
    {
        Assert.Empty(Pick("PL", F(Inter, Juve, -1), F(Real, Barca, 0)));
        // noon in Glasgow: no flight on match day would make it
        Assert.Empty(Pick("PL", F(Celtic, Rangers, 7) with { KickoffUtc = new(2027, 1, 3, 12, 0, 0) }));
    }

    [Fact]
    public void One_country_twice_only_when_there_is_no_other_and_no_club_twice()
        => Assert.Equal(["Q631-Q1422", "Q1543-Q2739"], Pick("PL", F(Inter, Juve, 5), F(Milan, Roma, 6), F(Juve, Milan, 12)));

    [Fact]
    public void Too_soon_too_far_or_without_an_hour_is_left_out_later_ones_only_fill_the_gap()
    {
        Assert.Empty(Pick("PL", F(Inter, Juve, 2), F(Real, Barca, 46), F(Bayern, Dortmund, 9, known: false)));
        Assert.Equal(["Q1543-Q2739", "Q8682-Q7156"], Pick("PL", F(Real, Barca, 40), F(Milan, Roma, 10)));
        Assert.Equal(["Q1543-Q2739", "Q1130849-Q18656", "Q15789-Q41420"], Pick("PL", F(Real, Barca, 40), F(Milan, Roma, 10), F(Liverpool, United, 11), F(Bayern, Dortmund, 12)));
    }

    [Theory]
    [InlineData("2027-02-05 23:00:00Z", false)]
    [InlineData("2027-02-06 00:00:00Z", false)]
    [InlineData("2027-02-06 20:00:00Z", true)]
    public void Midnight_at_the_stadium_is_no_kickoff_time(string at, bool known)
        => Assert.Equal(known, FixtureJson.Parse($$"""[{"DateUtc":"{{at}}","HomeTeam":"Paris","AwayTeam":"Marseille","Location":""}]""", new("ligue-1", "Ligue 1", "FR"), new TeamBook([])).Single().KickoffKnown);

    [Fact]
    public async Task The_page_gets_them_from_the_api()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        var list = (await Json(c, "/api/match/hot?from=PL")).EnumerateArray().ToList();
        Assert.InRange(list.Count, 1, 3);
        Assert.Contains(list, x => x.GetProperty("home").GetString() == "Inter" || x.GetProperty("away").GetString() == "Juventus");
        Assert.Empty((await Json(c, "/api/match/hot?from=IT")).EnumerateArray());
    }
}
