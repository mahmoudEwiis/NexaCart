using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Settings;
using NexaCart.Domain.Settings;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Settings;

internal sealed class StoreSettingsService(ApplicationDbContext db, IAuditLog audit) : IStoreSettingsService
{
    public async Task<StoreSettingsModel> GetAsync(CancellationToken cancellationToken) =>
        ToModel(await db.StoreSettings.AsNoTracking().SingleAsync(cancellationToken));

    public async Task<StoreSettingsModel> UpdateAsync(
        StoreSettingsModel settings, CancellationToken cancellationToken)
    {
        var stored = await db.StoreSettings.SingleAsync(cancellationToken);
        var before = ToModel(stored);
        if (before == settings)
        {
            return before;
        }

        stored.TaxRate = settings.TaxRate;
        stored.FreeShippingThreshold = settings.FreeShippingThreshold;
        stored.PaymentWindowMinutes = settings.PaymentWindowMinutes;
        stored.ReturnWindowDays = settings.ReturnWindowDays;
        audit.Record(
            AuditActions.SettingsChanged, "StoreSettings", stored.Id, new { Before = before, After = settings });
        await db.SaveChangesAsync(cancellationToken);
        return ToModel(stored);
    }

    private static StoreSettingsModel ToModel(StoreSettings settings) => new(
        settings.TaxRate, settings.FreeShippingThreshold, settings.PaymentWindowMinutes, settings.ReturnWindowDays);
}
