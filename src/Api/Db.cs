using Microsoft.EntityFrameworkCore;

namespace Api;

/// <summary>A saved airline response – so their servers are not asked more often than needed.</summary>
public class CacheEntry
{
    public string Key { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTime FetchedAtUtc { get; set; }
}

/// <summary>Price history (PLN) – the typical price of a route is computed from it.</summary>
public class PriceRow
{
    public long Id { get; set; }
    public string Airline { get; set; } = "";
    public string FromKey { get; set; } = "";
    public string ToKey { get; set; } = "";
    public DateOnly Day { get; set; }
    public decimal Pln { get; set; }
    public DateTime ObservedAtUtc { get; set; }
}

/// <summary>
/// A visit counter for one day: Kind "view" (page opened) / "visitor" (first visit of a browser that day) / "tab" /
/// "ref" (the site that linked here) / "device" / "lang", Key – which one. Only numbers: no addresses, no cookies.
/// </summary>
public class VisitCount
{
    public DateOnly Day { get; set; }
    public string Kind { get; set; } = "";
    public string Key { get; set; } = "";
    public int Count { get; set; }
}

/// <summary>SQLite on your computer (%LOCALAPPDATA%\FlightRadar\flights.db); in the cloud the same model on PostgreSQL (<see cref="PgDb"/>).</summary>
public class Db : DbContext
{
    public Db(DbContextOptions<Db> options) : base(options) { }
    protected Db(DbContextOptions options) : base(options) { }

    public DbSet<CacheEntry> Cache => Set<CacheEntry>();
    public DbSet<PriceRow> Prices => Set<PriceRow>();
    public DbSet<VisitCount> Visits => Set<VisitCount>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<CacheEntry>().HasKey(x => x.Key);
        b.Entity<PriceRow>().HasIndex(x => new { x.FromKey, x.ToKey, x.Day });
        b.Entity<VisitCount>().HasKey(x => new { x.Day, x.Kind, x.Key });
        b.Entity<VisitCount>().Property(x => x.Kind).HasMaxLength(16);
        b.Entity<VisitCount>().Property(x => x.Key).HasMaxLength(64);
    }
}

/// <summary>The cloud database (Neon PostgreSQL) – its own migrations in Migrations/Postgres.</summary>
public class PgDb(DbContextOptions<PgDb> options) : Db(options);

/// <summary>For "dotnet ef migrations add … --context Db": the SQLite model (without it the tools may pick the PostgreSQL one).</summary>
public class DbFactory : Microsoft.EntityFrameworkCore.Design.IDesignTimeDbContextFactory<Db>
{
    public Db CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<Db>().UseSqlite("Data Source=design.db").Options);
}

/// <summary>For "dotnet ef migrations add … --context PgDb": a design-time context (no database needed).</summary>
public class PgDbFactory : Microsoft.EntityFrameworkCore.Design.IDesignTimeDbContextFactory<PgDb>
{
    public PgDb CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<PgDb>().UseNpgsql("Host=localhost;Database=design").Options);
}

public static class Database
{
    /// <summary>
    /// Neon gives "postgresql://user:password@host/db?sslmode=require&amp;channel_binding=require"; Npgsql wants "Host=…;Username=…".
    /// A keyword connection string is returned as it is.
    /// </summary>
    public static string NpgsqlConnectionString(string s)
    {
        if (!s.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            return s;
        var u = new Uri(s);
        var b = new Npgsql.NpgsqlConnectionStringBuilder
        {
            Host = u.Host,
            Database = Uri.UnescapeDataString(u.AbsolutePath.TrimStart('/')),
        };
        if (u.Port > 0) b.Port = u.Port;
        var user = u.UserInfo.Split(':', 2);
        b.Username = Uri.UnescapeDataString(user[0]);
        if (user.Length > 1) b.Password = Uri.UnescapeDataString(user[1]);
        foreach (var part in u.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=', 2);
            var v = kv.Length > 1 ? Uri.UnescapeDataString(kv[1]) : "";
            switch (kv[0].ToLowerInvariant())
            {
                case "sslmode": b.SslMode = Enum.Parse<Npgsql.SslMode>(v.Replace("-", ""), ignoreCase: true); break;
                case "channel_binding": b.ChannelBinding = Enum.Parse<Npgsql.ChannelBinding>(v, ignoreCase: true); break;
            }
        }
        return b.ConnectionString;
    }

    /// <summary>
    /// Keeps the database small (the free Neon plan has 0.5 GB): airline answers not refreshed for 30 days
    /// and prices of days more than 35 days ago (the rating looks ±30 days around future days only).
    /// </summary>
    public static async Task<(int Answers, int Prices)> Prune(Db db, DateTime nowUtc)
    {
        var old = nowUtc.AddDays(-30);
        var answers = await db.Cache.Where(c => c.FetchedAtUtc < old).ExecuteDeleteAsync();
        var firstDay = DateOnly.FromDateTime(nowUtc).AddDays(-35);
        var prices = await db.Prices.Where(p => p.Day < firstDay).ExecuteDeleteAsync();
        var lastYear = DateOnly.FromDateTime(nowUtc).AddDays(-400);
        await db.Visits.Where(v => v.Day < lastYear).ExecuteDeleteAsync();   // visit counts: kept a bit over a year
        return (answers, prices);
    }

    /// <summary>Copies the saved answers and the price history from a local SQLite file into this (cloud) database.</summary>
    public static async Task<(int Answers, int Prices)> CopyFrom(string sqlitePath, Db target)
    {
        await using var source = new Db(new DbContextOptionsBuilder<Db>().UseSqlite($"Data Source={sqlitePath};Mode=ReadOnly").Options);
        var have = (await target.Cache.Select(c => c.Key).ToListAsync()).ToHashSet();
        var answers = 0;
        foreach (var c in await source.Cache.AsNoTracking().ToListAsync())
            if (have.Add(c.Key))
            {
                c.FetchedAtUtc = DateTime.SpecifyKind(c.FetchedAtUtc, DateTimeKind.Utc);
                target.Cache.Add(c);
                answers++;
            }
        await target.SaveChangesAsync();
        var prices = 0;
        foreach (var chunk in (await source.Prices.AsNoTracking().ToListAsync()).Chunk(5000))
        {
            target.Prices.AddRange(chunk.Select(p => new PriceRow
            {
                Airline = p.Airline, FromKey = p.FromKey, ToKey = p.ToKey, Day = p.Day, Pln = p.Pln,
                ObservedAtUtc = DateTime.SpecifyKind(p.ObservedAtUtc, DateTimeKind.Utc),
            }));
            await target.SaveChangesAsync();
            target.ChangeTracker.Clear();
            prices += chunk.Length;
        }
        return (answers, prices);
    }
}
