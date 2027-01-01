using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Settings;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Returns;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Returns;

/// <summary>What a customer can still return of an order.</summary>
/// <param name="Until">Null when nothing can be returned, now or ever.</param>
/// <param name="HasOpen">Whether a return is open. A new one has to wait for it.</param>
/// <param name="Quantities">How many pieces are left, by the id of the item.</param>
internal sealed record Returnable(
    DateTimeOffset? Until, bool HasOpen, IReadOnlyDictionary<Guid, int> Quantities);

internal sealed class ReturnPolicy(ApplicationDbContext db, IStoreSettingsService settings, TimeProvider clock)
{
    /// <param name="order">With its items and history.</param>
    /// <param name="cancellationToken">Stops the queries.</param>
    public async Task<Returnable> CheckAsync(Order order, CancellationToken cancellationToken)
    {
        if (order.DeliveredAt is not { } deliveredAt)
        {
            return new Returnable(null, HasOpen: false, new Dictionary<Guid, int>());
        }

        var until = deliveredAt.AddDays((await settings.GetAsync(cancellationToken)).ReturnWindowDays);
        var others = await db.ReturnRequests.AsNoTracking()
            .Include(request => request.Items)
            .Where(request => request.OrderId == order.Id
                && request.Status != ReturnStatus.Rejected
                && request.Status != ReturnStatus.Cancelled)
            .ToListAsync(cancellationToken);
        var taken = others
            .SelectMany(request => request.Items)
            .ToLookup(item => item.OrderItemId, item => item.Quantity);
        return new Returnable(
            until > clock.GetUtcNow() ? until : null,
            others.Exists(request => request.Status != ReturnStatus.Received),
            order.Items.ToDictionary(item => item.Id, item => item.Quantity - taken[item.Id].Sum()));
    }
}
