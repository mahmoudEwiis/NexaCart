using NexaCart.Domain.Catalog;
using NexaCart.Domain.Common;

namespace NexaCart.UnitTests.Catalog;

public class CategoryHierarchyTests
{
    // 1 > 2 > 3 > 4, and 5 > 6.
    private readonly CategoryHierarchy _hierarchy = new(
    [
        new(Id(1), null), new(Id(2), Id(1)), new(Id(3), Id(2)), new(Id(4), Id(3)),
        new(Id(5), null), new(Id(6), Id(5))
    ]);

    [Fact]
    public void Ancestors_lead_to_the_top()
    {
        Assert.Equal([Id(4), Id(3), Id(2), Id(1)], _hierarchy.WithAncestors(Id(4)));
        Assert.Equal([Id(5)], _hierarchy.WithAncestors(Id(5)));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(null, 3)]
    [InlineData(4, 1)]
    [InlineData(2, null)]
    [InlineData(2, 1)]
    [InlineData(5, 2)]
    public void Allows_places_that_keep_a_tree(int? category, int? parent) =>
        Assert.Null(Record.Exception(() => _hierarchy.EnsureCanPlace(MaybeId(category), MaybeId(parent))));

    [Theory]
    [InlineData(1, 1, "category_cycle")]
    [InlineData(1, 2, "category_cycle")]
    [InlineData(1, 4, "category_cycle")]
    [InlineData(null, 4, "category_too_deep")]
    [InlineData(5, 3, "category_too_deep")]
    [InlineData(null, 99, "parent_not_found")]
    [InlineData(1, 99, "parent_not_found")]
    public void Rejects_other_places(int? category, int? parent, string code)
    {
        var error = Assert.Throws<BusinessRuleException>(() => _hierarchy.EnsureCanPlace(MaybeId(category), MaybeId(parent)));

        Assert.Equal(code, error.Code);
    }

    [Fact]
    public void Descendants_include_the_category_itself()
    {
        Assert.Equal([Id(2), Id(3), Id(4)], _hierarchy.WithDescendants(Id(2)).Order());
        Assert.Equal([Id(6)], _hierarchy.WithDescendants(Id(6)));
    }

    // Attributes can't hold ids.
    private static Guid Id(int number) => new(number, 0, 0, new byte[8]);

    private static Guid? MaybeId(int? number) => number is { } known ? Id(known) : null;
}
