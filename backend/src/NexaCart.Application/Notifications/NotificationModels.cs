using FluentValidation;
using NexaCart.Application.Common.Models;
using NexaCart.Domain.Notifications;

namespace NexaCart.Application.Notifications;

public sealed record NotificationsQuery : PageRequest;

public sealed class NotificationsQueryValidator : PageRequestValidator<NotificationsQuery>;

/// <param name="Id">Newer ones have a higher id.</param>
/// <param name="Type">What happened.</param>
/// <param name="OrderId">The order it is about.</param>
/// <param name="OrderNumber">What the customer calls the order.</param>
/// <param name="IsRead">Whether the customer saw it.</param>
/// <param name="CreatedAt">When it happened.</param>
public sealed record NotificationResponse(
    int Id, NotificationType Type, int OrderId, string OrderNumber, bool IsRead, DateTimeOffset CreatedAt);

/// <param name="UnreadCount">How many the customer didn't see yet.</param>
public sealed record UnreadNotificationsResponse(int UnreadCount);

/// <param name="LastId">The newest one that the customer saw. What came later stays unread.</param>
public sealed record ReadNotificationsRequest(int LastId);

public sealed class ReadNotificationsRequestValidator : AbstractValidator<ReadNotificationsRequest>
{
    public ReadNotificationsRequestValidator() => RuleFor(request => request.LastId).GreaterThan(0);
}
