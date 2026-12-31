using System.Globalization;
using NexaCart.Application.Common;

namespace NexaCart.UnitTests.Common;

public sealed class EgyptTimeTests
{
    [Theory]
    [InlineData("2027-01-10", "2027-01-09T22:00Z")]
    [InlineData("2027-07-10", "2027-07-09T21:00Z")]
    // Summer time starts at midnight of the last Friday in April, so this day has no midnight.
    [InlineData("2027-04-30", "2027-04-29T22:00Z")]
    [InlineData("2027-05-01", "2027-04-30T21:00Z")]
    // It ends at midnight after the last Thursday in October, which has 25 hours.
    [InlineData("2027-10-28", "2027-10-27T21:00Z")]
    [InlineData("2027-10-29", "2027-10-28T22:00Z")]
    public void Day_starts_at_midnight_in_Egypt(string day, string start)
    {
        var date = DateOnly.Parse(day, CultureInfo.InvariantCulture);
        var expected = DateTimeOffset.Parse(start, CultureInfo.InvariantCulture);

        Assert.Equal(expected, EgyptTime.StartOf(date));
        Assert.Equal(date, EgyptTime.DayOf(expected));
        Assert.Equal(date.AddDays(-1), EgyptTime.DayOf(expected.AddTicks(-1)));
    }
}
