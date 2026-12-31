namespace NexaCart.Infrastructure.Payments;

public sealed class PaymentOptions
{
    public const string SectionName = "Payments";

    /// <summary>The gateway that takes new payments. Orders can only be paid in cash without one.</summary>
    public string? Provider { get; init; }
}
