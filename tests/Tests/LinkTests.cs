using Domain;

namespace Tests;

public class LinkTests
{
    static readonly DateOnly Sat = new(2027, 1, 16);

    [Fact]
    public void Ryanair_link_opens_search_with_route_and_dates()
    {
        var one = Airlines.BookingLink("FR", "WMI", "BTS", Sat);
        Assert.StartsWith("https://www.ryanair.com/gb/en/trip/flights/select?", one);
        Assert.Contains("dateOut=2027-01-16&dateIn=&", one);
        Assert.Contains("isReturn=false", one);
        Assert.Contains("originIata=WMI&destinationIata=BTS", one);
        Assert.Contains("dateIn=2027-01-18&", Airlines.BookingLink("RK", "WMI", "BTS", Sat, Sat.AddDays(2)));
    }

    [Fact]
    public void Wizz_link_opens_flight_selection()
    {
        Assert.Equal("https://www.wizzair.com/en-gb/booking/select-flight/WAW/BCN/2027-01-16/null/1/0/0/null",
            Airlines.BookingLink("W6", "WAW", "BCN", Sat));
        Assert.EndsWith("/WAW/BCN/2027-01-16/2027-01-18/1/0/0/null", Airlines.BookingLink("W9", "WAW", "BCN", Sat, Sat.AddDays(2)));
    }

    [Fact]
    public void Other_airlines_open_google_flights_with_route()
    {
        var link = Airlines.BookingLink("LO", "WAW", "LIS", Sat);
        Assert.StartsWith("https://www.google.com/travel/flights?hl=en&curr=PLN&q=", link);
        Assert.Contains(Uri.EscapeDataString("Flights from WAW to LIS on 2027-01-16 one way"), link);
        Assert.Equal("LOT", Airlines.Info("lo").Name);
        Assert.Equal("ZZ", Airlines.Info("zz").Name);   // unknown airline – its code
    }
}
