using Api;
using Domain;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Database (saved airline responses and price history) on your computer: %LOCALAPPDATA%\FlightRadar\flights.db
var dbPath = builder.Configuration["DbPath"] ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlightRadar", "flights.db");
Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);
builder.Services.AddDbContext<Db>(o => o.UseSqlite($"Data Source={dbPath}"));

var fixedToday = builder.Configuration["Today"];
builder.Services.AddSingleton<TimeProvider>(fixedToday is { Length: > 0 }
    ? new FixedDayClock(DateOnly.Parse(fixedToday, System.Globalization.CultureInfo.InvariantCulture))
    : TimeProvider.System);

builder.Services.AddSingleton(_ => AirportBook.FromCsv(
    new StreamReader(Path.Combine(AppContext.BaseDirectory, "Data", "airports.csv")),
    new StreamReader(Path.Combine(AppContext.BaseDirectory, "Data", "names.csv"))));
// clubs of the European top divisions with their stadiums (Wikidata, built by tools/teams.py)
builder.Services.AddSingleton(_ => TeamBook.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "teams.json"))));
// --Demo true: no internet, saved airline responses from samples/airlines (browser tests, screenshots)
if (builder.Configuration.GetValue<bool>("Demo"))
{
    builder.Services.AddSingleton<IWeb>(new DemoWeb(Path.Combine(AppContext.BaseDirectory, "Demo")));
    if (fixedToday is not { Length: > 0 })
        builder.Services.AddSingleton<TimeProvider>(new FixedDayClock(new DateOnly(2026, 12, 15)));
}
else builder.Services.AddHttpClient<IWeb, Web>(c => c.Timeout = TimeSpan.FromSeconds(25));
builder.Services.AddScoped<CacheStore>();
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
builder.Services.AddScoped<Football>();
builder.Services.AddScoped<TransitPlanner>();
builder.Services.AddSingleton<FetchQueue>();
builder.Services.AddHostedService<FetchWorker>();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

var app = builder.Build();
using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<Db>().Database.Migrate();

app.UseLanguage();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapFlightEndpoints();
app.MapMatchEndpoints();
app.MapWatchEndpoints();
app.MapFallbackToFile("index.html");
app.Run();

public partial class Program;
