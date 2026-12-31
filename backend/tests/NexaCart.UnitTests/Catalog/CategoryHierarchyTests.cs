using NexaCart.Domain.Catalog;
using NexaCart.Domain.Common;

namespace NexaCart.UnitTests.Catalog;

public class CategoryHierarchyTests
{
    // 1 > 2 > 3 > 4, and 5 > 6.
    private readonly CategoryHierarchy _hierarchy = new(
    [
        new(1, null), new(2, 1), new(3, 2), new(4, 3),
        new(5, null), new(6, 5)
    ]);

    [Fact]
    public void Ancestors_lead_to_the_top()
    {
        Assert.Equal([4, 3, 2, 1], _hierarchy.WithAncestors(4));
        Assert.Equal([5], _hierarchy.WithAncestors(5));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(null, 3)]
    [InlineData(4, 1)]
    [InlineData(2, null)]
    [InlineData(2, 1)]
    [InlineData(5, 2)]
    public void Allows_places_that_keep_a_tree(int? categoryId, int? parentId) =>
        Assert.Null(Record.Exception(() => _hierarchy.EnsureCanPlace(categoryId, parentId)));

    [Theory]
    [InlineData(1, 1, "category_cycle")]
    [InlineData(1, 2, "category_cycle")]
    [InlineData(1, 4, "category_cycle")]
    [InlineData(null, 4, "category_too_deep")]
    [InlineData(5, 3, "category_too_deep")]
    [InlineData(null, 99, "parent_not_found")]
    [InlineData(1, 99, "parent_not_found")]
    public void Rejects_other_places(int? categoryId, int? parentId, string code)
    {
        var error = Assert.Throws<BusinessRuleException>(() => _hierarchy.EnsureCanPlace(categoryId, parentId));

        Assert.Equal(code, error.Code);
    }

    [Fact]
    public void Descendants_include_the_category_itself()
    {
        Assert.Equal([2, 3, 4], _hierarchy.WithDescendants(2).Order());
        Assert.Equal([6], _hierarchy.WithDescendants(6));
    }
}
