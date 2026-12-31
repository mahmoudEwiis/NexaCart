using System.Globalization;

namespace NexaCart.Infrastructure.Payments;

/// <summary>
/// The account at Paymob. Test and live accounts only differ in these values. They come from appsettings.Local.json or
/// environment variables, never from a file in the repository.
/// </summary>
public sealed class PaymobOptions
{
    public const string SectionName = "Payments:Paymob";

    /// <summary>Egypt. Paymob has another address for every country.</summary>
    public string BaseUrl { get; init; } = "https://accept.paymob.com";

    /// <summary>Only used to ask what happened to a payment.</summary>
    public string ApiKey { get; init; } = "";

    public string SecretKey { get; init; } = "";

    /// <summary>The only one that customers see.</summary>
    public string PublicKey { get; init; } = "";

    /// <summary>Paymob signs its messages with it.</summary>
    public string HmacSecret { get; init; } = "";

    /// <summary>The ways to pay that customers can choose, such as cards. Numbers with commas between them.</summary>
    public string IntegrationIds { get; init; } = "";

    public bool IsComplete =>
        !string.IsNullOrWhiteSpace(ApiKey)
        && !string.IsNullOrWhiteSpace(SecretKey)
        && !string.IsNullOrWhiteSpace(PublicKey)
        && !string.IsNullOrWhiteSpace(HmacSecret)
        && ReadIntegrationIds() is { Count: > 0 };

    /// <summary>Null when there is something else than numbers.</summary>
    public IReadOnlyList<long>? ReadIntegrationIds()
    {
        var ids = new List<long>();
        foreach (var part in IntegrationIds.Split(
            ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!long.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
            {
                return null;
            }

            ids.Add(id);
        }

        return ids;
    }
}
