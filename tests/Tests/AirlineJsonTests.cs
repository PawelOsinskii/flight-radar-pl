using Domain;

namespace Tests;

public class AirlineJsonTests
{
    [Fact]
    public void Ryanair_one_way_fares_from_an_airport_on_a_day()
    {
        var fares = RyanairJson.OneWay(Fixture.Read("ryanair-oneway.json"), Fixture.Now);
        Assert.Equal(17, fares.Count);
        var bts = fares.Single(f => f.To == "BTS");
        Assert.Equal(("FR", "WMI", "FR3640"), (bts.Airline, bts.From, bts.FlightNumber));
        Assert.Equal(new DateTime(2027, 1, 16, 14, 15, 0), bts.Departure);
        Assert.Equal(new DateTime(2027, 1, 16, 15, 40, 0), bts.Arrival);
        Assert.Equal(66.88m, bts.Price);
        Assert.Equal("PLN", bts.Currency);
        Assert.All(fares, f => Assert.Equal(new DateOnly(2027, 1, 16), f.Day));
    }

    [Fact]
    public void Ryanair_price_per_day_skips_sold_out_days()
    {
        var fares = RyanairJson.PerDay(Fixture.Read("ryanair-perday.json"), "wmi", "bgy", Fixture.Now);
        Assert.Equal(28, fares.Count);
        Assert.Equal(156.11m, fares[0].Price);
        Assert.Equal(new DateTime(2027, 1, 1, 6, 20, 0), fares[0].Departure);
        Assert.All(fares, f => Assert.Equal(("WMI", "BGY"), (f.From, f.To)));
    }

    [Fact]
    public void Ryanair_routes_and_round_trips()
    {
        var routes = RyanairJson.Routes(Fixture.Read("ryanair-routes.json"), "WMI");
        Assert.Equal(51, routes.Count);
        Assert.Contains(routes, r => r.To == "AGP" && r.Airline == "FR");

        var trips = RyanairJson.RoundTrips(Fixture.Read("ryanair-roundtrip.json"), Fixture.Now);
        Assert.Equal(28, trips.Count);
        var (o, b) = trips[0];
        Assert.Equal(("WMI", "BTS", 66.88m), (o.From, o.To, o.Price));
        Assert.Equal(("BTS", "WMI", 66.88m), (b.From, b.To, b.Price));
        Assert.Equal(new DateTime(2027, 1, 18, 7, 0, 0), b.Departure);
    }

    [Fact]
    public void Wizz_timetable_has_both_directions_with_all_departure_times()
    {
        var fares = WizzJson.Timetable(Fixture.Read("wizz-timetable.json"), Fixture.Now);
        Assert.Equal(62, fares.Count);
        var first = fares[0];
        Assert.Equal(("W6", "WAW", "BCN", 539m), (first.Airline, first.From, first.To, first.Price));
        Assert.Equal([new TimeOnly(6, 20), new TimeOnly(11, 30), new TimeOnly(15, 5)], first.Times);
        Assert.Equal(new DateTime(2027, 1, 1, 6, 20, 0), first.Departure);
        var last = fares[^1];
        Assert.Equal(("BCN", "WMI", 109m, new DateOnly(2027, 1, 31)), (last.From, last.To, last.Price, last.Day));
    }

    [Fact]
    public void Wizz_timetable_skips_sold_out_and_check_price_days()
    {
        var json = """
            {"outboundFlights":[
              {"departureStation":"KTW","arrivalStation":"LTN","departureDate":"2027-02-01T00:00:00","price":{"amount":0,"currencyCode":"PLN"},"priceType":"soldOut","departureDates":[]},
              {"departureStation":"KTW","arrivalStation":"LTN","departureDate":"2027-02-02T00:00:00","price":{"amount":99,"currencyCode":"PLN"},"priceType":"checkPrice","departureDates":["2027-02-02T09:00:00"]},
              {"departureStation":"KTW","arrivalStation":"LTN","departureDate":"2027-02-03T00:00:00","price":{"amount":79,"currencyCode":"PLN"},"priceType":"price","departureDates":["2027-02-03T18:00:00","2027-02-03T07:10:00"]}
            ],"returnFlights":null}
            """;
        var f = Assert.Single(WizzJson.Timetable(json, Fixture.Now));
        Assert.Equal(new DateTime(2027, 2, 3, 7, 10, 0), f.Departure);
        Assert.Equal([new TimeOnly(7, 10), new TimeOnly(18, 0)], f.Times);
    }

    [Fact]
    public void Wizz_route_map_and_api_version()
    {
        var routes = WizzJson.Routes(Fixture.Read("wizz-map.json"));
        Assert.Contains(routes, r => r.From == "KTW" && r.To == "LTN" && r.Since == new DateOnly(2026, 12, 16));
        Assert.Equal(3, routes.Count(r => r.From == "WAW"));
        Assert.Equal("29.32.1", WizzJson.ApiVersion("""<script>window.x={apiUrl:"https://be.wizzair.com/29.32.1/Api",b:1}</script>"""));
        Assert.Null(WizzJson.ApiVersion("<html>maintenance</html>"));
    }

    [Fact]
    public void Broken_or_empty_answers_give_no_fares()
    {
        Assert.Empty(RyanairJson.OneWay("{}", Fixture.Now));
        Assert.Empty(RyanairJson.Routes("{\"message\":\"error\"}", "WMI"));
        Assert.Empty(WizzJson.Timetable("{\"outboundFlights\":[]}", Fixture.Now));
        Assert.Empty(WizzJson.Routes("{}"));
    }

    [Fact]
    public void Days_with_flights_from_ryanair_and_wizz_air()
    {
        Assert.Equal([new DateOnly(2027, 3, 28), new DateOnly(2027, 3, 30)], RyanairJson.Dates("""["2027-03-30","2027-03-28"]"""));
        Assert.Equal([new DateOnly(2026, 12, 17), new DateOnly(2026, 12, 19)],
            WizzJson.FlightDates("""{"flightDates":["2026-12-19T00:00:00","2026-12-17T00:00:00"]}"""));
        Assert.Empty(WizzJson.FlightDates("""{"validationCodes":["InvalidTimeDateRange"]}"""));
    }
}
