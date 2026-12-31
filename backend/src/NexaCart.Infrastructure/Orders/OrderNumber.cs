using System.Globalization;
using System.Security.Cryptography;
using NexaCart.Application.Common;

namespace NexaCart.Infrastructure.Orders;

/// <summary>
/// The day in Egypt and six random digits, such as 270101-048213. Easy to read on the phone, and it doesn't tell
/// customers how much the store sells.
/// </summary>
internal static class OrderNumber
{
    public static string New(DateTimeOffset now) => string.Create(
        CultureInfo.InvariantCulture,
        $"{EgyptTime.DayOf(now):yyMMdd}-{RandomNumberGenerator.GetInt32(1_000_000):D6}");
}
