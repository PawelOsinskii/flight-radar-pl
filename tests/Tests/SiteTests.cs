using Domain;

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
        Assert.Equal("https://flytomatch.com/?lang=pl", R("dolecnamecz.pl"));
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
        Assert.Contains("<loc>https://flytomatch.com/?lang=pl</loc>", Site.Sitemap("flytomatch.com"));
    }
}
