using NexaCart.Application.Common.Exceptions;
using NexaCart.Domain.Common;

namespace NexaCart.Application.Returns;

public static class ReturnErrors
{
    /// <summary>Also used for returns of other customers, so the answer doesn't reveal which ids exist.</summary>
    public static NotFoundException NotFound() => new("return_not_found", "The return was not found");

    public static ConflictException NotReturnable() =>
        new("order_not_returnable", "This order can't be returned: it isn't delivered, or the time for it is over");

    public static ConflictException AlreadyOpen(Exception? innerException = null) =>
        new("return_already_open", "There is already an open return for this order", innerException);

    public static BusinessRuleException TooMany() =>
        new("return_quantity_too_high", "There aren't that many pieces of an item left to return");

    public static ConflictException Changed(Exception? innerException = null) =>
        new("return_changed", "The return was changed meanwhile. Load it again", innerException);
}
