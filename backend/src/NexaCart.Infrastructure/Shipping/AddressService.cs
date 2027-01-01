using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Shipping;
using NexaCart.Application.Users;
using NexaCart.Domain.Shipping;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Shipping;

internal sealed class AddressService(ApplicationDbContext db) : IAddressService
{
    private static readonly Expression<Func<Address, AddressResponse>> ToResponse = address => new AddressResponse(
        address.Id,
        address.RecipientName,
        address.PhoneNumber,
        new GovernorateResponse(
            address.Governorate!.Id, address.Governorate.NameEn, address.Governorate.NameAr),
        address.City,
        address.Street,
        address.BuildingNumber,
        address.AdditionalDetails,
        address.IsDefault);

    public async Task<IReadOnlyList<GovernorateResponse>> GetGovernoratesAsync(CancellationToken cancellationToken) =>
        await db.Governorates
            .OrderBy(governorate => governorate.Id)
            .Select(governorate => new GovernorateResponse(
                governorate.Id, governorate.NameEn, governorate.NameAr))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AddressResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken) =>
        await Of(userId)
            .OrderByDescending(address => address.IsDefault)
            .ThenByDescending(address => address.CreatedAt)
            .ThenByDescending(address => address.Id)
            .Select(ToResponse)
            .ToListAsync(cancellationToken);

    public async Task<AddressResponse> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        await Of(userId).Where(address => address.Id == id).Select(ToResponse).SingleOrDefaultAsync(cancellationToken)
            ?? throw AddressErrors.NotFound();

    public async Task<AddressResponse> CreateAsync(
        Guid userId, AddressRequest request, CancellationToken cancellationToken)
    {
        var id = await ChangeAsync(userId, async ct =>
        {
            var count = await Of(userId).CountAsync(ct);
            if (count >= AddressRules.MaxPerUser)
            {
                throw AddressErrors.TooMany();
            }

            await CheckGovernorateAsync(request.GovernorateId, ct);
            var address = new Address
            {
                UserId = userId,
                RecipientName = request.RecipientName.Trim(),
                PhoneNumber = UserRules.NormalizePhoneNumber(request.PhoneNumber),
                GovernorateId = request.GovernorateId,
                City = request.City.Trim(),
                Street = request.Street.Trim(),
                BuildingNumber = request.BuildingNumber.Trim(),
                AdditionalDetails = request.AdditionalDetails.TrimToNull(),
                IsDefault = count == 0
            };
            db.Addresses.Add(address);
            await db.SaveChangesAsync(ct);
            return address.Id;
        }, cancellationToken);

        return await GetAsync(userId, id, cancellationToken);
    }

    public async Task<AddressResponse> UpdateAsync(
        Guid userId, Guid id, AddressRequest request, CancellationToken cancellationToken)
    {
        await ChangeAsync(userId, async ct =>
        {
            var address = await FindAsync(userId, id, ct);
            await CheckGovernorateAsync(request.GovernorateId, ct);
            address.RecipientName = request.RecipientName.Trim();
            address.PhoneNumber = UserRules.NormalizePhoneNumber(request.PhoneNumber);
            address.GovernorateId = request.GovernorateId;
            address.City = request.City.Trim();
            address.Street = request.Street.Trim();
            address.BuildingNumber = request.BuildingNumber.Trim();
            address.AdditionalDetails = request.AdditionalDetails.TrimToNull();
            return await db.SaveChangesAsync(ct);
        }, cancellationToken);

        return await GetAsync(userId, id, cancellationToken);
    }

    public Task SetDefaultAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        ChangeAsync(userId, async ct =>
        {
            var address = await FindAsync(userId, id, ct);

            // First, because the database never accepts two defaults.
            await Of(userId)
                .Where(other => other.IsDefault && other.Id != id)
                .ExecuteUpdateAsync(set => set.SetProperty(other => other.IsDefault, false), ct);
            address.IsDefault = true;
            return await db.SaveChangesAsync(ct);
        }, cancellationToken);

    public Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        ChangeAsync(userId, async ct =>
        {
            var address = await FindAsync(userId, id, ct);
            db.Addresses.Remove(address);
            await db.SaveChangesAsync(ct);

            if (address.IsDefault
                && await Of(userId)
                    .OrderByDescending(other => other.CreatedAt)
                    .ThenByDescending(other => other.Id)
                    .FirstOrDefaultAsync(ct) is { } newest)
            {
                newest.IsDefault = true;
                await db.SaveChangesAsync(ct);
            }

            return id;
        }, cancellationToken);

    /// <summary>
    /// Runs the changes to one user's addresses one after the other, so two requests at the same moment can't pass
    /// the limit or leave two defaults.
    /// </summary>
    private Task<T> ChangeAsync<T>(
        Guid userId, Func<CancellationToken, Task<T>> change, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async ct =>
        {
            await db.Database.ExecuteSqlAsync(
                $"SELECT 1 FROM [Users] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {userId}", ct);
            return await change(ct);
        }, cancellationToken);

    private IQueryable<Address> Of(Guid userId) => db.Addresses.Where(address => address.UserId == userId);

    private async Task<Address> FindAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        await Of(userId).SingleOrDefaultAsync(address => address.Id == id, cancellationToken)
            ?? throw AddressErrors.NotFound();

    private async Task CheckGovernorateAsync(int id, CancellationToken cancellationToken)
    {
        if (!await db.Governorates.AnyAsync(governorate => governorate.Id == id, cancellationToken))
        {
            throw AddressErrors.GovernorateNotFound();
        }
    }
}
