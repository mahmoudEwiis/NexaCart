using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Catalog;
using NexaCart.Domain.Catalog;

namespace NexaCart.Infrastructure.Catalog;

internal static class SlugPicker
{
    /// <summary>
    /// Returns the requested slug, or a free one made from the name: "accessories", then "accessories-2". The unique
    /// index still decides when two requests pick the same one.
    /// </summary>
    /// <param name="usedSlugs">The slugs of the other records of this kind.</param>
    /// <param name="request">The validated request.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public static async Task<string> PickAsync(
        IQueryable<string> usedSlugs, ICatalogItemRequest request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(request.Slug))
        {
            return await usedSlugs.ContainsAsync(request.Slug, cancellationToken)
                ? throw CatalogErrors.SlugTaken()
                : request.Slug;
        }

        var slug = Slug.From(request.Name);
        if (slug.Length > CatalogRules.SlugMaxLength)
        {
            slug = slug[..CatalogRules.SlugMaxLength].TrimEnd('-');
        }

        var used = await usedSlugs.Where(other => other.StartsWith(slug)).ToHashSetAsync(cancellationToken);
        return used.Contains(slug)
            ? Enumerable.Range(2, used.Count).Select(number => $"{slug}-{number}").First(free => !used.Contains(free))
            : slug;
    }
}
