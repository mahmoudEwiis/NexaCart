using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace NexaCart.IntegrationTests.Infrastructure;

/// <summary>Places orders as a customer, in a store that delivers to one governorate.</summary>
public abstract class OrderTestBase(ApiFactory factory) : InventoryTestBase(factory), IAsyncLifetime
{
    protected const string Orders = "/api/v1/orders";
    protected const string Cart = "/api/v1/cart";
    protected const string Addresses = "/api/v1/addresses";
    protected const int Cairo = 1;
    protected const int WithoutDelivery = 2;

    protected sealed record Customer(string Token, Guid AddressId);

    async ValueTask IAsyncLifetime.InitializeAsync()
    {
        await InitializeAsync();
        await ResetStoreAsync(shippingPrice: 60);
    }

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        await CleanUpAsync();
        // The other tests start with a store that delivers nowhere.
        await ResetStoreAsync(shippingPrice: null);
        await DisposeAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>For what a test class started itself.</summary>
    protected virtual ValueTask CleanUpAsync() => ValueTask.CompletedTask;

    protected Task ResetStoreAsync(decimal? shippingPrice, decimal? freeShippingThreshold = null) =>
        WithDatabaseAsync(async db =>
        {
            await db.ShippingRates.ExecuteDeleteAsync(Cancellation);
            await db.StoreSettings.ExecuteUpdateAsync(
                set => set.SetProperty(settings => settings.FreeShippingThreshold, freeShippingThreshold), Cancellation);
            if (shippingPrice is { } price)
            {
                db.ShippingRates.Add(new Domain.Shipping.ShippingRate { GovernorateId = Cairo, Price = price });
                await db.SaveChangesAsync(Cancellation);
            }
        });

    protected async Task<Guid> AddForSaleAsync(int stock)
    {
        var variantId = (await AddPublishedAsync("S")).VariantIds[0];
        await ReceiveAsync(variantId, stock);
        return variantId;
    }

    protected async Task<Customer> NewCustomerAsync()
    {
        var token = (await SignInNewUserAsync()).AccessToken;
        return new Customer(token, await AddAddressAsync(token, Cairo));
    }

    protected async Task<Guid> AddAddressAsync(string token, int governorateId)
    {
        var added = await SendToAsync(HttpMethod.Post, Addresses, token, new
        {
            recipientName = "Sara Ali",
            phoneNumber = "01012345678",
            governorateId,
            city = "Nasr City",
            street = "Makram Ebeid",
            buildingNumber = "12"
        });
        Assert.Equal(HttpStatusCode.Created, added.Status);
        return GuidOf(added.Data);
    }

    protected async Task AddToCartAsync(Customer customer, Guid variantId, int quantity = 1) => Assert.Equal(
        HttpStatusCode.OK,
        (await SendToAsync(HttpMethod.Post, $"{Cart}/items", customer.Token, new { variantId, quantity })).Status);

    protected async Task<int> CountInCartAsync(Customer customer) =>
        (await GetAsync(Cart, customer.Token)).Data.GetProperty("itemCount").GetInt32();

    protected Task<AuthResult> PreviewAsync(Customer customer) =>
        GetAsync($"{Orders}/preview?addressId={customer.AddressId}", customer.Token);

    protected Task<AuthResult> PlaceAsync(
        Customer customer, decimal expectedTotal, Guid? key = null, string paymentMethod = "CashOnDelivery") =>
        SendAsync(
            customer.Token,
            $"{key ?? Guid.NewGuid()}",
            new { addressId = customer.AddressId, paymentMethod, expectedTotal });

    protected Task<AuthResult> SendAsync(string token, string key, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Orders) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("Idempotency-Key", key);
        return SendAsync(request, Factory);
    }

    protected static int Id(JsonElement item) => item.GetProperty("id").GetInt32();

    protected static (decimal Subtotal, decimal ShippingFee, decimal TaxTotal, decimal GrandTotal) Amounts(JsonElement price) =>
    (
        price.GetProperty("subtotal").GetDecimal(),
        price.GetProperty("shippingFee").GetDecimal(),
        price.GetProperty("taxTotal").GetDecimal(),
        price.GetProperty("grandTotal").GetDecimal()
    );
}
