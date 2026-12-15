using Microsoft.EntityFrameworkCore;

namespace Api;

/// <summary>Zapisana odpowiedź linii – żeby nie pytać ich serwerów częściej niż trzeba.</summary>
public class CacheEntry
{
    public string Key { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTime FetchedAtUtc { get; set; }
}

/// <summary>Historia cen (zł) – z niej liczona typowa cena trasy.</summary>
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

public class Db(DbContextOptions<Db> options) : DbContext(options)
{
    public DbSet<CacheEntry> Cache => Set<CacheEntry>();
    public DbSet<PriceRow> Prices => Set<PriceRow>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<CacheEntry>().HasKey(x => x.Key);
        b.Entity<PriceRow>().HasIndex(x => new { x.FromKey, x.ToKey, x.Day });
    }
}
