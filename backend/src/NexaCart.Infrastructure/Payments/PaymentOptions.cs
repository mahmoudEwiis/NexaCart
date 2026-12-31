using System.ComponentModel.DataAnnotations;

namespace NexaCart.Infrastructure.Payments;

public sealed class PaymentOptions
{
    public const string SectionName = "Payments";

    /// <summary>The gateway that takes new payments. Orders can only be paid in cash without one.</summary>
    public string? Provider { get; init; }

    /// <summary>How often to look for orders that weren't paid in time, and for open refunds.</summary>
    [Range(1, 3600)]
    public int CheckSeconds { get; init; } = 60;
}
