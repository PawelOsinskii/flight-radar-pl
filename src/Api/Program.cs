using Api;
using Domain;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.UseCloudLogs();

// Database (saved airline responses and price history): in the cloud PostgreSQL (ConnectionStrings:Db, e.g. Neon),
// on your computer SQLite in %LOCALAPPDATA%\FlightRadar\flights.db
var cloudDb = builder.Configuration.GetConnectionString("Db");
if (cloudDb is { Length: > 0 })
    builder.Services.AddDbContext<Db, PgDb>(o => o.UseNpgsql(Database.NpgsqlConnectionString(cloudDb)));
else
{
    var dbPath = builder.Configuration["DbPath"] ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlightRadar", "flights.db");
    Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);
    builder.Services.AddDbContext<Db>(o => o.UseSqlite($"Data Source={dbPath}"));
}

var fixedToday = builder.Configuration["Today"];
builder.Services.AddSingleton<TimeProvider>(fixedToday is { Length: > 0 }
    ? new FixedDayClock(DateOnly.Parse(fixedToday, System.Globalization.CultureInfo.InvariantCulture))
    : TimeProvider.System);

builder.Services.AddSingleton(_ => AirportBook.FromCsv(
    new StreamReader(Path.Combine(AppContext.BaseDirectory, "Data", "airports.csv")),
    new StreamReader(Path.Combine(AppContext.BaseDirectory, "Data", "names.csv"))));
// clubs of the European top divisions with their stadiums (Wikidata, built by tools/teams.py)
builder.Services.AddSingleton(_ => TeamBook.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "teams.json")), File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "sites.json"))));
// --Demo true: no internet, saved airline responses from samples/airlines (browser tests, screenshots)
if (builder.Configuration.GetValue<bool>("Demo"))
{
    builder.Services.AddSingleton<IWeb>(new DemoWeb(Path.Combine(AppContext.BaseDirectory, "Demo")));
    if (fixedToday is not { Length: > 0 })
        builder.Services.AddSingleton<TimeProvider>(new FixedDayClock(new DateOnly(2026, 12, 15)));
}
else builder.Services.AddHttpClient<IWeb, Web>(c => c.Timeout = TimeSpan.FromSeconds(25));
builder.Services.AddScoped<CacheStore>();
builder.Services.AddSingleton<Recent>();
builder.Services.AddScoped<Notes>();
builder.Services.AddScoped<Rates>();
builder.Services.AddScoped<PriceLog>();
builder.Services.AddScoped<Ryanair>();
builder.Services.AddScoped<Wizz>();
// API keys live only in user-secrets on this computer (also read when started by start.cmd); settings or the command line win
builder.Services.AddSingleton(new TravelpayoutsToken(builder.Configuration["Travelpayouts:Token"]
    ?? new ConfigurationBuilder().AddUserSecrets<Program>(optional: true).Build()["Travelpayouts:Token"]
    ?? (builder.Configuration.GetValue<bool>("Demo") ? "demo" : null)));
builder.Services.AddScoped<Travelpayouts>();
// partner links (e.g. Travelpayouts for Booking.com): a template with {url}, kept out of the repository like the token
builder.Services.AddSingleton(new PartnerLinks(builder.Configuration["Partners:Booking"]
    ?? new ConfigurationBuilder().AddUserSecrets<Program>(optional: true).Build()["Partners:Booking"]));
// the visit stats page key – kept out of the repository (environment / user-secrets)
builder.Services.AddSingleton(new StatsKey((builder.Configuration["Stats:Key"]
    ?? new ConfigurationBuilder().AddUserSecrets<Program>(optional: true).Build()["Stats:Key"])?.Trim()));
builder.Services.AddSingleton(new ExtraList(builder.Configuration["Fixtures:ExtraUrl"]?.Trim(), builder.Configuration["Fixtures:ExtraKey"]?.Trim()));
builder.Services.AddScoped<Football>();
builder.Services.AddSingleton<FixtureMemory>();
// smaller answers: the page (~470 kB of script) and the API's JSON go out compressed (Brotli / gzip)
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.Providers.Add<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProvider>();
    o.Providers.Add<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProvider>();
    o.MimeTypes = Microsoft.AspNetCore.ResponseCompression.ResponseCompressionDefaults.MimeTypes.Concat(["image/svg+xml"]);
});
builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProviderOptions>(o => o.Level = System.IO.Compression.CompressionLevel.Fastest);
if (!builder.Configuration.GetValue<bool>("NoWarmUp")) builder.Services.AddHostedService<FixtureWarmup>();
builder.Services.AddScoped<TransitPlanner>();
builder.Services.AddSingleton<FetchQueue>();
builder.Services.AddHostedService<FetchWorker>();
builder.Services.AddHostedService<PruneWorker>();
// on the internet: at most 240 API requests a minute from one address (the page polls every 2.5 s while results arrive),
// so nobody can make the app hammer the airlines' sites
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("api", ctx => Visitor.Address(ctx) is { } ip
        ? System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(ip,
            _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 240, Window = TimeSpan.FromMinutes(1) })
        : System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter(""));
});
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<Db>();
    db.Database.Migrate();
    // --CopyFrom "C:\…\flights.db": copy the history saved on this computer into the cloud database, then stop
    if (app.Configuration["CopyFrom"] is { Length: > 0 } from)
    {
        var (answers, prices) = await Database.CopyFrom(from, db);
        Console.WriteLine($"Copied {answers} saved answers and {prices} prices.");
        return;
    }
}

// the site's own address (Site:Host, e.g. flytomatch.com): www, the Polish address (Site:PolishHosts) and the Cloud Run address
// lead there; off while it is not set
var siteHost = app.Configuration["Site:Host"]?.Trim();
var polishHosts = (app.Configuration["Site:PolishHosts"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
app.Use(async (ctx, next) =>
{
    if (HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method))
        if (Domain.Site.Redirect(siteHost, polishHosts, ctx.Request.Host.Value ?? "", ctx.Request.Path.Value ?? "/", ctx.Request.QueryString.Value ?? "") is { } to)
        {
            ctx.Response.Redirect(to, permanent: true);
            return;
        }
    await next();
});
if (!string.IsNullOrEmpty(siteHost))
{
    app.MapGet("/robots.txt", () => Results.Text(Domain.Site.Robots(siteHost), "text/plain"));
}
app.UseLanguage();
app.UseFriendlyErrors();
app.UseRateLimiter();
app.UseResponseCompression();
app.UseDefaultFiles();
// Vite names files by their content (index-YdC0qPlT.js): the browser may keep them for a year;
// index.html is checked every time, so a new version shows up at once
var files = new StaticFileOptions
{
    OnPrepareResponse = c => c.Context.Response.Headers.CacheControl =
        c.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "no-cache",
};
app.UseStaticFiles(files);
app.MapFlightEndpoints();
app.MapMatchEndpoints();
app.MapWatchEndpoints();
app.MapVisitEndpoints();
app.MapPages(siteHost);
app.Run();

public partial class Program;
