using Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Tests.ApiTests;

namespace Tests;

/// <summary>The first price soon: what every search needs first goes first, and saved prices are shown while newer ones are fetched.</summary>
public class FetchQueueTests
{
    static readonly DateOnly January = new(2027, 1, 1);

    [Fact]
    public async Task The_first_things_of_a_new_search_go_before_the_rest_of_a_long_one()
    {
        var q = new FetchQueue();
        for (var i = 0; i < 20; i++) q.Enqueue("W6", "WAW", $"A{i:00}", January, i);
        Assert.Equal("A00", (await q.Next("W6", default)).To);
        q.Enqueue("W6", "KTW", "NEW", January, 0);
        Assert.Equal("NEW", (await q.Next("W6", default)).To);
        Assert.Equal("A01", (await q.Next("W6", default)).To);
    }

    [Fact]
    public async Task A_job_is_taken_once_and_counts_as_waiting_until_it_is_done()
    {
        var q = new FetchQueue();
        Assert.True(q.Enqueue("FR", "WMI", "BGY", January));
        Assert.True(q.Enqueue("FR", "WMI", "BGY", January));
        var job = await q.Next("FR", default);
        Assert.True(q.Has(job.Key));
        Assert.True(q.Enqueue("FR", "WMI", "BGY", January));   // being fetched: waited for, not asked for again
        q.Done(job);
        Assert.False(q.Has(job.Key));
        using var soon = new CancellationTokenSource(100);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => q.Next("FR", soon.Token));
        q.Failed(job);
        Assert.False(q.Enqueue("FR", "WMI", "BGY", January));   // it has just failed: nobody waits for it
    }

    [Theory]
    [InlineData(10, true)]    // some hours old: shown at once, a newer one is fetched
    [InlineData(30, false)]   // older than a day: not shown
    public async Task Prices_some_hours_old_are_shown_while_newer_ones_are_fetched(int hours, bool shown)
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        const string url = "/api/match/flights?lat=45.4781&lon=9.124&country=IT&kickoff=2027-01-10T20:45&fromCity=WMI&fromOnly=true&radius=100&changes=no";
        var ready = await UntilReady(c, url);
        Assert.NotEmpty(ready.GetProperty("trips").EnumerateArray());
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Db>();
            foreach (var e in await db.Cache.Where(x => x.Key.Contains(":month:") || x.Key.StartsWith("w6:tt:")).ToListAsync())
            {
                e.FetchedAtUtc -= TimeSpan.FromHours(hours);
                scope.ServiceProvider.GetRequiredService<Recent>().Keep(e.Key, e.Body, e.FetchedAtUtc);
            }
            await db.SaveChangesAsync();
        }
        var first = await Json(c, url);
        Assert.True(first.GetProperty("pending").GetInt32() > 0);
        Assert.Equal(shown, first.GetProperty("trips").EnumerateArray().Any());
        var again = await UntilReady(c, url);
        Assert.Equal(ready.GetProperty("trips").GetArrayLength(), again.GetProperty("trips").GetArrayLength());
    }
}
