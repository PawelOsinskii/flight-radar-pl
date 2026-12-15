namespace Api;

/// <summary>A fixed "today" (E2E tests: --Today 2026-12-15) – at 12:00 UTC.</summary>
public class FixedDayClock(DateOnly day) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
