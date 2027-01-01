using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexaCart.Application.Notifications;
using NexaCart.Application.Payments;
using NexaCart.Domain.Notifications;
using NexaCart.Infrastructure.Email;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class NotificationTests(ApiFactory factory) : PaymentTestBase(factory)
{
    private const string Notifications = "/api/v1/notifications";

    [Fact]
    public async Task Customer_is_told_about_every_step_of_an_order()
    {
        var (customer, orderId) = await PlaceNewAsync();
        Assert.Empty(await ReadTypesAsync(customer));

        var order = await MoveAsync(orderId, "Confirmed", "Processing", "Shipped", "Delivered");

        var list = (await GetAsync(Notifications, customer.Token)).Data;
        Assert.Equal(4, list.GetProperty("totalCount").GetInt32());
        Assert.Equal(["OrderDelivered", "OrderShipped", "OrderProcessing", "OrderConfirmed"], Types(list));
        var newest = list.GetProperty("items")[0];
        Assert.Equal(orderId, newest.GetProperty("orderId").GetGuid());
        Assert.Equal(
            order.GetProperty("order").GetProperty("number").GetString(),
            newest.GetProperty("orderNumber").GetString());
        Assert.False(newest.GetProperty("isRead").GetBoolean());
        Assert.Equal(4, await CountUnreadAsync(customer));

        var second = (await GetAsync($"{Notifications}?page=2&pageSize=3", customer.Token)).Data;
        Assert.Equal(["OrderConfirmed"], Types(second));
    }

    [Fact]
    public async Task Refused_step_tells_nothing()
    {
        var (customer, orderId) = await PlaceNewAsync();
        var refused = await SendToAsync(HttpMethod.Patch, $"{AdminOrders}/{orderId}/status", Token, new
        {
            status = "Delivered",
            version = (await ReadOrderAsync(orderId)).GetProperty("version").GetString()
        });

        AssertError(refused, HttpStatusCode.Conflict, "order_status_not_allowed");
        Assert.Empty(await ReadTypesAsync(customer));
    }

    [Fact]
    public async Task Online_order_tells_about_the_payment_or_that_it_never_came()
    {
        var paid = await StartAsync();
        var late = await StartAsync();
        var cancelled = await StartAsync();

        await SendAsync(Paid(paid));
        // The provider can repeat itself.
        await SendAsync(Paid(paid));
        await SendToAsync(
            HttpMethod.Post, $"{Orders}/{cancelled.OrderId}/cancel", cancelled.Customer.Token, new { });
        await WithDatabaseAsync(db => db.Orders
            .Where(order => order.Id == late.OrderId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(order => order.ReservationExpiresAt, DateTimeOffset.UtcNow.AddSeconds(-1)),
                Cancellation));
        await RunAsync<IPaymentDeadlines>(deadlines => deadlines.CancelOverdueAsync(Cancellation));

        Assert.Equal(["OrderConfirmed"], await ReadTypesAsync(paid.Customer));
        Assert.Equal(["OrderNotPaid"], await ReadTypesAsync(late.Customer));
        Assert.Equal(["OrderCancelled"], await ReadTypesAsync(cancelled.Customer));
    }

    [Fact]
    public async Task Reading_only_counts_for_what_the_customer_saw()
    {
        var (customer, first) = await PlaceNewAsync();
        var second = await PlaceAgainAsync(customer);
        await MoveAsync(first, "Confirmed", "Processing");
        await MoveAsync(second, "Confirmed");
        var seen = Id((await GetAsync(Notifications, customer.Token)).Data.GetProperty("items")[0]);
        await MoveAsync(second, "Processing");
        await MoveAsync(first, "Shipped");
        Assert.Equal(5, await CountUnreadAsync(customer));

        var read = await SendToAsync(HttpMethod.Post, $"{Notifications}/read", customer.Token, new { lastId = seen });
        Assert.Equal(HttpStatusCode.OK, read.Status);
        Assert.Equal(2, Unread(read));

        read = await SendToAsync(HttpMethod.Post, $"{Notifications}/orders/{first}/read", customer.Token);
        Assert.Equal(1, Unread(read));
        var items = (await GetAsync(Notifications, customer.Token)).Data.GetProperty("items").EnumerateArray();
        Assert.Equal(
            [true, false, true, true, true], items.Select(item => item.GetProperty("isRead").GetBoolean()));

        var wrong = await SendToAsync(HttpMethod.Post, $"{Notifications}/read", customer.Token, new { });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.Status);
    }

    [Fact]
    public async Task Everybody_only_gets_their_own()
    {
        var (customer, orderId) = await PlaceNewAsync();
        await MoveAsync(orderId, "Confirmed");
        var id = Id((await GetAsync(Notifications, customer.Token)).Data.GetProperty("items")[0]);
        var other = await NewCustomerAsync();

        Assert.Empty(await ReadTypesAsync(other));
        await SendToAsync(HttpMethod.Post, $"{Notifications}/read", other.Token, new { lastId = id });
        await SendToAsync(HttpMethod.Post, $"{Notifications}/orders/{orderId}/read", other.Token);

        Assert.Equal(1, await CountUnreadAsync(customer));
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(Notifications, null)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync($"{Notifications}/unread", null)).Status);
    }

    [Theory]
    [InlineData("en", "is on its way", "Carrier: Fast", "dir=\"ltr\"")]
    [InlineData("ar", "في الطريق", "شركة الشحن: Fast", "dir=\"rtl\"")]
    public async Task Emails_are_sent_once_in_the_language_of_the_customer(
        string language, string subject, string carrier, string direction)
    {
        var (_, orderId) = await PlaceNewAsync();
        var email = await FindEmailAsync(orderId, language);
        var number = (await MoveAsync(orderId, "Confirmed", "Processing", "Shipped"))
            .GetProperty("order").GetProperty("number").GetString()!;

        // Like two servers.
        await Task.WhenAll(SendDueAsync(), SendDueAsync());
        await SendDueAsync();

        var messages = OrderEmailsTo(email);
        Assert.Equal(3, messages.Count);
        var shipped = Assert.Single(messages, message => message.Name == "order-OrderShipped");
        Assert.Contains(subject, shipped.Subject, StringComparison.Ordinal);
        Assert.Contains(number, shipped.Subject, StringComparison.Ordinal);
        Assert.Contains(carrier, shipped.Text, StringComparison.Ordinal);
        Assert.Contains(direction, shipped.Html, StringComparison.Ordinal);
        Assert.EndsWith($"http://localhost:4300/account/orders/{orderId}", shipped.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Email_that_fails_is_tried_again_later_but_not_forever()
    {
        await SendDueAsync();
        var (customer, orderId) = await PlaceNewAsync();
        var email = await FindEmailAsync(orderId, "en");
        await MoveAsync(orderId, "Confirmed");
        await using var broken = Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<IEmailSender, BrokenSender>()));

        await SendDueAsync(broken.Services);
        // Too early.
        await SendDueAsync();
        Assert.Empty(OrderEmailsTo(email));
        await MakeDueAsync(orderId);
        await SendDueAsync();
        Assert.Single(OrderEmailsTo(email));

        await MoveAsync(orderId, "Processing");
        for (var attempt = 0; attempt < Notification.MaxEmailAttempts; attempt++)
        {
            await MakeDueAsync(orderId);
            await SendDueAsync(broken.Services);
        }

        await WithDatabaseAsync(async db =>
        {
            var given = await db.Notifications.OrderBy(notification => notification.CreatedAt)
                .LastAsync(notification => notification.OrderId == orderId, Cancellation);
            Assert.Equal((Notification.MaxEmailAttempts, null), (given.EmailAttempts, given.EmailDueAt));
        });
        // The store still tells it.
        Assert.Equal(["OrderProcessing", "OrderConfirmed"], await ReadTypesAsync(customer));
    }

    private sealed class BrokenSender : IEmailSender
    {
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken) =>
            throw new IOException("The mail server is away.");
    }

    private async Task<(Customer Customer, Guid OrderId)> PlaceNewAsync()
    {
        var customer = await NewCustomerAsync();
        return (customer, await PlaceAgainAsync(customer));
    }

    private async Task<Guid> PlaceAgainAsync(Customer customer)
    {
        await AddToCartAsync(customer, await AddForSaleAsync(stock: 5));
        var placed = await PlaceAsync(customer, 160);
        Assert.Equal(HttpStatusCode.Created, placed.Status);
        return Id(placed.Data);
    }

    private static List<string?> Types(JsonElement list) =>
        [.. list.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("type").GetString())];

    private async Task<List<string?>> ReadTypesAsync(Customer customer) =>
        Types((await GetAsync(Notifications, customer.Token)).Data);

    private static int Unread(AuthResult result) => result.Data.GetProperty("unreadCount").GetInt32();

    private async Task<int> CountUnreadAsync(Customer customer) =>
        Unread(await GetAsync($"{Notifications}/unread", customer.Token));

    /// <summary>Also chooses the language of the customer.</summary>
    private async Task<string> FindEmailAsync(Guid orderId, string language)
    {
        var email = "";
        await WithDatabaseAsync(async db =>
        {
            var customer = await db.Users.SingleAsync(
                user => db.Orders.Any(order => order.Id == orderId && order.UserId == user.Id), Cancellation);
            customer.Language = language;
            await db.SaveChangesAsync(Cancellation);
            email = customer.Email!;
        });
        return email;
    }

    private List<EmailMessage> OrderEmailsTo(string email) =>
        [.. Factory.Emails.To(email).Where(message => message.Name.StartsWith("order-", StringComparison.Ordinal))];

    private Task MakeDueAsync(Guid orderId) => WithDatabaseAsync(db => db.Notifications
        .Where(notification => notification.OrderId == orderId && notification.EmailDueAt != null)
        .ExecuteUpdateAsync(
            set => set.SetProperty(notification => notification.EmailDueAt, DateTimeOffset.UtcNow.AddSeconds(-1)),
            Cancellation));

    private Task SendDueAsync(IServiceProvider? services = null) =>
        RunAsync<INotificationEmails>(emails => emails.SendDueAsync(Cancellation), services);

    private async Task RunAsync<TService>(Func<TService, Task> action, IServiceProvider? services = null)
        where TService : notnull
    {
        await using var scope = (services ?? Factory.Services).CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<TService>());
    }
}
