namespace NexaCart.Application.Settings;

public interface IStoreSettingsService
{
    Task<StoreSettingsModel> GetAsync(CancellationToken cancellationToken);

    /// <summary>Only applies to what happens from now on. Orders keep the rules they were made with.</summary>
    Task<StoreSettingsModel> UpdateAsync(StoreSettingsModel settings, CancellationToken cancellationToken);
}
