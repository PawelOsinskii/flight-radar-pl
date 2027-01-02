using Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

public class SiteTests
{
    static readonly string[] Pl = ["dolecnamecz.pl"];
    static string? R(string host, string path = "/", string query = "") => Site.Redirect("flytomatch.com", Pl, host, path, query);

    [Fact]
    public void Other_addresses_go_to_the_main_one()
    {
        Assert.Null(R("flytomatch.com"));
        Assert.Equal("https://flytomatch.com/match?x=1", R("www.flytomatch.com", "/match", "?x=1"));
        Assert.Equal("https://flytomatch.com/pl/", R("dolecnamecz.pl"));
        Assert.Equal("https://flytomatch.com/pl/mecz/napoli", R("dolecnamecz.pl", "/pl/mecz/napoli"));
        Assert.Equal("https://flytomatch.com/trip?a=1&lang=pl", R("www.dolecnamecz.pl:443", "/trip", "?a=1&lang=en"));
        Assert.Equal("https://flytomatch.com/", R("flight-radar-123.europe-west1.run.app"));
        Assert.Null(R("flight-radar-123.europe-west1.run.app", "/api/airports/WAW"));   // the deploy check and shared links stay
        Assert.Null(R("localhost:5070"));
    }

    [Fact]
    public void Without_a_main_address_nothing_moves()
    {
        Assert.Null(Site.Redirect("", Pl, "dolecnamecz.pl", "/", ""));
        Assert.Null(Site.Redirect(null, Pl, "x.run.app", "/", ""));
    }

    [Fact]
    public void Robots_and_sitemap_name_the_main_address()
    {
        Assert.Contains("Sitemap: https://flytomatch.com/sitemap.xml", Site.Robots("flytomatch.com"));
        var map = Api.Pages.Sitemap("https://flytomatch.com");
        Assert.Contains("<loc>https://flytomatch.com/pl/mecz/inter-mediolan</loc>", map);
        Assert.Contains("hreflang=\"en\" href=\"https://flytomatch.com/en/match/inter-milan\"", map);
        Assert.Equal(2 * (ClubPages.All.Count + 3), System.Xml.Linq.XDocument.Parse(map).Root!.Elements().Count());
    }
}

