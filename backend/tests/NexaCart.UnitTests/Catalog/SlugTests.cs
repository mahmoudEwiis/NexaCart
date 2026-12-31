using NexaCart.Domain.Catalog;

namespace NexaCart.UnitTests.Catalog;

public class SlugTests
{
    [Theory]
    [InlineData("Mobiles", "mobiles")]
    [InlineData("  Men's  Shoes & Bags! ", "mens-shoes-bags")]
    [InlineData("L’Oréal", "loreal")]
    [InlineData("4K TVs -- 55\"", "4k-tvs-55")]
    [InlineData("موبايلات Samsung", "samsung")]
    public void Name_becomes_a_valid_slug(string name, string expected)
    {
        var slug = Slug.From(name);

        Assert.Equal(expected, slug);
        Assert.Matches(Slug.Pattern, slug);
    }

    [Theory]
    [InlineData("موبايلات")]
    [InlineData("!!!")]
    public void Name_without_english_letters_has_no_slug(string name) => Assert.Empty(Slug.From(name));

    [Theory]
    [InlineData("Shoes")]
    [InlineData("-shoes")]
    [InlineData("mens--shoes")]
    [InlineData("shoes/men")]
    [InlineData("shoes\n")]
    public void Pattern_rejects_other_texts(string value) => Assert.DoesNotMatch(Slug.Pattern, value);
}
