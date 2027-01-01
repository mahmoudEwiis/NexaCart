using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Notifications;

namespace NexaCart.API.Controllers;

/// <summary>What the signed-in user is told about their orders.</summary>
[ApiVersion(1.0)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class NotificationsController(INotificationService notifications, ICurrentUser currentUser)
    : ApiControllerBase
{
    /// <summary>Lists the notifications, the newest first.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<PagedResult<NotificationResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll(
        [FromQuery] NotificationsQuery query, CancellationToken cancellationToken) =>
        Success(await notifications.GetAllAsync(currentUser.Id, query, cancellationToken), "The notifications");

    /// <summary>Returns how many are unread.</summary>
    [HttpGet("unread")]
    [ProducesResponseType<ApiResponse<UnreadNotificationsResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CountUnread(CancellationToken cancellationToken) =>
        Success(await notifications.CountUnreadAsync(currentUser.Id, cancellationToken), "The unread notifications");

    /// <summary>Marks one notification and all older ones as read. Returns how many are still unread.</summary>
    [HttpPost("read")]
    [ProducesResponseType<ApiResponse<UnreadNotificationsResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ReadUntil(
        ReadNotificationsRequest request, CancellationToken cancellationToken) =>
        Success(
            await notifications.ReadUntilAsync(currentUser.Id, request.LastId, cancellationToken),
            "The notifications are read");

    /// <summary>Marks what is about one order as read. Returns how many are still unread.</summary>
    [HttpPost("orders/{orderId:guid}/read")]
    [ProducesResponseType<ApiResponse<UnreadNotificationsResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReadOrder(Guid orderId, CancellationToken cancellationToken) =>
        Success(
            await notifications.ReadOrderAsync(currentUser.Id, orderId, cancellationToken),
            "The notifications of the order are read");
}
