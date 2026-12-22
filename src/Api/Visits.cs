using Microsoft.EntityFrameworkCore;

namespace Api;

/// <summary>What the page reports when it is opened or a tab is switched – no addresses, no cookies, nothing personal.</summary>
public record VisitDto(string? Tab, bool Page = false, bool FirstToday = false, string? Device = null, string? Lang = null, string? Ref = null);

public record DayVisits(DateOnly Day, int Views, int Visitors);
public record StatsDto(IReadOnlyList<DayVisits> Days, int Views, int Visitors, IReadOnlyDictionary<string, IReadOnlyList<KeyValuePair<string, int>>> By);

/// <summary>The stats page key (Stats:Key in settings – never in the repository). Empty – no stats page.</summary>
public record StatsKey(string? Value);

public static class Visits
{
    static readonly string[] Tabs = ["routes", "match", "day", "trip", "route", "watch", "tickets", "club"];

    /// <summary>
    /// Only known values are counted (anything else becomes "other"), so the table stays small whatever a client sends;
    /// the referring site is cut to its host ("www.google.com" → "google.com").
    /// </summary>
    public static IEnumerable<(string Kind, string Key)> Counters(VisitDto v)
    {
        if (v.Tab is { } t) yield return ("tab", Tabs.Contains(t) ? t : "other");
        if (!v.Page) yield break;
        yield return ("view", "");
        if (v.FirstToday) yield return ("visitor", "");
        yield return ("device", v.Device is "phone" or "desktop" ? v.Device : "other");
        yield return ("lang", v.Lang is "pl" or "en" ? v.Lang : "other");
        yield return ("ref", Host(v.Ref));
    }

    public static string Host(string? referrer)
    {
        if (string.IsNullOrWhiteSpace(referrer)) return "direct";
        var h = Uri.TryCreate(referrer, UriKind.Absolute, out var u) ? u.Host : referrer;
        h = h.ToLowerInvariant();
        if (h.StartsWith("www.")) h = h[4..];
        if (h.StartsWith("m.") || h.StartsWith("l.") || h.StartsWith("lm.")) h = h[(h.IndexOf('.') + 1)..];   // m.facebook.com, l.facebook.com
        if (h.Contains("google.")) return "google";
        return h.Length is > 0 and <= 64 && h.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-') ? h : "other";
    }

    public static async Task Count(Db db, DateOnly day, VisitDto v)
    {
        foreach (var (kind, key) in Counters(v))
        {
            var done = await db.Visits.Where(x => x.Day == day && x.Kind == kind && x.Key == key)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Count, x => x.Count + 1));
            if (done > 0) continue;
            db.Visits.Add(new VisitCount { Day = day, Kind = kind, Key = key, Count = 1 });
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException)          // two visits at the same moment: the other one added the row
            {
                db.ChangeTracker.Clear();
                await db.Visits.Where(x => x.Day == day && x.Kind == kind && x.Key == key)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.Count, x => x.Count + 1));
            }
        }
    }

    public static async Task<StatsDto> Stats(Db db, DateOnly today, int days)
    {
        var first = today.AddDays(-(days - 1));
        var rows = await db.Visits.Where(x => x.Day >= first).ToListAsync();
        int Sum(DateOnly d, string kind) => rows.Where(r => r.Day == d && r.Kind == kind).Sum(r => r.Count);
        var list = Enumerable.Range(0, days).Select(i => first.AddDays(i)).Select(d => new DayVisits(d, Sum(d, "view"), Sum(d, "visitor"))).Reverse().ToList();
        var by = new[] { "tab", "ref", "device", "lang" }.ToDictionary(k => k, k => (IReadOnlyList<KeyValuePair<string, int>>)rows.Where(r => r.Kind == k)
            .GroupBy(r => r.Key).Select(g => new KeyValuePair<string, int>(g.Key, g.Sum(r => r.Count))).OrderByDescending(x => x.Value).ToList());
        return new(list, list.Sum(d => d.Views), list.Sum(d => d.Visitors), by);
    }

    public static void MapVisitEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/visit", async (VisitDto v, Db db, TimeProvider clock) =>
        {
            await Visits.Count(db, DateOnly.FromDateTime(clock.GetLocalNow().DateTime), v);
            return Results.NoContent();
        }).RequireRateLimiting("api");

        // the numbers – only with the key; without a key set, the page does not exist
        app.MapGet("/api/stats", async (HttpContext ctx, StatsKey key, Db db, TimeProvider clock, int? days) =>
        {
            if (string.IsNullOrEmpty(key.Value)) return Results.NotFound();
            var given = ctx.Request.Headers["X-Stats-Key"].ToString().Trim();
            if (!System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                    System.Text.Encoding.UTF8.GetBytes(given), System.Text.Encoding.UTF8.GetBytes(key.Value)))
                return Results.Json(new { error = Lang.T("Wrong key.", "Zły klucz.") }, statusCode: 401);
            return Results.Ok(await Visits.Stats(db, DateOnly.FromDateTime(clock.GetLocalNow().DateTime), Math.Clamp(days ?? 30, 1, 400)));
        }).RequireRateLimiting("api");
    }
}
