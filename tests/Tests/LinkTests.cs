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

    [Fact]
    public void Other_airlines_get_live_searches_on_comparison_sites_with_route_and_dates()
    {
        var one = Airlines.CompareLinks("LO", "WAW", "LIS", Sat).ToDictionary(x => x.Name, x => x.Url);
        Assert.Equal(["Skyscanner", "Google Flights", "Aviasales"], one.Keys);
        Assert.StartsWith("https://www.skyscanner.net/transport/flights/waw/lis/270116/?", one["Skyscanner"]);
        Assert.Equal("https://www.aviasales.com/search/WAW1601LIS1", one["Aviasales"]);
        Assert.Contains(Uri.EscapeDataString("on 2027-01-16 one way"), one["Google Flights"]);

        var ret = Airlines.CompareLinks("LO", "WAW", "LIS", Sat, Sat.AddDays(2)).ToDictionary(x => x.Name, x => x.Url);
        Assert.StartsWith("https://www.skyscanner.net/transport/flights/waw/lis/270116/270118/?", ret["Skyscanner"]);
        Assert.Equal("https://www.aviasales.com/search/WAW1601LIS18011", ret["Aviasales"]);
        Assert.Contains(Uri.EscapeDataString("returning 2027-01-18"), ret["Google Flights"]);

        Assert.Empty(Airlines.CompareLinks("FR", "WMI", "BTS", Sat));   // live prices already
        Assert.Empty(Airlines.CompareLinks("W6", "WAW", "BCN", Sat));
    }

    [Fact]
    public void Two_flights_picked_apart_open_one_return_search_when_the_airline_sells_them_together()
    {
        var back = Sat.AddDays(2);
        // Ryanair there and back between the same airports → one return search
        Assert.Contains("isReturn=true", Airlines.ReturnLink("FR", "WMI", "BCN", Sat, "RK", "BCN", "WMI", back));
        Assert.Contains("dateIn=2027-01-18", Airlines.ReturnLink("FR", "WMI", "BCN", Sat, "FR", "BCN", "WMI", back));
        Assert.EndsWith("/WAW/BCN/2027-01-16/2027-01-18/1/0/0/null", Airlines.ReturnLink("W6", "WAW", "BCN", Sat, "W6", "BCN", "WAW", back));
        // different airlines, another airport back, or a return before the outbound → booked separately
        Assert.Null(Airlines.ReturnLink("FR", "WMI", "BCN", Sat, "W6", "BCN", "WAW", back));
        Assert.Null(Airlines.ReturnLink("FR", "WMI", "BCN", Sat, "FR", "BCN", "WAW", back));
        Assert.Null(Airlines.ReturnLink("FR", "WMI", "BCN", Sat, "FR", "GRO", "WMI", back));
        Assert.Null(Airlines.ReturnLink("FR", "WMI", "BCN", Sat, "FR", "BCN", "WMI", Sat.AddDays(-1)));
        Assert.Contains("returning", Uri.UnescapeDataString(Airlines.ReturnLink("LO", "WAW", "LIS", Sat, "LO", "LIS", "WAW", back)!));
    }
}
