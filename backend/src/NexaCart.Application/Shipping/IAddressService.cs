namespace NexaCart.Application.Shipping;

/// <summary>Manages the addresses of one user. Every method only sees that user's addresses.</summary>
public interface IAddressService
{
    Task<IReadOnlyList<GovernorateResponse>> GetGovernoratesAsync(CancellationToken cancellationToken);

    /// <summary>The default address comes first.</summary>
    Task<IReadOnlyList<AddressResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken);

    Task<AddressResponse> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken);

    /// <summary>The first address becomes the default.</summary>
    Task<AddressResponse> CreateAsync(Guid userId, AddressRequest request, CancellationToken cancellationToken);

    Task<AddressResponse> UpdateAsync(
        Guid userId, Guid id, AddressRequest request, CancellationToken cancellationToken);

    Task SetDefaultAsync(Guid userId, Guid id, CancellationToken cancellationToken);

    /// <summary>When the default is deleted, the newest of the others becomes the default.</summary>
    Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken);
}
