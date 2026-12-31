using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>There is one store for all tests, so every test starts from its first settings and leaves them behind.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class SettingsTests(ApiFactory factory) : AuthTestBase(factory), IAsyncLifetime
{
    private const string Settings = "/api/v1/admin/settings";
    private const string Rates = "/api/v1/admin/shipping-rates";
    private const string Shipping = "/api/v1/shipping";

    private string _token = null!;

    public async ValueTask InitializeAsync()
    {
        await ResetAsync();
        _token = (await SignInAsAsync(Roles.SuperAdmin)).AccessToken;
    }

    public async ValueTask DisposeAsync() => await ResetAsync();

    [Fact]
    public async Task New_store_has_settings_but_delivers_nowhere()
    {
        var settings = (await GetAsync(Settings, _token)).Data;
        Assert.Equal(14, settings.GetProperty("taxRate").GetDecimal());
        Assert.Equal(JsonValueKind.Null, settings.GetProperty("freeShippingThreshold").ValueKind);
        Assert.Equal(30, settings.GetProperty("paymentWindowMinutes").GetInt32());
        Assert.Equal(14, settings.GetProperty("returnWindowDays").GetInt32());

        var rates = (await GetAsync(Rates, _token)).Data;
        Assert.Equal(27, rates.GetArrayLength());
        Assert.All(rates.EnumerateArray(), rate => Assert.Equal(JsonValueKind.Null, rate.GetProperty("price").ValueKind));
        Assert.Equal(0, (await GetAsync(Shipping, null)).Data.GetProperty("rates").GetArrayLength());
    }

    [Fact]
    public async Task Saved_settings_are_returned_and_recorded_once()
    {
        var before = await CountAuditAsync("settings.changed");
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var saved = await SaveSettingsAsync(12.5m, 1500.5m, 45, 30);
            Assert.Equal(HttpStatusCode.OK, saved.Status);
        }

        var settings = (await GetAsync(Settings, _token)).Data;
        Assert.Equal(12.5m, settings.GetProperty("taxRate").GetDecimal());
        Assert.Equal(1500.5m, settings.GetProperty("freeShippingThreshold").GetDecimal());
        Assert.Equal(45, settings.GetProperty("paymentWindowMinutes").GetInt32());
        Assert.Equal(30, settings.GetProperty("returnWindowDays").GetInt32());
        Assert.Equal(1500.5m, (await GetAsync(Shipping, null)).Data.GetProperty("freeShippingThreshold").GetDecimal());

        // Saving the same again isn't a change.
        Assert.Equal(before + 1, await CountAuditAsync("settings.changed"));
        var details = (await GetAsync("/api/v1/admin/audit-logs?action=settings.changed", _token))
            .Data.GetProperty("items")[0].GetProperty("details");
        Assert.Equal(14, details.GetProperty("before").GetProperty("taxRate").GetDecimal());
        Assert.Equal(12.5m, details.GetProperty("after").GetProperty("taxRate").GetDecimal());
    }

    [Theory]
    [InlineData(-1, 100, 30, 14, "taxRate", "tax_rate")]
    [InlineData(100.5, 100, 30, 14, "taxRate", "tax_rate")]
    [InlineData(14.123, 100, 30, 14, "taxRate", "tax_rate")]
    [InlineData(14, 0, 30, 14, "freeShippingThreshold", "price")]
    [InlineData(14, 100, 4, 14, "paymentWindowMinutes", "payment_window")]
    [InlineData(14, 100, 30, 366, "returnWindowDays", "return_window")]
    public async Task Invalid_settings_are_rejected(
        double tax, double threshold, int payment, int returns, string field, string code)
    {
        var result = await SaveSettingsAsync((decimal)tax, (decimal)threshold, payment, returns);

        AssertFieldError(result, field, code);
    }

    [Fact]
    public async Task Settings_can_not_be_left_out()
    {
        var result = await SendToAsync(HttpMethod.Put, Settings, _token, new { taxRate = 5 });

        Assert.Equal(HttpStatusCode.BadRequest, result.Status);
        Assert.Equal(14, (await GetAsync(Settings, _token)).Data.GetProperty("taxRate").GetDecimal());
    }

    [Fact]
    public async Task Prices_can_be_set_changed_and_removed()
    {
        var recorded = await CountAuditAsync("shipping-rates.changed");
        await SaveRatesAsync((1, 50), (2, 0), (3, 75.25m));
        Assert.Equal([(1, 50), (2, 0), (3, 75.25m)], await DeliveredAsync());

        // Those that aren't mentioned stay.
        await SaveRatesAsync((1, 60), (3, null), (4, null));
        Assert.Equal([(1, 60), (2, 0)], await DeliveredAsync());

        await SaveRatesAsync((1, 60));
        Assert.Equal(recorded + 2, await CountAuditAsync("shipping-rates.changed"));
    }

    [Fact]
    public async Task One_wrong_price_changes_nothing()
    {
        AssertFieldError(await TrySaveRatesAsync((1, 50), (2, -1)), "rates[1].price", "shipping_price");
        AssertFieldError(await TrySaveRatesAsync((1, 50), (2, 10_001)), "rates[1].price", "shipping_price");
        AssertFieldError(await TrySaveRatesAsync((1, 50), (1, 60)), "rates", "duplicate");
        AssertError(
            await TrySaveRatesAsync((1, 50), (99, 60)), HttpStatusCode.UnprocessableEntity, "governorate_not_found");

        Assert.Empty(await DeliveredAsync());
    }

    [Fact]
    public async Task Employees_can_set_the_same_price_at_the_same_moment()
    {
        var results = await Task.WhenAll(Enumerable.Range(1, 8).Select(price => TrySaveRatesAsync((1, price), (2, price))));

        Assert.All(results, result => Assert.Equal(HttpStatusCode.OK, result.Status));
        var delivered = await DeliveredAsync();
        Assert.Equal(2, delivered.Count);
        Assert.Equal(delivered[0].Price, delivered[1].Price);
    }

    [Fact]
    public async Task Other_employees_can_not_open_the_settings()
    {
        var other = (await SignInAsAsync(Roles.ProductManager)).AccessToken;

        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync(Settings, other)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync(Rates, other)).Status);
    }

    private Task ResetAsync() => WithDatabaseAsync(async db =>
    {
        await db.ShippingRates.ExecuteDeleteAsync(Cancellation);
        await db.StoreSettings.ExecuteUpdateAsync(set => set
            .SetProperty(settings => settings.TaxRate, 14)
            .SetProperty(settings => settings.FreeShippingThreshold, (decimal?)null)
            .SetProperty(settings => settings.PaymentWindowMinutes, 30)
            .SetProperty(settings => settings.ReturnWindowDays, 14), Cancellation);
    });

    private Task<AuthResult> SaveSettingsAsync(decimal taxRate, decimal? threshold, int payment, int returns) =>
        SendToAsync(HttpMethod.Put, Settings, _token, new
        {
            taxRate,
            freeShippingThreshold = threshold,
            paymentWindowMinutes = payment,
            returnWindowDays = returns
        });

    private Task<AuthResult> TrySaveRatesAsync(params (int GovernorateId, decimal? Price)[] rates) =>
        SendToAsync(HttpMethod.Put, Rates, _token, new
        {
            rates = rates.Select(rate => new { governorateId = rate.GovernorateId, price = rate.Price })
        });

    private async Task SaveRatesAsync(params (int GovernorateId, decimal? Price)[] rates)
    {
        var result = await TrySaveRatesAsync(rates);
        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal(27, result.Data.GetArrayLength());
    }

    private async Task<List<(int GovernorateId, decimal Price)>> DeliveredAsync() =>
    [
        .. (await GetAsync(Shipping, accessToken: null)).Data.GetProperty("rates").EnumerateArray().Select(rate => (
            rate.GetProperty("governorate").GetProperty("id").GetInt32(), rate.GetProperty("price").GetDecimal()))
    ];

    private async Task<int> CountAuditAsync(string action) =>
        (await GetAsync($"/api/v1/admin/audit-logs?action={action}", _token)).Data.GetProperty("totalCount").GetInt32();

    private static void AssertFieldError(AuthResult result, string field, string code)
    {
        Assert.Equal(HttpStatusCode.BadRequest, result.Status);
        var error = Assert.Single(result.Body.GetProperty("errors").EnumerateArray());
        Assert.Equal(field, error.GetProperty("field").GetString());
        Assert.Equal(code, error.GetProperty("code").GetString());
    }
}
