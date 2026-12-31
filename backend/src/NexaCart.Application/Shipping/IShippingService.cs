namespace NexaCart.Application.Shipping;

public interface IShippingService
{
    /// <summary>Returns where the store delivers and for how much.</summary>
    Task<ShippingInfoResponse> GetInfoAsync(CancellationToken cancellationToken);

    /// <summary>Returns every governorate, also those without delivery.</summary>
    Task<IReadOnlyList<ShippingRateResponse>> GetRatesAsync(CancellationToken cancellationToken);

    /// <summary>Changes all the listed prices, or none of them.</summary>
    Task<IReadOnlyList<ShippingRateResponse>> UpdateRatesAsync(
        ShippingRatesRequest request, CancellationToken cancellationToken);
}
