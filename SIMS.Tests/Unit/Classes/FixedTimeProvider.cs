namespace SIMS.Tests.Unit.Classes;

/// <summary>Đồng hồ cố định để "hôm nay" trong ClassService không phụ thuộc ngày chạy test.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
