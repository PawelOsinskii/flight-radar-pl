namespace Api;

/// <summary>Stały „dziś” (testy E2E: --Today 2026-12-15) – godzina 12:00 UTC.</summary>
public class FixedDayClock(DateOnly day) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
