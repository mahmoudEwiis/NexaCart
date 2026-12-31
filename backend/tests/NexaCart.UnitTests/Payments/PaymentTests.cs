using NexaCart.Domain.Payments;

namespace NexaCart.UnitTests.Payments;

public class PaymentTests
{
    private static readonly DateTimeOffset Expiry = new(2027, 1, 1, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public void New_payment_waits_for_its_session()
    {
        var payment = Payment.Start(orderId: 5, "Fake", 560, Expiry);

        Assert.Equal((5, "Fake", 560, "EGP", PaymentStatus.Pending, Expiry),
            (payment.OrderId, payment.Provider, payment.Amount, payment.Currency, payment.Status, payment.ExpiresAt));
        Assert.NotEqual(Guid.Empty, payment.Reference);
        Assert.False(payment.HasSession);
    }

    [Fact]
    public void First_session_stays()
    {
        var payment = Payment.Start(orderId: 5, "Fake", 560, Expiry);

        payment.OpenSession("first", "https://pay.example/first");
        payment.OpenSession("second", "https://pay.example/second");

        Assert.Equal(("first", "https://pay.example/first"), (payment.ProviderReference, payment.CheckoutUrl));
    }

    [Fact]
    public void Money_that_arrived_counts_whatever_the_order_of_the_messages()
    {
        var payment = Payment.Start(orderId: 5, "Fake", 560, Expiry);
        Assert.Throws<InvalidOperationException>(() => payment.RequireRefund(Expiry));

        payment.Fail();
        Assert.Equal(PaymentStatus.Failed, payment.Status);
        payment.MarkPaid("txn", Expiry);
        payment.Fail();
        Assert.Equal((PaymentStatus.Paid, "txn", Expiry), (payment.Status, payment.TransactionReference, payment.PaidAt));

        payment.RequireRefund(Expiry);
        payment.RequireRefund(Expiry.AddDays(1));
        Assert.Equal(Expiry, payment.RefundDueAt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Nothing_can_not_be_paid(int amount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Payment.Start(orderId: 5, "Fake", amount, Expiry));
}
