using Domain;

namespace Tests;

public class StayTests
{
    static Airport A(string iata, string city, double lat, double lon) => new(iata, iata, city, "ES", lat, lon, "large", Listed: true);
    static readonly Airport Vlc = A("VLC", "Valencia", 39.4893, -0.4816), Alc = A("ALC", "Alicante", 38.2822, -0.5582);
    static Fare F(string from, string to, string dep, string? arr = null) =>
        new("FR", from, to, DateTime.Parse(dep), arr is null ? null : DateTime.Parse(arr), null, 100, "PLN", FareSource.Ryanair, DateTimeOffset.UtcNow);
    static Journey J(Airport near, double km, params Fare[] legs) => new(legs, near, km, 100);

    // Valencia – Málaga at Mestalla, Saturday 9 January 2027, 21:00
    static readonly MatchPlace Mestalla = new(39.4747, -0.3583, "ES", Zones.ToUtc(new DateTime(2027, 1, 9, 21, 0, 0), "ES"));
    static readonly Journey ThereVlc = J(Vlc, 11, F("WAW", "VLC", "2027-01-09T06:10", "2027-01-09T09:45"));

    [Fact]
    public void One_night_in_the_stadium_city_when_flying_back_from_it_the_next_day()
    {
        var s = Stay.For(ThereVlc, J(Vlc, 11, F("VLC", "KRK", "2027-01-10T20:20")), Mestalla, "Valencia")!;
        Assert.Equal((new DateOnly(2027, 1, 9), new DateOnly(2027, 1, 10), 1), (s.CheckIn, s.CheckOut, s.Nights));
        Assert.Equal("Valencia", s.City);
        Assert.False(s.ByTheAirport);
        Assert.False(s.EarlyFlight);
    }

    [Fact]
    public void Before_a_morning_flight_from_a_far_airport_sleep_in_that_airport_city()
    {
        var s = Stay.For(ThereVlc, J(Alc, 134, F("ALC", "TSF", "2027-01-10T07:30")), Mestalla, "Valencia")!;
        Assert.Equal("Alicante", s.City);
        Assert.True(s.ByTheAirport);
        Assert.False(s.EarlyFlight);
        Assert.True(Stay.For(ThereVlc, J(Alc, 134, F("ALC", "RZE", "2027-01-10T06:05")), Mestalla, "Valencia")!.EarlyFlight);
        // an afternoon flight from Alicante: the night in Valencia, travel to Alicante the next day
        Assert.Equal("Valencia", Stay.For(ThereVlc, J(Alc, 134, F("ALC", "KTW", "2027-01-10T15:00")), Mestalla, "Valencia")!.City);
    }

    [Fact]
    public void In_a_city_with_several_airports_the_bed_is_looked_for_at_the_right_one_and_only_when_it_is_far()
    {
        var chelsea = new MatchPlace(51.4817, -0.191, "GB", Zones.ToUtc(new DateTime(2027, 1, 9, 15, 0, 0), "GB"));
        var stn = new Airport("STN", "London Stansted", "London", "GB", 51.885, 0.235, "large", Listed: true);
        var there = J(stn, 54, F("KRK", "STN", "2027-01-09T06:10", "2027-01-09T07:45"));
        Assert.Equal("London", Stay.For(there, J(stn, 54, F("STN", "KRK", "2027-01-10T07:30")), chelsea, "London")!.City);   // near enough: no second hotel
        var s = Stay.For(there, J(stn, 90, F("STN", "KRK", "2027-01-10T07:30")), chelsea, "London")!;
        Assert.Equal("London Stansted", s.City);
        Assert.Contains("ss=London%20Stansted&", Stay.BookingLink(s, 1));
    }

    [Fact]
    public void Nights_before_the_match_stay_in_its_city_and_only_the_last_one_moves_to_the_airport()
    {
        var early = J(Vlc, 11, F("WAW", "VLC", "2027-01-07T06:10", "2027-01-07T09:45"));
        var s = Stay.For(early, J(Alc, 134, F("ALC", "TSF", "2027-01-10T07:30")), Mestalla, "Valencia")!;
        Assert.Equal(("Valencia", new DateOnly(2027, 1, 7), new DateOnly(2027, 1, 9), false), (s.City, s.CheckIn, s.CheckOut, s.ByTheAirport));
        Assert.Equal(("Alicante", new DateOnly(2027, 1, 9), new DateOnly(2027, 1, 10), true), (s.Last!.City, s.Last.CheckIn, s.Last.CheckOut, s.Last.ByTheAirport));
        Assert.Null(Stay.For(ThereVlc, J(Alc, 134, F("ALC", "TSF", "2027-01-10T07:30")), Mestalla, "Valencia")!.Last);
    }

    [Fact]
    public void No_night_when_flying_back_the_same_day_and_the_match_night_for_one_way()
    {
        Assert.Null(Stay.For(ThereVlc, J(Vlc, 11, F("VLC", "WAW", "2027-01-09T23:30")), Mestalla, "Valencia"));
        var one = Stay.For(ThereVlc, null, Mestalla, "Valencia")!;
        Assert.Equal((new DateOnly(2027, 1, 9), new DateOnly(2027, 1, 10)), (one.CheckIn, one.CheckOut));
        // two nights when coming back two days after
        Assert.Equal(2, Stay.For(ThereVlc, J(Vlc, 11, F("VLC", "WAW", "2027-01-11T12:00")), Mestalla, "Valencia")!.Nights);
    }

    [Fact]
    public void Booking_link_has_the_city_dates_and_travellers_and_can_be_a_partner_link()
    {
        var s = new StayPlan(new DateOnly(2027, 1, 9), new DateOnly(2027, 1, 10), "Valencia", 39.47, -0.36, false, false);
        var url = Stay.BookingLink(s, 2);
        Assert.Equal("https://www.booking.com/searchresults.html?ss=Valencia&checkin=2027-01-09&checkout=2027-01-10&group_adults=2&no_rooms=1&group_children=0", url);
        Assert.Contains("group_adults=1&", Stay.BookingLink(s, 0));
        Assert.Equal(url, Stay.Partner(url, null));
        Assert.Equal("https://partner.example/r?u=" + Uri.EscapeDataString(url), Stay.Partner(url, "https://partner.example/r?u={url}"));
        Assert.StartsWith("https://www.google.com/maps/search/hotels/@39.47,-0.36,", Stay.MapLink(s));
    }
}
