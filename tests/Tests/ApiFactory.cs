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

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("DbPath", db);
        builder.UseSetting("Today", "2026-12-15");
        builder.UseSetting("Travelpayouts:Token", Token);
        builder.ConfigureServices(s => s.AddSingleton<IWeb>(Web));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(db); } catch (IOException) { }
    }
}
