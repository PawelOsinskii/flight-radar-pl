using Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    readonly string db = Path.Combine(Path.GetTempPath(), $"flight-radar-test-{Guid.NewGuid():N}.db");
    public DemoWeb Web { get; } = new(Path.Combine(AppContext.BaseDirectory, "Fixtures"));
    /// <summary>"" – as without a Travelpayouts token (only Ryanair and Wizz Air).</summary>
    public string Token { get; init; } = "test";
    /// <summary>Run on PostgreSQL (as in the cloud) instead of SQLite: the server's connection string – a fresh database is made for the test.</summary>
    public string? Postgres { get; init; }
    string? pgDatabase;
    /// <summary>Extra settings for one test (e.g. the WhatsApp number of the ticket offers).</summary>
    public Dictionary<string, string> Settings { get; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if (Postgres is not null)
        {
            pgDatabase = $"fr_test_{Guid.NewGuid():N}";
            builder.UseSetting("ConnectionStrings:Db", $"{Postgres};Database={pgDatabase}");
        }
        builder.UseSetting("DbPath", db);
        builder.UseSetting("Today", "2026-12-15");
        builder.UseSetting("NoWarmUp", "true");   // tests count the requests they cause
        builder.UseSetting("Travelpayouts:Token", Token);
        builder.UseSetting("Tickets:WhatsApp", "");   // not the number saved on this computer
        foreach (var (k, v) in Settings) builder.UseSetting(k, v);
        builder.ConfigureServices(s => s.AddSingleton<IWeb>(Web));
    }

    protected override void Dispose(bool disposing)
    {
        if (pgDatabase is not null)
            try
            {
                using var scope = Services.CreateScope();
                scope.ServiceProvider.GetRequiredService<Api.Db>().Database.EnsureDeleted();
            }
            catch (Exception) { /* the server is gone – nothing to clean */ }
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(db); } catch (IOException) { }
    }
}
