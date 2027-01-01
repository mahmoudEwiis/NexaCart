using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>What employees do with the accounts of customers. A piece costs 100, the delivery 60.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class CustomerTests(ApiFactory factory) : PaymentTestBase(factory)
{
    private const string Customers = "/api/v1/admin/customers";

    [Fact]
    public async Task Customers_are_found_by_what_employees_know()
    {
        var (email, login) = await RegisterNewAsync();
        var id = UserId(login);
        var name = $"Nadia {Guid.NewGuid():N}";
        var phone = $"{Random.Shared.NextInt64(1_000_000_000, 9_999_999_999)}";
        await WithDatabaseAsync(db => db.Users.Where(user => user.Id == id).ExecuteUpdateAsync(
            set => set.SetProperty(user => user.FullName, name).SetProperty(user => user.PhoneNumber, $"+20{phone}"),
            Cancellation));

        foreach (var search in new[] { email[..20], name[4..], phone, $" {name} " })
        {
            var found = await FindAsync($"search={Uri.EscapeDataString(search)}");
            Assert.Equal(id, Id(Assert.Single(found)));
        }

        var customer = Assert.Single(await FindAsync($"search={email}&isActive=true"));
        Assert.Equal((name, email), (Text(customer, "fullName"), Text(customer, "email")));
        Assert.Equal(0, customer.GetProperty("orderCount").GetInt32());
        Assert.Equal(0, customer.GetProperty("paidTotal").GetDecimal());
        Assert.Equal(JsonValueKind.Null, customer.GetProperty("lastOrderAt").ValueKind);
        Assert.Empty(await FindAsync($"search={email}&isActive=false"));
        Assert.Equal(
            HttpStatusCode.BadRequest, (await GetAsync($"{Customers}?search={new string('a', 101)}", Token)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await GetAsync($"{Customers}?sort=Oldest", Token)).Status);
    }

    [Fact]
    public async Task Customers_are_sorted_by_what_they_paid_and_by_their_last_order()
    {
        var name = $"Sorted {Guid.NewGuid():N}";
        var refunded = await StartAsync();
        await SendAsync(Paid(refunded));
        await RefundAsync(refunded.PaymentId, 60);
        var loyal = await StartAsync();
        await SendAsync(Paid(loyal));
        // Ordered last, but never paid.
        var unpaid = await NewCustomerAsync();
        await OrderAsync(unpaid);
        var visitor = await NewCustomerAsync();
        var ids = new List<Guid>();
        foreach (var customer in new[] { refunded.Customer, loyal.Customer, unpaid, visitor })
        {
            ids.Add(await IdOfAsync(customer));
        }

        await WithDatabaseAsync(db => db.Users.Where(user => ids.Contains(user.Id)).ExecuteUpdateAsync(
            set => set.SetProperty(user => user.FullName, name), Cancellation));

        var byPaid = await FindAsync($"search={name}&sort=HighestPaid");
        Assert.Equal([ids[1], ids[0], ids[3], ids[2]], byPaid.Select(Id));
        Assert.Equal(
            [160, 100, 0, 0], byPaid.Select(customer => customer.GetProperty("paidTotal").GetDecimal()));
        Assert.Equal(
            [ids[2], ids[1], ids[0], ids[3]], (await FindAsync($"search={name}&sort=LastOrder")).Select(Id));
        Assert.Equal(
            [ids[3], ids[2], ids[1], ids[0]], (await FindAsync($"search={name}")).Select(Id));
        // The same number as on the page of the customer.
        var details = (await GetAsync($"{Customers}/{ids[0]}", Token)).Data;
        Assert.Equal(100, details.GetProperty("customer").GetProperty("paidTotal").GetDecimal());

        await ChangeAsync(ids[2], isActive: false, "Test");
        var counts = (await GetAsync($"{Customers}/counts?search={name}", Token)).Data;
        Assert.Equal(
            (3, 1), (counts.GetProperty("active").GetInt32(), counts.GetProperty("inactive").GetInt32()));
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await GetAsync($"{Customers}/counts?search={new string('a', 101)}", Token)).Status);
    }

    [Fact]
    public async Task Page_of_a_customer_sums_up_the_orders()
    {
        var paid = await StartAsync();
        await SendAsync(Paid(paid));
        await RefundAsync(paid.PaymentId, 60);
        var customer = paid.Customer;
        var cancelled = await OrderAsync(customer);
        await MoveAsync(cancelled, "Cancelled");
        var refused = await OrderAsync(customer);
        await MoveAsync(refused, "Confirmed", "Processing", "Shipped", "Returned");
        // Not paid yet.
        await OrderAsync(customer);
        var other = await NewCustomerAsync();
        await OrderAsync(other);

        var id = await IdOfAsync(customer);
        var details = (await GetAsync($"{Customers}/{id}", Token)).Data;
        Assert.Equal(4, details.GetProperty("customer").GetProperty("orderCount").GetInt32());
        Assert.Equal(1, details.GetProperty("cancelledCount").GetInt32());
        Assert.Equal(1, details.GetProperty("returnedCount").GetInt32());
        Assert.Equal(100, details.GetProperty("customer").GetProperty("paidTotal").GetDecimal());
        Assert.False(details.GetProperty("customer").GetProperty("isEmployee").GetBoolean());
        Assert.Equal(JsonValueKind.Null, details.GetProperty("deactivation").ValueKind);

        var orders = (await GetAsync($"{AdminOrders}?customerId={id}", Token)).Data;
        Assert.Equal(4, orders.GetProperty("totalCount").GetInt32());
        AssertError(await GetAsync($"{Customers}/{Guid.NewGuid()}", Token), HttpStatusCode.NotFound, "customer_not_found");
    }

    [Fact]
    public async Task Deactivated_customer_is_out_at_once_until_activated_again()
    {
        var (email, login) = await RegisterNewAsync();
        var id = UserId(login);
        var customer = new Customer(login.AccessToken, await AddAddressAsync(login.AccessToken, Cairo));
        var orderId = await OrderAsync(customer);
        await AddToCartAsync(customer, await AddForSaleAsync(stock: 5));

        var changed = await ChangeAsync(id, isActive: false, " Refuses every order ");
        Assert.Equal(HttpStatusCode.OK, changed.Status);
        Assert.False(changed.Data.GetProperty("customer").GetProperty("isActive").GetBoolean());
        var deactivation = changed.Data.GetProperty("deactivation");
        Assert.Equal("Refuses every order", Text(deactivation, "reason"));
        Assert.Equal("Sara Ali", Text(deactivation, "userName"));

        AssertError(await RefreshAsync(login.RefreshToken), HttpStatusCode.Unauthorized, "session_ended");
        AssertError(await LoginAsync(email), HttpStatusCode.Forbidden, "account_disabled");
        AssertError(await PlaceAsync(customer, 160), HttpStatusCode.Unauthorized, "session_ended");
        // What was ordered before goes on.
        await MoveAsync(orderId, "Confirmed");

        // Repeating it keeps the first reason.
        await ChangeAsync(id, isActive: false, "Again");
        await WithDatabaseAsync(async db => Assert.Equal(
            1, await db.AuditLogs.CountAsync(
                entry => entry.EntityId == $"{id}" && entry.Action == "customer.deactivated", Cancellation)));

        changed = await ChangeAsync(id, isActive: true);
        Assert.Equal(JsonValueKind.Null, changed.Data.GetProperty("deactivation").ValueKind);
        AssertError(await RefreshAsync(login.RefreshToken), HttpStatusCode.Unauthorized, "session_ended");
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email)).Status);
    }

    [Fact]
    public async Task Employees_are_not_managed_with_the_customers()
    {
        var admin = await SignInAsAsync(Roles.SuperAdmin);
        var id = UserId(admin);

        var details = (await GetAsync($"{Customers}/{id}", Token)).Data;
        Assert.True(details.GetProperty("customer").GetProperty("isEmployee").GetBoolean());
        AssertError(
            await ChangeAsync(id, isActive: false, "Test"),
            HttpStatusCode.UnprocessableEntity,
            "customer_is_employee");
        Assert.Equal(HttpStatusCode.OK, (await GetMeAsync(admin.AccessToken)).Status);
    }

    [Fact]
    public async Task Deactivating_needs_a_reason_and_the_permission()
    {
        var id = UserId(await SignInNewUserAsync());
        foreach (var body in new object[] { new { }, new { isActive = false }, new { isActive = false, reason = " " } })
        {
            Assert.Equal(
                HttpStatusCode.BadRequest,
                (await SendToAsync(HttpMethod.Patch, $"{Customers}/{id}/status", Token, body)).Status);
        }

        var orderManager = (await SignInAsAsync(Roles.OrderManager)).AccessToken;
        Assert.Equal(HttpStatusCode.OK, (await GetAsync($"{Customers}/{id}", orderManager)).Status);
        AssertError(
            await ChangeAsync(id, isActive: false, "Test", orderManager), HttpStatusCode.Forbidden, "forbidden");
        var productManager = (await SignInAsAsync(Roles.ProductManager)).AccessToken;
        AssertError(await GetAsync(Customers, productManager), HttpStatusCode.Forbidden, "forbidden");
        AssertError(await GetAsync($"{Customers}/counts", productManager), HttpStatusCode.Forbidden, "forbidden");
        AssertError(
            await ChangeAsync(Guid.NewGuid(), isActive: false, "Test"), HttpStatusCode.NotFound, "customer_not_found");
    }

    private async Task<(string Email, AuthResult Login)> RegisterNewAsync()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        return (email, await LoginAsync(email));
    }

    private async Task<Guid> OrderAsync(Customer customer)
    {
        await AddToCartAsync(customer, await AddForSaleAsync(stock: 5));
        var placed = await PlaceAsync(customer, 160);
        Assert.Equal(HttpStatusCode.Created, placed.Status);
        return Id(placed.Data);
    }

    private async Task<Guid> IdOfAsync(Customer customer) => Id((await GetMeAsync(customer.Token)).Data);

    private async Task<List<JsonElement>> FindAsync(string query) =>
        [.. (await GetAsync($"{Customers}?{query}", Token)).Data.GetProperty("items").EnumerateArray()];

    private Task<AuthResult> ChangeAsync(Guid id, bool isActive, string? reason = null, string? token = null) =>
        SendToAsync(HttpMethod.Patch, $"{Customers}/{id}/status", token ?? Token, new { isActive, reason });

    private static string? Text(JsonElement item, string property) => item.GetProperty(property).GetString();
}
