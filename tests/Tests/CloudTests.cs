using System.Net;
using Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Tests.ApiTests;

namespace Tests;

/// <summary>Runs only where a PostgreSQL server is given (FR_TEST_POSTGRES, e.g. "Host=localhost;Port=5432;Username=postgres;Password=…"): CI and before a deploy.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public static string? Server => Environment.GetEnvironmentVariable("FR_TEST_POSTGRES") is { Length: > 0 } s ? s : null;
    public PostgresFactAttribute() { if (Server is null) Skip = "No PostgreSQL server (FR_TEST_POSTGRES)."; }
}

/// <summary>What only matters on the internet: the cloud database, the request limit, keeping the database small.</summary>
public class CloudTests
{
    [Theory]
    [InlineData("postgresql://app:p%40ss@ep-cool-1.eu-central-1.aws.neon.tech/flights?sslmode=require&channel_binding=require",
        "Host=ep-cool-1.eu-central-1.aws.neon.tech;Database=flights;Username=app;Password=p@ss;SSL Mode=Require;Channel Binding=Require")]
    [InlineData("postgres://u:pw@db.example.com:6543/x", "Host=db.example.com;Database=x;Port=6543;Username=u;Password=pw")]
    [InlineData("Host=localhost;Username=postgres", "Host=localhost;Username=postgres")]
    public void Neon_address_becomes_an_npgsql_connection_string(string given, string expected) =>
        Assert.Equal(expected, Database.NpgsqlConnectionString(given));

    [Fact]
    public async Task One_visitor_is_limited_to_240_api_requests_a_minute_others_are_not()
    {
        using var f = new ApiFactory();
        var c = f.CreateClient();
        HttpStatusCode last = HttpStatusCode.OK;
        for (var i = 0; i < 241; i++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "/api/airports/WAW");
            req.Headers.Add("X-Forwarded-For", $"10.0.0.{i}, 203.0.113.7");   // the first entries can be made up – the last is the real one
            last = (await c.SendAsync(req)).StatusCode;
            if (i < 240) Assert.Equal(HttpStatusCode.OK, last);
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, last);
        using var other = new HttpRequestMessage(HttpMethod.Get, "/api/airports/WAW");
        other.Headers.Add("X-Forwarded-For", "198.51.100.9");
        Assert.Equal(HttpStatusCode.OK, (await c.SendAsync(other)).StatusCode);
        // the page itself is not limited
        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await c.GetAsync("/")).StatusCode);
        // without Google's front end (this computer) – no limit
        for (var i = 0; i < 250; i++) Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/airports/WAW")).StatusCode);
    }

    [Fact]
    public async Task Pruning_drops_answers_unused_for_30_days_and_prices_of_days_long_gone()
    {
        using var f = new ApiFactory();
        using var scope = f.Services.CreateScope();
        await Prune(scope.ServiceProvider.GetRequiredService<Db>());
    }

    [PostgresFact]
    public async Task On_postgresql_one_day_and_price_ratings_work_as_on_sqlite()
    {
        using var f = new ApiFactory { Postgres = PostgresFactAttribute.Server };
        var c = f.CreateClient();
        var j = await UntilReady(c, "/api/day/WAW?date=2027-01-16");
        var fares = j.GetProperty("fares").EnumerateArray().ToList();
        Assert.Equal(18, fares.Count);
        var wizz = fares.Single(x => x.GetProperty("airline").GetString() == "W6");
        Assert.Equal(469m, wizz.GetProperty("pln").GetDecimal());
        Assert.Equal("Expensive", wizz.GetProperty("rating").GetProperty("verdict").GetString());
        Assert.Equal(209m, wizz.GetProperty("rating").GetProperty("median").GetDecimal());
        // answers are saved: a second server on the same database asks nobody
        Assert.True(await f.Services.CreateScope().ServiceProvider.GetRequiredService<Db>().Cache.CountAsync() > 50);
    }

    [PostgresFact]
    public async Task On_postgresql_pruning_works_too()
    {
        using var f = new ApiFactory { Postgres = PostgresFactAttribute.Server };
        f.CreateClient();
        using var scope = f.Services.CreateScope();
        await Prune(scope.ServiceProvider.GetRequiredService<Db>());
    }

    [PostgresFact]
    public async Task The_history_saved_on_this_computer_is_copied_to_the_cloud_once()
    {
        // a local SQLite database with some history
        using var local = new ApiFactory();
        await UntilReady(local.CreateClient(), "/api/day/WAW?date=2027-01-16");
        string path;
        int answers, prices;
        using (var scope = local.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Db>();
            path = db.Database.GetDbConnection().DataSource;
            answers = await db.Cache.CountAsync();
            prices = await db.Prices.CountAsync();
        }

        using var cloud = new ApiFactory { Postgres = PostgresFactAttribute.Server };
        cloud.CreateClient();
        using var s = cloud.Services.CreateScope();
        var target = s.ServiceProvider.GetRequiredService<Db>();
        Assert.Equal((answers, prices), await Database.CopyFrom(path, target));
        Assert.Equal((0, prices), await Database.CopyFrom(path, target));   // answers are not doubled (prices are a history – the copy is meant once)
        Assert.Equal(answers, await target.Cache.CountAsync());
    }

    static async Task Prune(Db db)
    {
        var now = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        db.Cache.AddRange(
            new CacheEntry { Key = "old", Body = "{}", FetchedAtUtc = now.AddDays(-31) },
            new CacheEntry { Key = "recent", Body = "{}", FetchedAtUtc = now.AddDays(-29) });
        db.Prices.AddRange(
            new PriceRow { Airline = "FR", FromKey = "WAW", ToKey = "BCN", Day = new DateOnly(2026, 11, 9), Pln = 100, ObservedAtUtc = now.AddDays(-60) },
            new PriceRow { Airline = "FR", FromKey = "WAW", ToKey = "BCN", Day = new DateOnly(2026, 11, 10), Pln = 100, ObservedAtUtc = now.AddDays(-60) },
            new PriceRow { Airline = "FR", FromKey = "WAW", ToKey = "BCN", Day = new DateOnly(2027, 1, 16), Pln = 100, ObservedAtUtc = now });
        await db.SaveChangesAsync();
        Assert.Equal((1, 1), await Database.Prune(db, now));
        Assert.Equal(["recent"], await db.Cache.Select(c => c.Key).ToListAsync());
        Assert.Equal(2, await db.Prices.CountAsync());
    }
}
