using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Settings;
using NexaCart.Application.Shipping;
using NexaCart.Domain.Shipping;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Shipping;

internal sealed class ShippingService(ApplicationDbContext db, IStoreSettingsService settings, IAuditLog audit)
    : IShippingService
{
    public async Task<ShippingInfoResponse> GetInfoAsync(CancellationToken cancellationToken)
    {
        var rates = await GetRatesAsync(cancellationToken);
        var threshold = (await settings.GetAsync(cancellationToken)).FreeShippingThreshold;
        return new ShippingInfoResponse(threshold, [.. rates.Where(rate => rate.Price is not null)]);
    }

    public async Task<IReadOnlyList<ShippingRateResponse>> GetRatesAsync(CancellationToken cancellationToken) =>
        await db.Governorates
            .OrderBy(governorate => governorate.Id)
            .Select(governorate => new ShippingRateResponse(
                new GovernorateResponse(governorate.Id, governorate.NameEn, governorate.NameAr),
                db.ShippingRates
                    .Where(rate => rate.GovernorateId == governorate.Id)
                    .Select(rate => (decimal?)rate.Price)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ShippingRateResponse>> UpdateRatesAsync(
        ShippingRatesRequest request, CancellationToken cancellationToken)
    {
        await db.InTransactionAsync(async ct =>
        {
            // Two employees can't add the price of the same governorate at the same moment.
            await db.LockAsync("shipping-rates", ct);
            var names = await db.Governorates.ToDictionaryAsync(
                governorate => governorate.Id, governorate => governorate.NameEn, ct);
            var stored = await db.ShippingRates.ToDictionaryAsync(rate => rate.GovernorateId, ct);
            var changes = new List<object>();

            foreach (var (governorateId, price) in request.Rates)
            {
                if (!names.TryGetValue(governorateId, out var name))
                {
                    throw AddressErrors.GovernorateNotFound();
                }

                var rate = stored.GetValueOrDefault(governorateId);
                if (rate?.Price == price)
                {
                    continue;
                }

                changes.Add(new { Governorate = name, Before = rate?.Price, After = price });
                Apply(governorateId, rate, price);
            }

            if (changes.Count > 0)
            {
                audit.Record(AuditActions.ShippingRatesChanged, "ShippingRates", "all", changes);
            }

            return await db.SaveChangesAsync(ct);
        }, cancellationToken);

        return await GetRatesAsync(cancellationToken);
    }

    private void Apply(int governorateId, ShippingRate? rate, decimal? price)
    {
        if (price is not { } amount)
        {
            db.ShippingRates.Remove(rate!);
        }
        else if (rate is null)
        {
            db.ShippingRates.Add(new ShippingRate { GovernorateId = governorateId, Price = amount });
        }
        else
        {
            rate.Price = amount;
        }
    }
}
