using Domain;

namespace Tests;

public class PlaceNamesTests
{
    static Team T(string name, string? city) => new("Q1", name, "GB-ENG", "Premier League", null, city, 51, 0);

    [Theory]
    [InlineData("Chelsea F.C.", "Chelsea")]
    [InlineData("Sunderland A.F.C.", "Sunderland")]
    [InlineData("Juventus FC", "Juventus")]
    [InlineData("F.C. Copenhagen", "FC Copenhagen")]
    [InlineData("AFC Bournemouth", "AFC Bournemouth")]
    [InlineData("Lech Poznań", "Lech Poznań")]
    public void Clubs_are_named_as_people_say_them(string full, string shown) => Assert.Equal(shown, PlaceNames.Club(full));

    [Theory]
    [InlineData("Chelsea F.C.", "Fulham", "London", "Londyn")]
    [InlineData("Inter Milan", "Milan", "Milan", "Mediolan")]
    [InlineData("Manchester United F.C.", "England", "Manchester", "Manchester")]
    [InlineData("Malmö FF", "Malmö Municipality", "Malmö", "Malmö")]
    [InlineData("Vorarlberg", "Vorarlberg", null, null)]
    [InlineData("Nowhere", null, null, null)]
    public void The_city_is_the_one_people_travel_to(string club, string? kept, string? en, string? pl) =>
        Assert.Equal((en, pl), (PlaceNames.City(T(club, kept)), PlaceNames.City(T(club, kept), true)));

    [Theory]
    [InlineData("bus X3", "autobus X3")]
    [InlineData("coach 480", "autokar 480")]
    [InlineData("train", "pociąg")]
    [InlineData("cable car", "kolejka linowa")]
    public void Lines_are_named_in_polish(string en, string pl) => Assert.Equal(pl, TransitJson.Polish(en));

    [Fact]
    public void Airline_pages_open_in_polish()
    {
        var day = new DateOnly(2027, 1, 16);
        foreach (var a in new[] { "FR", "W6", "LO" })
        {
            var url = Airlines.InPolish(Airlines.BookingLink(a, "GDN", "STN", day));
            Assert.Contains(a == "FR" ? "/pl/pl/" : a == "W6" ? "/pl-pl/" : "hl=pl", url);
        }
        Assert.All(Airlines.CompareLinks("LO", "GDN", "STN", day), l => Assert.DoesNotContain("en-GB", Airlines.InPolish(l.Url)));
    }

    [Theory]
    [InlineData("2027-01-10", false)]   // just the next flight of an old route
    [InlineData("2027-03-28", true)]
    public void A_new_route_starts_at_least_a_month_ahead(string since, bool isNew) =>
        Assert.Equal(isNew, Airlines.IsNew(DateOnly.Parse(since), new DateOnly(2026, 12, 27)));

    [Fact]
    public void The_busiest_airports_have_a_known_way_to_the_city()
    {
        Assert.Contains("Stansted Express", AirportLinks.To("STN", true));
        Assert.Null(AirportLinks.To("XXX", false));
    }
}
