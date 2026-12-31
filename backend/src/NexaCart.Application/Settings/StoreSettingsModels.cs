using System.Text.Json.Serialization;
using FluentValidation;
using NexaCart.Application.Catalog;

namespace NexaCart.Application.Settings;

public static class StoreSettingsRules
{
    public const decimal MaxTaxRate = 100;

    /// <summary>Less isn't enough to pay, and more keeps the stock from other customers.</summary>
    public const int MinPaymentWindowMinutes = 5;

    public const int MaxPaymentWindowMinutes = 1440;
    public const int MaxReturnWindowDays = 365;
}

/// <summary>Saving replaces all of them, so none can be left out.</summary>
/// <param name="TaxRate">In percent. Prices include the tax.</param>
/// <param name="FreeShippingThreshold">Null when delivery is never free because of the amount.</param>
/// <param name="PaymentWindowMinutes">How long an order waits for its online payment.</param>
/// <param name="ReturnWindowDays">How long after the delivery customers can ask to return something.</param>
public sealed record StoreSettingsModel(
    [property: JsonRequired] decimal TaxRate,
    [property: JsonRequired] decimal? FreeShippingThreshold,
    [property: JsonRequired] int PaymentWindowMinutes,
    [property: JsonRequired] int ReturnWindowDays);

public sealed class StoreSettingsValidator : AbstractValidator<StoreSettingsModel>
{
    public StoreSettingsValidator()
    {
        RuleFor(settings => settings.TaxRate)
            .Must(rate => rate is >= 0 and <= StoreSettingsRules.MaxTaxRate && decimal.Round(rate, 2) == rate)
            .WithErrorCode("tax_rate")
            .WithMessage($"Must be from 0 to {StoreSettingsRules.MaxTaxRate}, with up to 2 decimals");
        RuleFor(settings => settings.FreeShippingThreshold)
            .Must(amount => amount is null or > 0 and <= ProductRules.MaxPrice
                && decimal.Round(amount ?? 0, 2) == (amount ?? 0))
            .WithErrorCode("price")
            .WithMessage($"Must be above 0 and up to {ProductRules.MaxPrice}, with up to 2 decimals");
        RuleFor(settings => settings.PaymentWindowMinutes)
            .InclusiveBetween(StoreSettingsRules.MinPaymentWindowMinutes, StoreSettingsRules.MaxPaymentWindowMinutes)
            .WithErrorCode("payment_window");
        RuleFor(settings => settings.ReturnWindowDays)
            .InclusiveBetween(0, StoreSettingsRules.MaxReturnWindowDays)
            .WithErrorCode("return_window");
    }
}
