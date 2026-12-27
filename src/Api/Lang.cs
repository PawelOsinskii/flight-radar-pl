namespace Api;

/// <summary>
/// The page's language for this request (header X-Lang: pl / en, default English): messages and city names.
/// Set once per request by the middleware below; async code of the request sees it.
/// </summary>
public static class Lang
{
    static readonly AsyncLocal<bool> polish = new();
    public static bool Pl => polish.Value;
    public static string T(string en, string pl) => Pl ? pl : en;
    /// <summary>An airline's page in the reader's language.</summary>
    public static string? Url(string? url) => Pl && url is not null ? Domain.Airlines.InPolish(url) : url;

    public static void UseLanguage(this WebApplication app) => app.Use(async (ctx, next) =>
    {
        var h = ctx.Request.Headers["X-Lang"].ToString();
        polish.Value = h.StartsWith("pl", StringComparison.OrdinalIgnoreCase) || ctx.Request.Query["lang"] == "pl";
        await next();
    });
}
