using System.Collections.Concurrent;
using Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

/// <summary>Udawane strony linii: zapisane odpowiedzi zamiast internetu. Liczy zapytania (sprawdzamy zapis odpowiedzi).</summary>
public sealed class FakeWeb : IWeb
{
    public ConcurrentQueue<string> Calls { get; } = new();
    public HashSet<string> Broken { get; } = [];
    public string WizzVersion { get; set; } = "29.32.1";
    public bool WizzOldVersionFirst { get; set; }

    public Task<string> Get(string url, CancellationToken ct = default)
    {
        Calls.Enqueue("GET " + url);
        foreach (var b in Broken) if (url.Contains(b)) throw new WebFailure(new Uri(url).Host, 500);
        if (url.Contains("api.nbp.pl")) return Ok("""[{"table":"A","rates":[{"currency":"euro","code":"EUR","mid":4.25},{"currency":"funt","code":"GBP","mid":5.10}]}]""");
        if (url.Contains("/searchWidget/routes/pl/airport/WMI")) return Ok(Fixture.Read("ryanair-routes.json"));
        if (url.Contains("/searchWidget/routes/")) throw new WebFailure("www.ryanair.com", 404);
        if (url.Contains("oneWayFares?departureAirportIataCode=WMI&outboundDepartureDateFrom=2027-01-16")) return Ok(Fixture.Read("ryanair-oneway.json"));
        if (url.Contains("oneWayFares?")) return Ok("""{"fares":[]}""");
        if (url.Contains("/oneWayFares/WMI/BGY/cheapestPerDay")) return Ok(Fixture.Read("ryanair-perday.json"));
        if (url.Contains("/cheapestPerDay")) return Ok("""{"outbound":{"fares":[]}}""");
        if (url.Contains("roundTripFares?departureAirportIataCode=WMI&outboundDepartureDateFrom=2027-01-15")) return Ok(Fixture.Read("ryanair-roundtrip.json"));
        if (url.Contains("roundTripFares?")) return Ok("""{"fares":[]}""");
        if (url.Contains("www.wizzair.com/pl-pl"))
        {
            var v = WizzOldVersionFirst ? "1.0.0" : WizzVersion;
            WizzOldVersionFirst = false;
            return Ok($$"""<html><script>window.cfg={apiUrl:"https://be.wizzair.com/{{v}}/Api"}</script></html>""");
        }
        if (url.Contains("/Api/asset/map")) return Ok(Fixture.Read("wizz-map.json"));
        throw new InvalidOperationException("Nieoczekiwany adres w teście: " + url);
    }

    public Task<string> PostJson(string url, string json, IReadOnlyDictionary<string, string>? headers = null, CancellationToken ct = default)
    {
        Calls.Enqueue("POST " + url + " " + json);
        if (!url.Contains($"/{WizzVersion}/")) throw new WebFailure("be.wizzair.com", 404);
        foreach (var b in Broken) if (json.Contains(b)) throw new WebFailure("be.wizzair.com", 500);
        if (json.Contains("\"departureStation\":\"WAW\",\"arrivalStation\":\"BCN\"")) return Ok(Fixture.Read("wizz-timetable.json"));
        return Ok("""{"outboundFlights":[],"returnFlights":[]}""");
    }

    static Task<string> Ok(string s) => Task.FromResult(s);
}

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    readonly string db = Path.Combine(Path.GetTempPath(), $"flight-radar-test-{Guid.NewGuid():N}.db");
    public FakeWeb Web { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("DbPath", db);
        builder.UseSetting("Today", "2026-12-15");
        builder.ConfigureServices(s => s.AddSingleton<IWeb>(Web));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(db); } catch (IOException) { }
    }
}
