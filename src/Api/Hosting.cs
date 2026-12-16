using Microsoft.EntityFrameworkCore;

namespace Api;

/// <summary>Once a day (and soon after start): drops old airline answers and prices of past days – see <see cref="Database.Prune"/>.</summary>
public sealed class PruneWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<PruneWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try { await Task.Delay(TimeSpan.FromMinutes(1), stop); } catch (OperationCanceledException) { return; }
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var (answers, prices) = await Database.Prune(scope.ServiceProvider.GetRequiredService<Db>(), clock.GetUtcNow().UtcDateTime);
                if (answers + prices > 0) logger.LogInformation("Pruned {Answers} old answers and {Prices} old prices", answers, prices);
            }
            catch (Exception e) when (e is not OperationCanceledException) { logger.LogWarning("Pruning failed: {Error}", e.Message); }
            try { await Task.Delay(TimeSpan.FromDays(1), stop); } catch (OperationCanceledException) { return; }
        }
    }
}

public static class Visitor
{
    /// <summary>
    /// The visitor's address for the request limit. Google's front end (Cloud Run) adds the address the visitor connected
    /// from at the end of X-Forwarded-For – earlier entries could be typed in by the visitor, so only the last one counts.
    /// Without the header (this computer, tests of the page) there is no limit: null.
    /// </summary>
    public static string? Address(HttpContext ctx)
    {
        var forwarded = ctx.Request.Headers["X-Forwarded-For"].ToString();
        var last = forwarded.Split(',').Select(x => x.Trim()).LastOrDefault(x => x.Length > 0);
        return last;
    }
}
