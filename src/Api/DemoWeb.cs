using System.Collections.Concurrent;

namespace Api;

/// <summary>
/// Demo mode and tests: real airline responses saved once (samples/airlines) instead of the internet.
/// "Today" is 15 Dec 2026; full data covers January 2027 from Warsaw (e.g. 16 Jan, the weekend of 15–18 Jan, the Barcelona route)
/// and Inter – Juventus at San Siro on 10 Jan 2027 (Modlin ⇄ Bergamo, Serie A fixtures, bus to the stadium).
/// Counts requests and can "break" chosen addresses – for tests.
/// </summary>
public sealed class DemoWeb(string dir) : IWeb
{
    string Read(string name) => File.ReadAllText(Path.Combine(dir, name));
    public ConcurrentQueue<string> Calls { get; } = new();
    public HashSet<string> Broken { get; } = [];
    /// <summary>Tests: an answer for any address containing the key (checked first).</summary>
    public Dictionary<string, string> Extra { get; } = [];
    public string WizzVersion { get; set; } = "29.32.1";
    public bool WizzOldVersionFirst { get; set; }

    public Task<string> Get(string url, IReadOnlyDictionary<string, string>? headers = null, CancellationToken ct = default)
    {
        Calls.Enqueue("GET " + url);
        foreach (var b in Broken) if (url.Contains(b)) throw new WebFailure(new Uri(url).Host, 500);
        foreach (var (k, v) in Extra) if (url.Contains(k)) return Ok(v);
        if (url.Contains("api.nbp.pl")) return Ok("""[{"table":"A","rates":[{"currency":"euro","code":"EUR","mid":4.25},{"currency":"funt","code":"GBP","mid":5.10}]}]""");
        if (url.Contains("/searchWidget/routes/pl/airport/WMI")) return Ok(Read("ryanair-routes.json"));
        if (url.Contains("/searchWidget/routes/")) throw new WebFailure("www.ryanair.com", 404);
        if (url.Contains("oneWayFares?departureAirportIataCode=WMI&outboundDepartureDateFrom=2027-01-16")) return Ok(Read("ryanair-oneway.json"));
        if (url.Contains("oneWayFares?departureAirportIataCode=WMI&outboundDepartureDateFrom=2027-01-01&outboundDepartureDateTo=2027-01-31")) return Ok(Read("ryanair-month.json"));
        if (url.Contains("oneWayFares?")) return Ok("""{"fares":[]}""");
        if (url.Contains("/oneWayFares/WMI/BGY/cheapestPerDay")) return Ok(Read("ryanair-perday.json"));
        if (url.Contains("/oneWayFares/BGY/WMI/cheapestPerDay?outboundMonthOfDate=2027-01")) return Ok(Read("ryanair-perday-back.json"));
        if (url.Contains("/cheapestPerDay")) return Ok("""{"outbound":{"fares":[]}}""");
        if (url.Contains("roundTripFares?departureAirportIataCode=WMI&outboundDepartureDateFrom=2027-01-15")) return Ok(Read("ryanair-roundtrip.json"));
        if (url.Contains("roundTripFares?")) return Ok("""{"fares":[]}""");
        if (url.Contains("www.wizzair.com/pl-pl"))
        {
            var v = WizzOldVersionFirst ? "1.0.0" : WizzVersion;
            WizzOldVersionFirst = false;
            return Ok($$"""<html><script>window.cfg={apiUrl:"https://be.wizzair.com/{{v}}/Api"}</script></html>""");
        }
        if (url.Contains("/Api/asset/map")) return Ok(Read("wizz-map.json"));
        if (url.Contains("/oneWayFares/WMI/LIS/availabilities")) return Ok("""["2027-03-28","2027-03-30"]""");
        if (url.Contains("/oneWayFares/LIS/WMI/availabilities")) return Ok("""["2027-03-29"]""");
        if (url.Contains("/availabilities")) return Ok("[]");
        if (url.Contains("/Api/search/flightDates?departureStation=WAW&arrivalStation=FCO")) return Ok("""{"flightDates":["2027-03-02T00:00:00"]}""");
        if (url.Contains("/Api/search/flightDates")) return Ok("""{"flightDates":[]}""");
        if (url.Contains("api.travelpayouts.com/v1/prices/direct?origin=WAW&")) return Ok(Read("tp-direct-waw.json"));
        if (url.Contains("api.travelpayouts.com/v1/prices/direct")) return Ok("""{"success":true,"data":{}}""");
        if (url.Contains("prices_for_dates?origin=WAW&destination=LIS&departure_at=2027-01&")) return Ok(Read("tp-waw-lis.json"));
        if (url.Contains("prices_for_dates?origin=LIS&destination=WAW&departure_at=2027-01&")) return Ok(Read("tp-lis-waw.json"));
        if (url.Contains("prices_for_dates?origin=WAW&departure_at=2027-01-15&return_at=2027-01-17&")) return Ok(Read("tp-return-waw.json"));
        if (url.Contains("api.travelpayouts.com/v1/prices/cheap?origin=WAW&")) return Ok(Read("tp-cheap-waw.json"));
        if (url.Contains("api.travelpayouts.com/v1/prices/cheap")) return Ok("""{"success":true,"data":{}}""");
        if (url.Contains("prices_for_dates?origin=WAW&destination=YTO&")) return Ok(Read("tp-waw-yto.json"));
        if (url.Contains("prices_for_dates?origin=WAW&destination=NYC&")) return Ok(Read("tp-waw-nyc.json"));
        if (url.Contains("api.travelpayouts.com/aviasales/v3/prices_for_dates")) return Ok("""{"success":true,"data":[]}""");
        if (url.Contains("fixturedownload.com/feed/json/serie-a-2026")) return Ok(Read("fixtures-serie-a.json"));
        if (url.Contains("fixturedownload.com/feed/json/")) return Ok("[]");
        if (url.Contains("api.transitous.org") && url.Contains("fromPlace=45.6694,9.7089")) return Ok(Read("transit-bgy-sansiro.json"));
        if (url.Contains("api.transitous.org")) return Ok("""{"itineraries":[]}""");
        throw new InvalidOperationException("Unexpected address in a test: " + url);
    }

    public Task<string> PostJson(string url, string json, IReadOnlyDictionary<string, string>? headers = null, CancellationToken ct = default)
    {
        Calls.Enqueue("POST " + url + " " + json);
        if (!url.Contains($"/{WizzVersion}/")) throw new WebFailure("be.wizzair.com", 404);
        foreach (var b in Broken) if (json.Contains(b)) throw new WebFailure("be.wizzair.com", 500);
        if (json.Contains("\"departureStation\":\"WAW\",\"arrivalStation\":\"BCN\"")) return Ok(Read("wizz-timetable.json"));
        return Ok("""{"outboundFlights":[],"returnFlights":[]}""");
    }

    static Task<string> Ok(string s) => Task.FromResult(s);
}