/// <summary>The pages search engines read: every club is right, both languages point to each other, wrong addresses are "not found".</summary>
public class PageTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    static readonly TeamBook Teams = TeamBook.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "teams.json")));
    static readonly AirportBook Book = AirportBook.FromCsv(new StreamReader(Path.Combine(AppContext.BaseDirectory, "Data", "airports.csv")), new StreamReader(Path.Combine(AppContext.BaseDirectory, "Data", "names.csv")));

    [Fact]
    public void Every_club_page_has_its_club_its_own_address_and_an_airport_near()
    {
        foreach (var c in ClubPages.All)
        {
            var t = Teams.Find(c.TeamId);
            Assert.True(t is { Venue: not null }, c.En);
            // the right club behind the number: a word of the name is in the team book's name
            Assert.True(Teams.Match(c.En, null, t!.Country)?.Id == c.TeamId || Text.Normalize(t.Name).Contains(Text.Normalize(c.Pl)) || Text.Normalize(t.Name).Contains(Text.Normalize(c.En.Split(' ')[^1])) || Text.Normalize(t.Name).Contains(Text.Normalize(c.En.Split(' ')[0])), $"{c.En} / {t.Name}");
            Assert.NotEmpty(ClubPages.Around(Book, t));
            Assert.Matches("^[a-z0-9-]+$", c.SlugEn); Assert.Matches("^[a-z0-9-]+$", c.SlugPl);
        }
        Assert.Equal(ClubPages.All.Count, ClubPages.All.Select(c => c.SlugPl).Distinct().Count());
        Assert.Equal(ClubPages.All.Count, ClubPages.All.Select(c => c.SlugEn).Distinct().Count());
    }

    [Fact]
    public void Direct_flights_are_joined_by_airport_whichever_way_the_route_is_written()
    {
        var a = ClubPages.Airports(Book, Book.Find("BGY")!, 50, [new("BGY", "WMI", "FR"), new("KTW", "BGY", "W6"), new("BGY", "KTW", "W4"), new("BGY", "STN", "FR", new DateOnly(2027, 6, 1))], new DateOnly(2026, 12, 15));
        Assert.Equal(["KTW", "WMI"], a.ToPoland.Select(d => d.Airport.Iata));
        Assert.Equal(["Wizz Air"], a.ToPoland[0].Airlines);
        Assert.Equal(TimeSpan.FromMinutes(110), a.Margin);
        Assert.Equal(new DateOnly(2027, 6, 1), a.Countries.Single(c => c.Country == "GB").From[0].Since);
        Assert.Null(a.ToPoland[0].Since);
    }

    [Fact]
    public void Prices_are_shown_from_where_readers_come_but_not_from_the_clubs_own_country()
    {
        var inter = Teams.Find("Q631")!;
        Assert.Equal(["PL", "GB", "IE", "DE"], ClubPages.PricesFrom(inter, pl: true));
        Assert.Equal("GB", ClubPages.PricesFrom(inter, pl: false)[0]);
        var arsenal = Teams.Find(ClubPages.Find("arsenal", false)!.TeamId)!;
        Assert.DoesNotContain("GB", ClubPages.PricesFrom(arsenal, pl: false));

        var now = new DateTime(2027, 1, 2, 0, 0, 0, DateTimeKind.Utc);
        Domain.Fixture F(Team h, int days) => new("Liga", now.AddDays(days), true, h.Name, "Guest", "", h, null);
        List<Domain.Fixture> all = [F(inter, 20), F(inter, 1), F(inter, 9), F(arsenal, 5), F(Teams.Find(ClubPages.Find("napoli", false)!.TeamId)!, 90)];
        Assert.Equal([now.AddDays(5), now.AddDays(9)], ClubPages.ToPrice(Teams, all, "PL", now).Select(x => x.Match.KickoffUtc));   // the next one of each club, soon enough
        Assert.Equal([now.AddDays(9)], ClubPages.ToPrice(Teams, all, "GB", now).Select(x => x.Match.KickoffUtc));
    }

    [Fact]
    public async Task A_price_looked_up_is_on_the_club_page_and_is_not_asked_for_again()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        c.DefaultRequestHeaders.Host = "prices.test";   // ready pages are kept per address
        async Task<List<System.Text.Json.JsonElement>> Due(string from) => System.Text.Json.JsonDocument.Parse(await c.GetStringAsync($"/api/match/clubs?from={from}")).RootElement.EnumerateArray().ToList();
        var match = (await Due("GB")).First(x => x.GetProperty("homeTeam").GetProperty("id").GetString() == "Q631");
        var inter = Teams.Find("Q631")!;
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Api.Db>();
            var at = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
            void Save(string from, string body) => db.Cache.Add(new Api.CacheEntry { Key = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"trip:{from}:{inter.Lat:F3}:{inter.Lon:F3}:{match.GetProperty("kickoffUtc").GetDateTime():yyyyMMddHHmm}"), Body = body, FetchedAtUtc = at });
            Save("GB", """{"Pln":312,"Iata":"STN"}"""); Save("IE", """{"Pln":280,"Iata":"DUB"}"""); Save("DE", """{"Pln":null,"Iata":null}""");
            await db.SaveChangesAsync();
        }
        Assert.DoesNotContain(await Due("GB"), x => x.GetProperty("homeTeam").GetProperty("id").GetString() == "Q631");
        Assert.DoesNotContain(await Due("DE"), x => x.GetProperty("homeTeam").GetProperty("id").GetString() == "Q631");   // looked up, nothing found
        var en = await c.GetStringAsync("/en/match/inter-milan");
        Assert.Contains("return flights from the UK: PLN 312.", en);
        Assert.Contains("From Ireland: PLN 280", en);
        Assert.Contains("out=IE", en);
        Assert.DoesNotContain("From Germany:", en);
        Assert.Contains("Z Wielkiej Brytanii: od 312 zł", await c.GetStringAsync("/pl/mecz/inter-mediolan"));
    }

    async Task<(HttpResponseMessage R, string Html)> Get(string path)
    {
        var c = api.CreateClient(new() { AllowAutoRedirect = false });
        var r = await c.GetAsync(path);
        return (r, await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_club_page_is_complete_without_scripts_in_both_languages()
    {
        api.Web.Extra["/searchWidget/routes/pl/airport/BGY"] = """[{"arrivalAirport":{"code":"WMI"},"operator":"FR"}]""";
        var (r, pl) = await Get("/pl/mecz/inter-mediolan");
        Assert.Equal(System.Net.HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("<html lang=\"pl\">", pl);
        Assert.Contains("<h1>Jak dolecieć na mecz Interu Mediolan</h1>", pl);
        Assert.Contains("Najbliższe lotnisko z bezpośrednim lotem z Polski to <b>Mediolan-Bergamo</b>", pl);
        Assert.Contains("Warszawa-Modlin (Ryanair)", pl);
        Assert.Contains("na stadionie <b>Giuseppe Meazza</b>", pl);   // San Siro is what Milan fans say
        Assert.Contains("na stadionie <b>San Siro</b>", (await Get("/pl/mecz/ac-milan")).Html);
        Assert.Contains("hreflang=\"en\" href=\"http://localhost/en/match/inter-milan\"", pl);
        Assert.Contains("rel=\"canonical\" href=\"http://localhost/pl/mecz/inter-mediolan\"", pl);
        Assert.Contains("/pl/#/match?mode=team&amp;team=Q631", pl);
        var (_, en) = await Get("/en/match/inter-milan");
        Assert.Contains("How to fly to an Inter Milan match", en);
        Assert.DoesNotContain("Mediolan", en.Replace("/pl/mecz/inter-mediolan", ""));
    }

    [Theory]
    [InlineData("/pl/mecz/nie-ma"), InlineData("/en/match/inter-mediolan"), InlineData("/nope"), InlineData("/pl/x/y"), InlineData("/api/nope")]
    public async Task Unknown_addresses_are_not_found(string path)
    {
        var (r, _) = await Get(path);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task Each_language_has_its_home_page_and_the_old_address_leads_there()
    {
        Assert.Equal("/pl/", (await Get("/?lang=pl")).R.Headers.Location?.ToString());
        Assert.Equal("/pl/", (await Get("/pl")).R.Headers.Location?.ToString());
        var index = "<html lang=\"en\"><head><!--head--><title>x</title><!--/head--></head></html>";
        var pl = Api.Pages.HomePage(index, "https://flytomatch.com", true);
        Assert.Contains("<html lang=\"pl\">", pl);
        Assert.Contains("rel=\"canonical\" href=\"https://flytomatch.com/pl/\"", pl);
        Assert.Contains("og-pl.png", pl);
        Assert.DoesNotContain("<title>x</title>", pl);
        Assert.Contains("rel=\"canonical\" href=\"https://flytomatch.com/\"", Api.Pages.HomePage(index, "https://flytomatch.com", false));
        Assert.Equal(System.Net.HttpStatusCode.OK, (await Get("/pl/mecze")).R.StatusCode);
    }
}

/// <summary>The clubs' official sites, where the page sends for match tickets.</summary>
public class ClubSiteTests
{
    static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", name));

    [Fact]
    public void Clubs_know_their_official_site()
    {
        var book = TeamBook.FromJson(Read("teams.json"), Read("sites.json"));
        Assert.Contains("acmilan.com", book.Find("Q1543")!.Site);
        Assert.Null(TeamBook.FromJson(Read("teams.json")).Find("Q1543")!.Site);
        Assert.All(book.All.Where(t => t.Site is not null), t => Assert.Matches("^https?://", t.Site));
    }
}
