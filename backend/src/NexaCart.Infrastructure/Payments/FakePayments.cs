using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Payments;
using NexaCart.Domain.Payments;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Payments;

internal sealed class FakePayments(
    ApplicationDbContext db, PaymentGateways gateways, IPaymentWebhooks webhooks, PaymentLinks links) : IFakePayments
{
    public async Task<FakePayment> GetAsync(string providerReference, CancellationToken cancellationToken)
    {
        FindGateway();
        return await (
            from payment in db.Payments
            join order in db.Orders on payment.OrderId equals order.Id
            where payment.Provider == FakePaymentGateway.GatewayName && payment.ProviderReference == providerReference
            select new FakePayment(order.Number, payment.Amount, payment.Currency, payment.Status))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw PaymentErrors.NotFound();
    }

    public async Task<string> CompleteAsync(
        string providerReference, bool succeeds, CancellationToken cancellationToken)
    {
        var gateway = FindGateway();
        var payment = await db.Payments.AsNoTracking().SingleOrDefaultAsync(
            payment => payment.Provider == FakePaymentGateway.GatewayName
                && payment.ProviderReference == providerReference,
            cancellationToken)
            ?? throw PaymentErrors.NotFound();

        // The same way as a real one, signature and all.
        await webhooks.ReceiveAsync(
            FakePaymentGateway.GatewayName,
            gateway.Sign(new PaymentNotification(
                $"evt_{Guid.NewGuid():N}",
                payment.Reference,
                succeeds ? PaymentStatus.Paid : PaymentStatus.Failed,
                payment.Amount,
                payment.Currency,
                $"txn_{payment.Reference:N}")),
            cancellationToken);
        return links.Order(payment.OrderId);
    }

    private FakePaymentGateway FindGateway() =>
        gateways.Active as FakePaymentGateway ?? throw PaymentErrors.NotFound();
}
