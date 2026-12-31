namespace NexaCart.Application.Common;

/// <summary>Times are stored in UTC, but a day of the store starts at midnight in Egypt.</summary>
public static class EgyptTime
{
    private static readonly TimeZoneInfo _egypt = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");

    public static DateOnly DayOf(DateTimeOffset moment) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, _egypt).DateTime);

    /// <summary>The first moment of a day, in UTC. Always a full hour.</summary>
    public static DateTimeOffset StartOf(DateOnly day)
    {
        var start = day.ToDateTime(TimeOnly.MinValue);
        // Summer time starts at midnight, so that day starts at one o'clock.
        if (_egypt.IsInvalidTime(start))
        {
            start = start.AddHours(1);
        }

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(start, _egypt), TimeSpan.Zero);
    }
}
