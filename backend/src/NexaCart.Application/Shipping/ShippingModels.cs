using System.Text.Json.Serialization;
using FluentValidation;

namespace NexaCart.Application.Shipping;

public static class ShippingRules
{
    /// <summary>Catches a price with a digit too many.</summary>
    public const decimal MaxPrice = 10_000;

    /// <summary>More than there are governorates.</summary>
    public const int MaxRates = 100;
}

/// <summary>The price is null when the store doesn't deliver there.</summary>
public sealed record ShippingRateResponse(GovernorateResponse Governorate, decimal? Price);

/// <summary>What customers need to know about delivery.</summary>
/// <param name="FreeShippingThreshold">Orders of at least this amount are delivered for free. Null without such an offer.</param>
/// <param name="Rates">Only the governorates that the store delivers to.</param>
public sealed record ShippingInfoResponse(decimal? FreeShippingThreshold, IReadOnlyList<ShippingRateResponse> Rates);

/// <summary>A null price stops the delivery there. It has to be written, so that forgetting it does no harm.</summary>
public sealed record ShippingRateRequest(
    [property: JsonRequired] int GovernorateId, [property: JsonRequired] decimal? Price);

/// <param name="Rates">Governorates that aren't in the list stay as they are.</param>
public sealed record ShippingRatesRequest(IReadOnlyList<ShippingRateRequest> Rates);

public sealed class ShippingRatesRequestValidator : AbstractValidator<ShippingRatesRequest>
{
    public ShippingRatesRequestValidator()
    {
        RuleFor(request => request.Rates).Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(rates => rates.Count <= ShippingRules.MaxRates)
            .WithErrorCode("too_many")
            .Must(rates => rates.All(rate => rate is not null)
                && rates.DistinctBy(rate => rate.GovernorateId).Count() == rates.Count)
            .WithErrorCode("duplicate")
            .WithMessage("Every governorate can be in the list once");
        RuleForEach(request => request.Rates).ChildRules(rate => rate
            .RuleFor(item => item.Price)
            .Must(price => price is null or >= 0 and <= ShippingRules.MaxPrice
                && decimal.Round(price ?? 0, 2) == (price ?? 0))
            .WithErrorCode("shipping_price")
            .WithMessage($"Must be from 0 to {ShippingRules.MaxPrice}, with up to 2 decimals"));
    }
}
