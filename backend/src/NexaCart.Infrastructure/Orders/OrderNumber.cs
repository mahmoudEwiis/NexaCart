using System.Globalization;
using System.Security.Cryptography;

namespace NexaCart.Infrastructure.Orders;

/// <summary>
/// The day in Egypt and six random digits, such as 270101-048213. Easy to read on the phone, and it doesn't tell
/// customers how much the store sells.
/// </summary>
internal static class OrderNumber
{
    private static readonly TimeZoneInfo Egypt = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");

    public static string New(DateTimeOffset now) => string.Create(
        CultureInfo.InvariantCulture,
        $"{TimeZoneInfo.ConvertTime(now, Egypt):yyMMdd}-{RandomNumberGenerator.GetInt32(1_000_000):D6}");
}
