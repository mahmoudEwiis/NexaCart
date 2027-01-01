using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexaCart.Application.Inventory;
using NexaCart.Application.Users;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.IntegrationTests.Infrastructure;

/// <summary>Adds products and moves their stock, both as an employee and for orders.</summary>
public abstract class InventoryTestBase(ApiFactory factory) : AuthTestBase(factory), IAsyncLifetime
{
    protected const string Inventory = "/api/v1/admin/inventory";
    protected const string Products = "/api/v1/admin/products";

    // Far from the ids of the orders that customers place in other tests.
    private static int _lastOrderId = 1_000_000_000;

    private Guid _sizeId;

    protected sealed record AddedProduct(Guid Id, string Name, string Version, IReadOnlyList<Guid> VariantIds);

    protected AuthResult Login { get; private set; } = null!;

    protected string Token => Login.AccessToken;

    public async ValueTask InitializeAsync()
    {
        Login = await SignInAsAsync(Roles.StoreManager);
        var size = await SendToAsync(
            HttpMethod.Post, "/api/v1/admin/product-attributes", Token, new { name = NewName() });
        _sizeId = size.Data.GetProperty("id").GetGuid();
    }

    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    /// <summary>Every test uses orders of its own.</summary>
    protected static int NewOrderId() => Interlocked.Increment(ref _lastOrderId);

    /// <summary>The SKUs are the product's name and the size.</summary>
    protected async Task<AddedProduct> AddProductAsync(params string[] sizes)
    {
        var name = NewName();
        var added = await SendToAsync(HttpMethod.Post, Products, Token, new
        {
            name,
            variants = sizes.Select(size => Variant(null, $"{name}-{size}", size))
        });
        Assert.Equal(HttpStatusCode.Created, added.Status);
        return new AddedProduct(
            added.Data.GetProperty("id").GetGuid(),
            name,
            added.Data.GetProperty("version").GetString()!,
            [.. added.Data.GetProperty("variants").EnumerateArray().Select(variant => variant.GetProperty("id").GetGuid())]);
    }

    /// <summary>Adds a product that customers can see.</summary>
    protected async Task<AddedProduct> AddPublishedAsync(params string[] sizes)
    {
        var product = await AddProductAsync(sizes);
        var published = await SendToAsync(
            HttpMethod.Patch, $"{Products}/{product.Id}/status", Token, new { isPublished = true });
        Assert.Equal(HttpStatusCode.OK, published.Status);
        return product;
    }

    /// <summary>Keeps these variants, and adds a new one for every null.</summary>
    protected Task<AuthResult> UpdateProductAsync(AddedProduct product, params Guid?[] variantIds) => SendToAsync(
        HttpMethod.Put,
        $"{Products}/{product.Id}",
        Token,
        new
        {
            name = product.Name,
            version = product.Version,
            variants = variantIds.Select((id, index) => Variant(id, $"{product.Name}-NEW{index}", $"New {index}"))
        });

    protected async Task<Guid> AddVariantAsync(int stock = 0)
    {
        var variantId = (await AddProductAsync("S")).VariantIds[0];
        if (stock > 0)
        {
            await ReceiveAsync(variantId, stock);
        }

        return variantId;
    }

    protected Task<AuthResult> AdjustAsync(Guid variantId, string? type, int quantity, string? reason = null) =>
        SendToAsync(HttpMethod.Post, $"{Inventory}/adjustments", Token, new { variantId, type, quantity, reason });

    protected async Task ReceiveAsync(Guid variantId, int quantity) =>
        Assert.Equal(HttpStatusCode.OK, (await AdjustAsync(variantId, "StockReceived", quantity)).Status);

    protected Task ReserveAsync(int orderId, params (Guid VariantId, int Quantity)[] items) => MoveOrderAsync(stock =>
        stock.ReserveAsync(
            orderId, [.. items.Select(item => new OrderStockItem(item.VariantId, item.Quantity))], Cancellation));

    /// <summary>Does what a request that changes an order does: its own connection and transaction.</summary>
    protected async Task MoveOrderAsync(Func<IOrderStock, Task> action)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var stock = scope.ServiceProvider.GetRequiredService<IOrderStock>();
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(Cancellation);
            await action(stock);
            await transaction.CommitAsync(Cancellation);
        });
    }

    protected Task<List<JsonElement>> ListAsync(string query) => ReadItemsAsync($"{Inventory}?{query}");

    protected Task<List<JsonElement>> TransactionsAsync(string query) =>
        ReadItemsAsync($"{Inventory}/transactions?pageSize=100&{query}");

    protected async Task AssertStockAsync(Guid variantId, int onHand, int reserved)
    {
        await WithDatabaseAsync(async db =>
        {
            var stock = await db.Inventories.SingleAsync(item => item.ProductVariantId == variantId, Cancellation);
            Assert.Equal((onHand, reserved), (stock.OnHandQuantity, stock.ReservedQuantity));
        });

        // The history always adds up to the stock.
        var transactions = await TransactionsAsync($"variantId={variantId}");
        Assert.Equal(onHand, transactions.Sum(transaction => transaction.GetProperty("onHandChange").GetInt32()));
        Assert.Equal(reserved, transactions.Sum(transaction => transaction.GetProperty("reservedChange").GetInt32()));
    }

    protected static void AssertStock(JsonElement item, int onHand, int reserved)
    {
        Assert.Equal(onHand, item.GetProperty("onHand").GetInt32());
        Assert.Equal(reserved, item.GetProperty("reserved").GetInt32());
        Assert.Equal(onHand - reserved, item.GetProperty("available").GetInt32());
    }

    protected static Guid VariantId(JsonElement item) => item.GetProperty("variantId").GetGuid();

    private async Task<List<JsonElement>> ReadItemsAsync(string path)
    {
        var result = await GetAsync(path, Token);
        Assert.Equal(HttpStatusCode.OK, result.Status);
        return [.. result.Data.GetProperty("items").EnumerateArray()];
    }

    protected object Variant(Guid? id, string sku, string size, decimal price = 100) =>
        new { id, sku, price, attributes = new[] { new { attributeId = _sizeId, value = size } } };

    private static string NewName() => $"I{Guid.NewGuid():N}".ToUpperInvariant();
}
