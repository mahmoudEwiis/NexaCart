using NexaCart.Domain.Common;

namespace NexaCart.Domain.Catalog;

public sealed record CategoryLink(Guid Id, Guid? ParentId);

/// <summary>Finds what is below a category, and decides where one may be placed.</summary>
public sealed class CategoryHierarchy(IReadOnlyCollection<CategoryLink> categories)
{
    /// <summary>Such as Electronics, Mobiles, Accessories, Chargers. Menus can't show more.</summary>
    public const int MaxDepth = 4;

    private readonly Dictionary<Guid, Guid?> _parents = categories.ToDictionary(link => link.Id, link => link.ParentId);
    private readonly ILookup<Guid?, Guid> _children = categories.ToLookup(link => link.ParentId, link => link.Id);

    /// <summary>Throws when the category can't be below this parent.</summary>
    /// <param name="categoryId">Null for a category that doesn't exist yet.</param>
    /// <param name="parentId">Null for the top level.</param>
    public void EnsureCanPlace(Guid? categoryId, Guid? parentId)
    {
        var depth = 0;
        for (var ancestor = parentId; ancestor is { } id; ancestor = _parents[id])
        {
            if (!_parents.ContainsKey(id))
            {
                throw new BusinessRuleException("parent_not_found", "The parent category was not found");
            }

            if (id == categoryId)
            {
                throw new BusinessRuleException(
                    "category_cycle", "A category can't be placed below itself or one of its own subcategories");
            }

            depth++;
        }

        if (depth + (categoryId is { } moved ? Height(moved) : 1) > MaxDepth)
        {
            throw new BusinessRuleException(
                "category_too_deep", $"Categories can be at most {MaxDepth} levels deep");
        }
    }

    /// <summary>Returns the category itself and everything below it.</summary>
    public IReadOnlyList<Guid> WithDescendants(Guid id) => [id, .. _children[id].SelectMany(WithDescendants)];

    /// <summary>Returns the category itself and everything above it.</summary>
    public IReadOnlyList<Guid> WithAncestors(Guid id)
    {
        List<Guid> path = [];
        for (Guid? next = id; next is { } current; next = _parents[current])
        {
            path.Add(current);
        }

        return path;
    }

    /// <summary>
    /// Returns the categories that can be reached from the top level. When the inactive ones were left out, these are the
    /// ones customers see.
    /// </summary>
    public IReadOnlyList<Guid> Visible() => [.. _children[null].SelectMany(WithDescendants)];

    /// <summary>The number of levels from the category down to its deepest descendant, itself included.</summary>
    private int Height(Guid id) => 1 + _children[id].Select(Height).DefaultIfEmpty().Max();
}
