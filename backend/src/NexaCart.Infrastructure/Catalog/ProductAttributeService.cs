using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Catalog;
using NexaCart.Domain.Catalog;
using NexaCart.Infrastructure.Persistence;
using NexaCart.Infrastructure.Persistence.Configurations;

namespace NexaCart.Infrastructure.Catalog;

internal sealed class ProductAttributeService(ApplicationDbContext db) : IProductAttributeService
{
    public async Task<IReadOnlyList<ProductAttributeResponse>> GetAllAsync(CancellationToken cancellationToken) =>
        await db.ProductAttributes
            .OrderBy(attribute => attribute.Name)
            .Select(attribute => new ProductAttributeResponse(attribute.Id, attribute.Name, attribute.NameAr))
            .ToListAsync(cancellationToken);

    public async Task<ProductAttributeResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        ToResponse(await FindAsync(id, cancellationToken));

    public async Task<ProductAttributeResponse> CreateAsync(
        ProductAttributeRequest request, CancellationToken cancellationToken)
    {
        var attribute = new AttributeDefinition { Name = request.Name.Trim(), NameAr = request.NameAr.TrimToNull() };
        db.ProductAttributes.Add(attribute);
        await SaveAsync(cancellationToken);
        return ToResponse(attribute);
    }

    public async Task<ProductAttributeResponse> UpdateAsync(
        Guid id, ProductAttributeRequest request, CancellationToken cancellationToken)
    {
        var attribute = await FindAsync(id, cancellationToken);
        attribute.Name = request.Name.Trim();
        attribute.NameAr = request.NameAr.TrimToNull();
        await SaveAsync(cancellationToken);
        return ToResponse(attribute);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        db.ProductAttributes.Remove(await FindAsync(id, cancellationToken));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsForeignKeyViolation())
        {
            throw CatalogErrors.AttributeInUse(exception);
        }
    }

    private static ProductAttributeResponse ToResponse(AttributeDefinition attribute) =>
        new(attribute.Id, attribute.Name, attribute.NameAr);

    private async Task<AttributeDefinition> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.ProductAttributes.SingleOrDefaultAsync(attribute => attribute.Id == id, cancellationToken)
            ?? throw CatalogErrors.AttributeNotFound();

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicateIn(AttributeDefinitionConfiguration.NameIndex))
        {
            throw CatalogErrors.AttributeNameTaken(exception);
        }
    }
}
