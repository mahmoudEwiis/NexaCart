using NexaCart.Application.Common.Models;
using NexaCart.Domain.Common;

namespace NexaCart.Application.Wishlists;

public static class WishlistRules
{
    /// <summary>The store loads all the ids at once, to mark the saved products.</summary>
    public const int MaxItems = 200;
}

public static class WishlistErrors
{
    public static BusinessRuleException Full() =>
        new("wishlist_full", $"A wishlist can have up to {WishlistRules.MaxItems} products");
}

public sealed record WishlistQuery : PageRequest;

public sealed class WishlistQueryValidator : PageRequestValidator<WishlistQuery>;
