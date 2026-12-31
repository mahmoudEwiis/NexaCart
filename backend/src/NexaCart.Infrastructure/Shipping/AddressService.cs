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

    public async Task<IReadOnlyList<AddressResponse>> GetAllAsync(int userId, CancellationToken cancellationToken) =>
        await Of(userId)
            .OrderByDescending(address => address.IsDefault)
            .ThenByDescending(address => address.Id)
            .Select(ToResponse)
            .ToListAsync(cancellationToken);

    public async Task<AddressResponse> GetAsync(int userId, int id, CancellationToken cancellationToken) =>
        await Of(userId).Where(address => address.Id == id).Select(ToResponse).SingleOrDefaultAsync(cancellationToken)
            ?? throw AddressErrors.NotFound();

    public async Task<AddressResponse> CreateAsync(
        int userId, AddressRequest request, CancellationToken cancellationToken)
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
                AdditionalDetails = TrimToNull(request.AdditionalDetails),
                IsDefault = count == 0
            };
            db.Addresses.Add(address);
            await db.SaveChangesAsync(ct);
            return address.Id;
        }, cancellationToken);

        return await GetAsync(userId, id, cancellationToken);
    }

    public async Task<AddressResponse> UpdateAsync(
        int userId, int id, AddressRequest request, CancellationToken cancellationToken)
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
            address.AdditionalDetails = TrimToNull(request.AdditionalDetails);
            return await db.SaveChangesAsync(ct);
        }, cancellationToken);

        return await GetAsync(userId, id, cancellationToken);
    }

    public Task SetDefaultAsync(int userId, int id, CancellationToken cancellationToken) =>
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

    public Task DeleteAsync(int userId, int id, CancellationToken cancellationToken) =>
        ChangeAsync(userId, async ct =>
        {
            var address = await FindAsync(userId, id, ct);
            db.Addresses.Remove(address);
            await db.SaveChangesAsync(ct);

            if (address.IsDefault
                && await Of(userId).OrderByDescending(other => other.Id).FirstOrDefaultAsync(ct) is { } newest)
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
    private Task<int> ChangeAsync(
        int userId, Func<CancellationToken, Task<int>> change, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async ct =>
        {
            await db.Database.ExecuteSqlAsync(
                $"SELECT 1 FROM [Users] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {userId}", ct);
            return await change(ct);
        }, cancellationToken);

    private IQueryable<Address> Of(int userId) => db.Addresses.Where(address => address.UserId == userId);

    private async Task<Address> FindAsync(int userId, int id, CancellationToken cancellationToken) =>
        await Of(userId).SingleOrDefaultAsync(address => address.Id == id, cancellationToken)
            ?? throw AddressErrors.NotFound();

    private async Task CheckGovernorateAsync(int id, CancellationToken cancellationToken)
    {
        if (!await db.Governorates.AnyAsync(governorate => governorate.Id == id, cancellationToken))
        {
            throw AddressErrors.GovernorateNotFound();
        }
    }

    private static string? TrimToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
