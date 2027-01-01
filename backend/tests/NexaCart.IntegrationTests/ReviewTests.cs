using System.Net;
using System.Text.Json;
using NexaCart.Application.Reviews;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>Customers review what they received, and employees decide what is in the store.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class ReviewTests(ApiFactory factory) : PaymentTestBase(factory)
{
    private const string StoreProducts = "/api/v1/products";
    private const string AdminReviews = "/api/v1/admin/reviews";

    [Fact]
    public async Task Review_is_in_the_store_after_the_approval()
    {
        var product = await AddInStockAsync();
        var customer = await BuyAsync(product);
        var before = await MineAsync(customer, product);
        Assert.True(before.GetProperty("canReview").GetBoolean());
        Assert.Equal(JsonValueKind.Null, before.GetProperty("review").ValueKind);

        var written = await WriteAsync(customer, product, 4, " Soft and light ");
        Assert.Equal(HttpStatusCode.Created, written.Status);
        Assert.Equal("Pending", written.Data.GetProperty("review").GetProperty("status").GetString());
        Assert.Empty(await PublicAsync(product));
        await AssertRatingAsync(product, null, 0);

        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(product, "approve")).Status);
        var shown = Assert.Single(await PublicAsync(product));
        Assert.Equal(("Sara", 4, "Soft and light"), (
            shown.GetProperty("authorName").GetString(),
            shown.GetProperty("rating").GetInt32(),
            shown.GetProperty("comment").GetString()));
        await AssertRatingAsync(product, 4, 1);

        // Hidden again, with a reason that only the customer reads.
        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(product, "reject", " Names a person ")).Status);
        Assert.Empty(await PublicAsync(product));
        await AssertRatingAsync(product, null, 0);
        var mine = (await MineAsync(customer, product)).GetProperty("review");
        Assert.Equal(("Rejected", "Names a person"), (
            mine.GetProperty("status").GetString(), mine.GetProperty("answer").GetString()));
    }

    [Fact]
    public async Task Only_who_received_the_product_can_review_it()
    {
        var product = await AddInStockAsync();
        var customer = await NewCustomerAsync();
        AssertError(await WriteAsync(customer, product, 5), HttpStatusCode.UnprocessableEntity, "product_not_received");

        await AddToCartAsync(customer, product.VariantIds[0]);
        var orderId = Id((await PlaceAsync(customer, 160)).Data);
        await MoveAsync(orderId, "Confirmed", "Processing", "Shipped");
        Assert.False((await MineAsync(customer, product)).GetProperty("canReview").GetBoolean());
        AssertError(await WriteAsync(customer, product, 5), HttpStatusCode.UnprocessableEntity, "product_not_received");

        await MoveAsync(orderId, "Delivered");
        Assert.Equal(HttpStatusCode.Created, (await WriteAsync(customer, product, 5)).Status);

        var other = await AddInStockAsync();
        AssertError(await WriteAsync(customer, other, 5), HttpStatusCode.UnprocessableEntity, "product_not_received");
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await SendToAsync(HttpMethod.Post, Reviews(product), null, new { rating = 5 })).Status);
    }

    [Fact]
    public async Task Requests_at_the_same_moment_write_one_review()
    {
        var product = await AddInStockAsync();
        var customer = await BuyAsync(product);

        var results = await Task.WhenAll(Enumerable.Range(1, 5).Select(rating => WriteAsync(customer, product, rating)));

        Assert.Single(results, result => result.Status == HttpStatusCode.Created);
        Assert.All(
            results.Where(result => result.Status != HttpStatusCode.Created),
            result => AssertError(result, HttpStatusCode.Conflict, "review_exists"));
    }

    [Fact]
    public async Task Customers_change_and_delete_their_own_review()
    {
        var product = await AddInStockAsync();
        var customer = await BuyAsync(product);
        AssertError(await EditAsync(customer, product, 3, null), HttpStatusCode.NotFound, "review_not_found");
        await WriteAsync(customer, product, 2, "Too big");
        var read = await FindAsync(product);
        await DecideAsync(product, "approve");

        // Saving the same again leaves it in the store.
        Assert.Equal(HttpStatusCode.OK, (await EditAsync(customer, product, 2, "Too big")).Status);
        Assert.Single(await PublicAsync(product));

        Assert.Equal(HttpStatusCode.OK, (await EditAsync(customer, product, 5, "I was wrong")).Status);
        Assert.Empty(await PublicAsync(product));
        // The employee read other words.
        AssertError(
            await DecideAsync(product, "approve", version: read.GetProperty("version").GetString()),
            HttpStatusCode.Conflict,
            "review_changed");

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await SendToAsync(HttpMethod.Delete, $"{Reviews(product)}/mine", customer.Token)).Status);
        Assert.Equal(JsonValueKind.Null, (await MineAsync(customer, product)).GetProperty("review").ValueKind);
        Assert.Equal(HttpStatusCode.Created, (await WriteAsync(customer, product, 5)).Status);
    }

    [Fact]
    public async Task Products_are_filtered_by_their_average()
    {
        var good = await AddInStockAsync();
        var poor = await AddInStockAsync();
        var unrated = await AddInStockAsync();
        // 4.5 and 2 stars on average.
        foreach (var (product, rating) in new[] { (good, 5), (good, 4), (poor, 2) })
        {
            await WriteAsync(await BuyAsync(product), product, rating);
            await DecideAsync(product, "approve");
        }

        await AssertRatingAsync(good, 4.5, 2);
        await AssertRatingAsync(poor, 2, 1);
        Assert.True(await IsListedAsync(good, 4));
        Assert.False(await IsListedAsync(good, 5));
        Assert.True(await IsListedAsync(poor, 2));
        Assert.False(await IsListedAsync(poor, 3));
        Assert.False(await IsListedAsync(unrated, 1));
        Assert.Equal(HttpStatusCode.BadRequest, (await GetAsync($"{StoreProducts}?minRating=6", null)).Status);
    }

    [Fact]
    public async Task Employees_find_reviews_and_need_the_permission()
    {
        var product = await AddInStockAsync();
        var customer = await BuyAsync(product);
        await WriteAsync(customer, product, 3);

        var found = await FindAsync(product);
        Assert.Equal(("Sara Ali", product.Id), (
            found.GetProperty("customerName").GetString(), Id(found.GetProperty("product"))));
        Assert.Equal(JsonValueKind.Null, found.GetProperty("product").GetProperty("image").ValueKind);
        var order = (await GetAsync($"{AdminOrders}/{found.GetProperty("orderId").GetGuid()}", Token)).Data;
        Assert.Equal("Delivered", order.GetProperty("order").GetProperty("status").GetString());
        foreach (var (filter, count) in new[]
        {
            ("status=Pending", 1), ("status=Approved", 0), ("rating=3", 1), ("rating=4", 0)
        })
        {
            var page = await GetAsync($"{AdminReviews}?search={product.Name}&{filter}", Token);
            Assert.Equal(count, page.Data.GetProperty("totalCount").GetInt32());
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync(AdminReviews, customer.Token)).Status);
        var orderManager = (await SignInAsAsync(Roles.OrderManager)).AccessToken;
        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync(AdminReviews, orderManager)).Status);
    }

    [Fact]
    public async Task Many_reviews_are_decided_at_once()
    {
        var product = await AddInStockAsync();
        var customers = new List<Customer>();
        foreach (var rating in new[] { 5, 4, 3 })
        {
            var customer = await BuyAsync(product);
            await WriteAsync(customer, product, rating, $"Stars: {rating}");
            customers.Add(customer);
        }

        // The newest comes first.
        var read = await ListAsync(product);
        Assert.Equal([3, 4, 5], read.Select(review => review.GetProperty("rating").GetInt32()));
        await AssertCountsAsync(product, 3, 0, 0);
        // The employee read other words, and one review doesn't exist.
        await EditAsync(customers[0], product, 1, "I was wrong");

        var approved = await SendToAsync(HttpMethod.Post, $"{AdminReviews}/approve", Token, new
        {
            reviews = read.Select(Read).Append(Read(read[0]) with { Id = Guid.NewGuid() })
        });
        Assert.Equal(HttpStatusCode.OK, approved.Status);
        Assert.Equal((2, 2), (
            approved.Data.GetProperty("changed").GetInt32(), approved.Data.GetProperty("skipped").GetInt32()));
        await AssertCountsAsync(product, 1, 2, 0);
        await AssertRatingAsync(product, 3.5, 2);

        var rejected = await SendToAsync(HttpMethod.Post, $"{AdminReviews}/reject", Token, new
        {
            reviews = (await ListAsync(product)).Select(Read),
            answer = " Not about the product "
        });
        Assert.Equal(3, rejected.Data.GetProperty("changed").GetInt32());
        await AssertCountsAsync(product, 0, 0, 3);
        Assert.Equal(
            "Not about the product",
            (await MineAsync(customers[1], product)).GetProperty("review").GetProperty("answer").GetString());

        var counts = (await GetAsync($"{AdminReviews}/counts?search={product.Name}&rating=4", Token)).Data;
        Assert.Equal(1, counts.GetProperty("rejected").GetInt32());
    }

    [Fact]
    public async Task Deciding_many_needs_the_permission_and_a_sensible_list()
    {
        var one = new { id = Guid.NewGuid(), version = "AAAAAAAAB9E=" };
        object[] bodies =
        [
            new { },
            new { reviews = Array.Empty<object>() },
            new { reviews = new object?[] { null } },
            new { reviews = new[] { one, one } },
            new { reviews = new[] { new { one.id } } },
            new { reviews = Enumerable.Range(0, 101).Select(_ => new { id = Guid.NewGuid(), one.version }) }
        ];
        var orderManager = (await SignInAsAsync(Roles.OrderManager)).AccessToken;
        foreach (var decision in new[] { "approve", "reject" })
        {
            foreach (var body in bodies)
            {
                Assert.Equal(
                    HttpStatusCode.BadRequest,
                    (await SendToAsync(HttpMethod.Post, $"{AdminReviews}/{decision}", Token, body)).Status);
            }

            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await SendToAsync(
                    HttpMethod.Post, $"{AdminReviews}/{decision}", orderManager, new { reviews = new[] { one } })).Status);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await GetAsync($"{AdminReviews}/counts?rating=6", Token)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync($"{AdminReviews}/counts", orderManager)).Status);
    }

    [Fact]
    public async Task Review_has_to_make_sense()
    {
        var product = await AddInStockAsync();
        var customer = await BuyAsync(product);
        object[] bodies =
            [new { rating = 0 }, new { rating = 6 }, new { comment = "Good" }, new { rating = 5, comment = new string('a', 1001) }];
        foreach (var body in bodies)
        {
            Assert.Equal(
                HttpStatusCode.BadRequest,
                (await SendToAsync(HttpMethod.Post, Reviews(product), customer.Token, body)).Status);
        }

        AssertError(
            await GetAsync($"{StoreProducts}/{Guid.NewGuid()}/reviews", null), HttpStatusCode.NotFound, "product_not_found");
    }

    private static string Reviews(AddedProduct product) => $"{StoreProducts}/{product.Id}/reviews";

    private async Task<AddedProduct> AddInStockAsync()
    {
        var product = await AddPublishedAsync("S");
        await ReceiveAsync(product.VariantIds[0], 10);
        return product;
    }

    private async Task<Customer> BuyAsync(AddedProduct product)
    {
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, product.VariantIds[0]);
        var placed = (await PlaceAsync(customer, 160)).Data;
        await MoveAsync(Id(placed), "Confirmed", "Processing", "Shipped", "Delivered");
        return customer;
    }

    private Task<AuthResult> WriteAsync(Customer customer, AddedProduct product, int rating, string? comment = null) =>
        SendToAsync(HttpMethod.Post, Reviews(product), customer.Token, new { rating, comment });

    private Task<AuthResult> EditAsync(Customer customer, AddedProduct product, int rating, string? comment) =>
        SendToAsync(HttpMethod.Put, $"{Reviews(product)}/mine", customer.Token, new { rating, comment });

    private async Task<JsonElement> MineAsync(Customer customer, AddedProduct product) =>
        (await GetAsync($"{Reviews(product)}/mine", customer.Token)).Data;

    private async Task<List<JsonElement>> PublicAsync(AddedProduct product) =>
        [.. (await GetAsync(Reviews(product), null)).Data.GetProperty("items").EnumerateArray()];

    /// <summary>The newest review of the product, as an employee sees it.</summary>
    private async Task<JsonElement> FindAsync(AddedProduct product) =>
        (await GetAsync($"{AdminReviews}?search={product.Name}", Token)).Data.GetProperty("items")[0];

    private async Task<List<JsonElement>> ListAsync(AddedProduct product) =>
        [.. (await GetAsync($"{AdminReviews}?search={product.Name}", Token)).Data.GetProperty("items").EnumerateArray()];

    private static ReadReview Read(JsonElement review) =>
        new(Id(review), review.GetProperty("version").GetBytesFromBase64());

    private async Task AssertCountsAsync(AddedProduct product, int pending, int approved, int rejected)
    {
        var counts = (await GetAsync($"{AdminReviews}/counts?search={product.Name}", Token)).Data;
        Assert.Equal((pending, approved, rejected), (
            counts.GetProperty("pending").GetInt32(),
            counts.GetProperty("approved").GetInt32(),
            counts.GetProperty("rejected").GetInt32()));
    }

    private async Task<AuthResult> DecideAsync(
        AddedProduct product, string decision, string? answer = null, string? version = null)
    {
        var review = await FindAsync(product);
        return await SendToAsync(
            HttpMethod.Post,
            $"{AdminReviews}/{Id(review)}/{decision}",
            Token,
            new { answer, version = version ?? review.GetProperty("version").GetString() });
    }

    private async Task<bool> IsListedAsync(AddedProduct product, int minRating) =>
        (await GetAsync($"{StoreProducts}?search={product.Name}&minRating={minRating}", null)).Data
            .GetProperty("totalCount").GetInt32() == 1;

    /// <summary>In the list and on the page of the product.</summary>
    private async Task AssertRatingAsync(AddedProduct product, double? rating, int count)
    {
        var listed = (await GetAsync($"{StoreProducts}?search={product.Name}", null)).Data.GetProperty("items")[0];
        var details = (await GetAsync($"{StoreProducts}/{product.Id}", null)).Data;
        var ofEmployees = (await GetAsync($"{Products}/{product.Id}", Token)).Data;
        foreach (var shown in new[] { listed, details, ofEmployees })
        {
            var average = shown.GetProperty("rating");
            Assert.Equal(rating, average.ValueKind == JsonValueKind.Null ? null : average.GetDouble());
            Assert.Equal(count, shown.GetProperty("reviewCount").GetInt32());
        }
    }
}
