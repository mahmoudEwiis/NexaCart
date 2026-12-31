namespace NexaCart.Application.Catalog;

public static class ProductRules
{
    public const int NameMaxLength = 200;
    public const int DescriptionMaxLength = 5000;
    public const int MetaTitleMaxLength = 200;
    public const int MetaDescriptionMaxLength = 500;
    public const int SkuMaxLength = 50;
    public const int AttributeNameMaxLength = 50;
    public const int AttributeValueMaxLength = 50;

    public const int MaxCategories = 20;
    public const int MaxVariants = 100;
    public const int MaxAttributes = 3;
    public const int MaxImages = 10;
    public const decimal MaxPrice = 9_999_999.99m;

    /// <summary>Letters and digits, separated by single hyphens, dots or underscores.</summary>
    public const string SkuPattern = @"^[A-Za-z0-9]+([-._][A-Za-z0-9]+)*\z";
}
