using Domain;

namespace Tests;

public class TicketTests
{
    static readonly Team Inter = new("Q631", "Inter Milan", "IT", "Serie A", "Giuseppe Meazza", "Milan", 45.478, 9.124);
    static readonly Team Juve = new("Q1422", "Juventus FC", "IT", "Serie A", "Allianz Stadium", "Turin", 45.109, 7.641);
    static Domain.Fixture F(string when, Team home, Team away) => new("Serie A", DateTime.Parse(when + "Z").ToUniversalTime(), true, home.Name, away.Name, home.Venue!, home, away);

    static readonly IReadOnlyList<Domain.Fixture> Upcoming =
    [
        F("2027-01-06T19:45:00", Juve, Inter),
        F("2027-01-10T19:45:00", Inter, Juve),
        F("2027-01-24T14:00:00", Inter, Juve),
        F("2027-02-07T19:45:00", Inter, Juve),
        F("2027-02-21T19:45:00", Inter, Juve),
    ];

    [Fact]
    public void Next_home_matches_stay_current_and_skip_away_games()
    {
        var l = Tickets.Match([new TicketOffer("Q631", NextHome: 3, Sample: true)], Upcoming);
        Assert.Equal(["2027-01-10", "2027-01-24", "2027-02-07"], l.Select(x => x.Fixture.KickoffUtc.ToString("yyyy-MM-dd")).ToArray());
        Assert.All(l, x => Assert.True(x.Offer.Sample));
    }

    [Fact]
    public void A_dated_offer_finds_the_match_within_a_day_and_wins_over_a_sample_for_the_same_match()
    {
        TicketOffer real = new("Q631", Date: new DateOnly(2027, 1, 11), Seats: "Secondo anello verde, 2 seats", PricePln: 450, Count: 2);
        var l = Tickets.Match([new TicketOffer("Q631", NextHome: 2, Sample: true), real], Upcoming);
        Assert.Equal(2, l.Count);
        Assert.Same(real, l[0].Offer);                    // 10 Jan: the real offer, not the sample
        Assert.True(l[1].Offer.Sample);                   // 24 Jan: the sample
        // an away match counts for a dated offer too; a date with no match drops out
        Assert.Equal("Juventus FC", Tickets.Match([new TicketOffer("Q631", Date: new DateOnly(2027, 1, 6))], Upcoming).Single().Fixture.Home);
        Assert.Empty(Tickets.Match([new TicketOffer("Q631", Date: new DateOnly(2027, 3, 30))], Upcoming));
    }

    [Fact]
    public void The_offer_list_and_the_phone_number_are_read_safely()
    {
        var offers = Tickets.Parse("""{ "offers": [ { "team": "Q631", "nextHome": 3, "sample": true }, { "team": "" }, { "team": "Q1422", "date": "2027-02-07", "pricePln": 380.5 } ] }""");
        Assert.Equal(2, offers.Count);
        Assert.Equal(380.5m, offers[1].PricePln);
        Assert.Equal("48600100200", Tickets.Phone("+48 600-100-200"));
        Assert.Null(Tickets.Phone("123"));
        Assert.Null(Tickets.Phone(null));
    }
}
