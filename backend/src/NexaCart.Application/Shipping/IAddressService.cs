namespace NexaCart.Application.Shipping;

/// <summary>Manages the addresses of one user. Every method only sees that user's addresses.</summary>
public interface IAddressService
{
    Task<IReadOnlyList<GovernorateResponse>> GetGovernoratesAsync(CancellationToken cancellationToken);

    /// <summary>The default address comes first.</summary>
    Task<IReadOnlyList<AddressResponse>> GetAllAsync(int userId, CancellationToken cancellationToken);

    Task<AddressResponse> GetAsync(int userId, int id, CancellationToken cancellationToken);

    /// <summary>The first address becomes the default.</summary>
    Task<AddressResponse> CreateAsync(int userId, AddressRequest request, CancellationToken cancellationToken);

    Task<AddressResponse> UpdateAsync(
        int userId, int id, AddressRequest request, CancellationToken cancellationToken);

    Task SetDefaultAsync(int userId, int id, CancellationToken cancellationToken);

    /// <summary>When the default is deleted, the newest of the others becomes the default.</summary>
    Task DeleteAsync(int userId, int id, CancellationToken cancellationToken);
}
