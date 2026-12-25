using System;

namespace XiaoheiDesktopPet.Tests;

internal sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow;
    private TimeZoneInfo _zone = Zone(7);
    private long _elapsedTicks;

    public FakeTimeProvider()
    {
        SetLocalTime(new DateTime(2026, 3, 10, 9, 0, 0));
    }

    public override TimeZoneInfo LocalTimeZone => _zone;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public override long GetTimestamp() => _elapsedTicks;

    public void Advance(TimeSpan duration)
    {
        _utcNow += duration;
        _elapsedTicks += duration.Ticks;
    }

    // Moves the wall clock alone, as a user or a time sync does.
    public void SetLocalTime(DateTime local) => _utcNow = new DateTimeOffset(local, _zone.BaseUtcOffset).ToUniversalTime();

    public void SetUtcOffset(int hours) => _zone = Zone(hours);

    private static TimeZoneInfo Zone(int hours)
    {
        string id = $"Test{hours}";
        return TimeZoneInfo.CreateCustomTimeZone(id, TimeSpan.FromHours(hours), id, id);
    }
}
