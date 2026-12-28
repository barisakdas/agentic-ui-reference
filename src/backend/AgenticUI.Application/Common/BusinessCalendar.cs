namespace AgenticUI.Application.Common;

/// <summary>Defines what "now" and "today" mean. Timestamps are stored in UTC, days belong to the business time zone.</summary>
public sealed class BusinessCalendar(TimeProvider timeProvider, TimeZoneInfo timeZone)
{
    public DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(UtcNow, timeZone));

    public DateTime StartOfDayUtc(DateOnly day) =>
        TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), timeZone);

    /// <summary>Exclusive upper bound for <paramref name="day"/>. The last supported date has no next day, so it is unbounded.</summary>
    public DateTime StartOfNextDayUtc(DateOnly day) =>
        day == DateOnly.MaxValue ? DateTime.MaxValue : StartOfDayUtc(day.AddDays(1));
}
