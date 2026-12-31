using NexaCart.Application.Common.Exceptions;
using NexaCart.Domain.Common;

namespace NexaCart.Application.Reviews;

public static class ReviewErrors
{
    public static NotFoundException NotFound() => new("review_not_found", "The review was not found");

    public static BusinessRuleException NotReceived() =>
        new("product_not_received", "Only customers who received the product can review it");

    public static ConflictException AlreadyWritten(Exception? innerException = null) =>
        new("review_exists", "The customer already reviewed this product", innerException);

    public static ConflictException Changed(Exception? innerException = null) =>
        new("review_changed", "The review was changed meanwhile. Load it again", innerException);
}
