namespace Domain;

/// <summary>
/// The site's own address (e.g. flytomatch.com): requests to other addresses of the same service are sent there.
/// www → the address without www; a Polish address (e.g. dolecnamecz.pl) → the same page in Polish; the Cloud Run
/// address (*.run.app) → only pages, the API stays there (the deploy check, links already shared).
/// </summary>
public static class Site
{
    /// <returns>Where to send the request, or null to answer it here.</returns>
    public static string? Redirect(string? main, IReadOnlyCollection<string> polishHosts, string host, string path, string query)
    {
        if (string.IsNullOrWhiteSpace(main)) return null;
        main = main.Trim().ToLowerInvariant();
        host = host.Split(':')[0].Trim().ToLowerInvariant();
        var bare = host.StartsWith("www.") ? host[4..] : host;
        var target = $"https://{main}{path}";
        if (host == main) return null;
        if (bare == main) return target + query;
        if (polishHosts.Any(p => p.Trim().ToLowerInvariant() is var x && x.Length > 0 && (bare == x)))
            return target + WithPolish(query);
        if (host.EndsWith(".run.app") && !path.StartsWith("/api", StringComparison.OrdinalIgnoreCase)) return target + query;
        return null;
    }

    static string WithPolish(string query)
    {
        var parts = query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).Where(p => !p.StartsWith("lang=")).Append("lang=pl");
        return "?" + string.Join('&', parts);
    }

    public static string Robots(string main) => $"User-agent: *\nAllow: /\nDisallow: /api/\nSitemap: https://{main}/sitemap.xml\n";

    public static string Sitemap(string main) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n" +
        $"  <url><loc>https://{main}/</loc></url>\n  <url><loc>https://{main}/?lang=pl</loc></url>\n</urlset>\n";
}
