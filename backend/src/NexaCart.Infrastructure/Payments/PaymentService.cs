using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NexaCart.Application.Orders;
using NexaCart.Application.Payments;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Payments;
using NexaCart.Infrastructure.Email;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Payments;

internal sealed class PaymentService(
    ApplicationDbContext db, PaymentGateways gateways, IOptions<EmailOptions> web, TimeProvider clock) : IPaymentService
{
    public async Task<PaymentResponse> CheckoutAsync(int userId, int orderId, CancellationToken cancellationToken)
    {
        var (payment, request) = await db.InTransactionAsync(
            ct => StartAsync(userId, orderId, ct), cancellationToken);
        if (!payment.HasSession)
        {
            // Outside of the transaction, because a slow provider must not keep others waiting. When it fails, the next
            // attempt asks again with the same reference.
            var session = await gateways.Get(payment.Provider).CreateSessionAsync(request, cancellationToken);
            payment = await db.InTransactionAsync(async ct =>
            {
                await db.LockAsync(LockName(orderId), ct);
                var stored = await db.Payments.SingleAsync(stored => stored.Id == payment.Id, ct);
                stored.OpenSession(session.ProviderReference, session.CheckoutUrl);
                await db.SaveChangesAsync(ct);
                return stored;
            }, cancellationToken);
        }

        return await GetAsync(userId, payment.Id, cancellationToken);
    }

    public async Task<PaymentResponse> GetAsync(int userId, int id, CancellationToken cancellationToken)
    {
        var found = await (
            from payment in db.Payments.AsNoTracking()
            join order in db.Orders on payment.OrderId equals order.Id
            where payment.Id == id && order.UserId == userId
            select new { Payment = payment, order.Status }).SingleOrDefaultAsync(cancellationToken)
            ?? throw PaymentErrors.NotFound();

        var canBePaid = found.Payment.Status == PaymentStatus.Pending
            && found.Status == OrderStatus.Pending
            && found.Payment.ExpiresAt > clock.GetUtcNow();
        return new PaymentResponse(
            found.Payment.Id,
            found.Payment.OrderId,
            found.Payment.Status,
            found.Payment.Amount,
            found.Payment.Currency,
            canBePaid ? found.Payment.CheckoutUrl : null,
            found.Payment.ExpiresAt);
    }

    /// <summary>Two clicks at the same moment have to end at the same payment.</summary>
    private static string LockName(int orderId) => $"payment:{orderId}";

    /// <summary>Returns the pending payment of the order, or a new one, with what the provider has to know.</summary>
    private async Task<(Payment Payment, PaymentSessionRequest Request)> StartAsync(
        int userId, int orderId, CancellationToken cancellationToken)
    {
        await db.LockAsync(LockName(orderId), cancellationToken);
        var order = await db.Orders.AsNoTracking()
            .SingleOrDefaultAsync(order => order.Id == orderId && order.UserId == userId, cancellationToken)
            ?? throw OrderErrors.NotFound();
        if (!order.IsWaitingForPayment)
        {
            throw PaymentErrors.NotPayable();
        }

        var expiresAt = order.ReservationExpiresAt!.Value;
        if (expiresAt <= clock.GetUtcNow())
        {
            throw PaymentErrors.TooLate();
        }

        var payment = await db.Payments.SingleOrDefaultAsync(
            payment => payment.OrderId == orderId && payment.Status == PaymentStatus.Pending, cancellationToken);
        if (payment is null)
        {
            var gateway = gateways.Active ?? throw OrderErrors.PaymentMethodUnavailable();
            payment = Payment.Start(orderId, gateway.Name, order.GrandTotal, expiresAt);
            db.Payments.Add(payment);
            await db.SaveChangesAsync(cancellationToken);
        }

        var customer = await db.Users
            .Where(user => user.Id == userId)
            .Select(user => new PayingCustomer(
                user.FullName, user.Email, user.PhoneNumber ?? order.Address.PhoneNumber))
            .SingleAsync(cancellationToken);
        return (payment, new PaymentSessionRequest(
            payment.Reference,
            payment.Amount,
            payment.Currency,
            order.Number,
            customer,
            $"{web.Value.WebBaseUrl.TrimEnd('/')}/account/orders/{orderId}",
            expiresAt));
    }
}
