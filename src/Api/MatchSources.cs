using Domain;

namespace Api;

/// <summary>Fixture lists from fixturedownload.com (free, no key), saved for 12 hours. A feed that fails is skipped with a note.</summary>
public sealed class Football(CacheStore cache, IWeb web, TeamBook teams, Notes notes, TimeProvider clock)
{
    public async Task<List<Fixture>> Upcoming()
    {
        var today = DateOnly.FromDateTime(clock.GetLocalNow().Date);
        var season = Competitions.Season(today);
        var list = new List<Fixture>();
        foreach (var c in Competitions.All)
        {
            try
            {
                var hit = await cache.GetOrLoad($"fx:{c.Slug}:{season}", TimeSpan.FromHours(12), () => web.Get(Competitions.FeedUrl(c, season)));
                list.AddRange(FixtureJson.Parse(hit.Body, c, teams).Where(f => DateOnly.FromDateTime(f.KickoffUtc) >= today));
            }
            catch (WebFailure e) when (e.Status == 404) { /* no feed for this competition this season */ }
            catch (Exception e) { notes.Add(Lang.T("The fixture lists are not responding – pick the date and time yourself.", "Terminarze nie odpowiadają – wpisz datę i godzinę sam."), e); }
        }
        return list.OrderBy(f => f.KickoffUtc).ToList();
    }

    public async Task<List<Fixture>> ForTeam(Team team) =>
        (await Upcoming()).Where(f => f.HomeTeam?.Id == team.Id || f.AwayTeam?.Id == team.Id).ToList();
}

/// <summary>Public transport from the airport to the stadium (Transitous), saved for a day. Null when it finds nothing.</summary>
public sealed class TransitPlanner(CacheStore cache, IWeb web, ILogger<TransitPlanner> logger, TimeProvider clock)
{
    public async Task<(Transit? Best, bool Typical)> Plan(Airport from, double lat, double lon, DateTime arriveByUtc)
    {
        var today = DateOnly.FromDateTime(clock.GetLocalNow().Date);
        var (at, typical) = TransitJson.AskFor(arriveByUtc, today);
        var url = TransitJson.Url(from, lat, lon, at);
        try
        {
            var hit = await cache.GetOrLoad($"transit:{from.Iata}:{lat:F3}:{lon:F3}:{at:yyyyMMddHH}", TimeSpan.FromHours(24), () => web.Get(url));
            return (TransitJson.Best(hit.Body, at), typical);
        }
        catch (Exception e)
        {
            logger.LogWarning("Transitous: {Message}", e.Message);
            return (null, typical);
        }
    }
}
