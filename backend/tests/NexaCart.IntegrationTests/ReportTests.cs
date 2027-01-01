using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Common;
using NexaCart.Application.Insights;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>
/// Reports and their files. The store has orders of other tests, so these move theirs to days long ago. A piece costs
/// 100, the delivery 60.
/// </summary>
[Collection(ApiTestGroup.Name)]
public sealed class ReportTests(ApiFactory factory) : PaymentTestBase(factory)
{
    private const string Reports = "/api/v1/admin/reports";

    [Fact]
    public async Task Sales_are_those_of_the_dashboard()
    {
        var order = await StartAsync();
        await SendAsync(Paid(order));
        await RefundAsync(order.PaymentId, 60);

        var report = await ReadAsync("sales");
        var dashboard = (await GetAsync("/api/v1/admin/dashboard", Token)).Data;

        Assert.Equal(dashboard.GetProperty("from").GetString(), report.GetProperty("from").GetString());
        Assert.Equal(dashboard.GetProperty("to").GetString(), report.GetProperty("to").GetString());
        var totals = report.GetProperty("totals");
        Assert.Equal(JsonValueKind.Null, totals[0].ValueKind);
        Assert.Equal(dashboard.GetProperty("orders").GetProperty("placed").GetInt32(), totals[1].GetInt32());
        var sales = dashboard.GetProperty("sales");
        Assert.Equal(sales.GetProperty("paid").GetDecimal(), totals[2].GetDecimal());
        Assert.Equal(sales.GetProperty("refunded").GetDecimal(), totals[3].GetDecimal());
        Assert.Equal(sales.GetProperty("revenue").GetDecimal(), totals[4].GetDecimal());
    }

    [Fact]
    public async Task Every_report_tells_the_same_story()
    {
        var day = new DateOnly(2020, 3, 5);
        var paid = await StartAsync();
        await SendAsync(Paid(paid));
        await RefundAsync(paid.PaymentId, 60);
        // Waits for its payment, so nothing is sold yet.
        var waiting = await StartAsync();
        var cancelled = await StartAsync();
        await MoveAsync(cancelled.OrderId, "Cancelled");
        // The last one is on the next day.
        await MoveToAsync(EgyptTime.StartOf(day), paid.OrderId);
        await MoveToAsync(EgyptTime.StartOf(day.AddDays(1)).AddMinutes(-1), waiting.OrderId);
        await MoveToAsync(EgyptTime.StartOf(day.AddDays(1)), cancelled.OrderId);
        await WithDatabaseAsync(db => db.Orders.Where(order => order.Id == paid.OrderId).ExecuteUpdateAsync(
            set => set.SetProperty(order => order.CouponCode, "OLD").SetProperty(order => order.DiscountTotal, 10)
                .SetProperty(order => order.GrandTotal, 150),
            Cancellation));

        var sales = await ReadAsync("sales", day, day);
        Assert.Equal("""[["2020-03-05",2,160.00,60.00,100.00]]""", Rows(sales));

        var orders = Assert.Single((await ReadAsync("orders", day, day)).GetProperty("rows").GetProperty("items")
            .EnumerateArray(), row => row[2].GetString() == "Confirmed");
        Assert.Equal("Online", orders[3].GetString());
        // The products, the discount, the delivery and the total. Then the tax, and what was paid and refunded.
        Assert.Equal([100, 10, 60, 150], orders.EnumerateArray().Skip(5).Take(4).Select(cell => cell.GetDecimal()));
        Assert.Equal([160, 60], orders.EnumerateArray().Skip(10).Select(cell => cell.GetDecimal()));
        Assert.Equal(3, Count(await ReadAsync("orders", day, day.AddDays(1))));

        var product = Assert.Single(
            (await ReadAsync("products", day, day)).GetProperty("rows").GetProperty("items").EnumerateArray());
        Assert.Equal([1, 0, 100], product.EnumerateArray().Skip(1).Select(cell => cell.GetDecimal()));

        var customers = await ReadAsync("customers", day, day);
        Assert.Equal(2, Count(customers));
        Assert.Equal("[null,null,2,0,160.00,60.00,100.00]", customers.GetProperty("totals").GetRawText());

        Assert.Equal("""[["OLD",1,10.00,150.00]]""", Rows(await ReadAsync("coupons", day, day)));
    }

    [Fact]
    public async Task Returned_pieces_and_their_money_are_taken_off()
    {
        var day = new DateOnly(2020, 4, 5);
        var order = await StartAsync();
        await SendAsync(Paid(order));
        await MoveToAsync(EgyptTime.StartOf(day), order.OrderId);
        await WithDatabaseAsync(async db =>
        {
            await db.Orders.Where(row => row.Id == order.OrderId).SelectMany(row => row.Items).ExecuteUpdateAsync(
                set => set.SetProperty(item => item.Quantity, 3).SetProperty(item => item.DiscountAmount, 10),
                Cancellation);
            var itemId = await db.Orders.Where(row => row.Id == order.OrderId)
                .SelectMany(row => row.Items).Select(item => item.Id).SingleAsync(Cancellation);
            var returned = Domain.Returns.ReturnRequest.Open(
                order.OrderId,
                Domain.Returns.ReturnReason.Damaged,
                null,
                [new Domain.Returns.ReturnItem { OrderItemId = itemId, Quantity = 1 }]);
            returned.Approve(null);
            returned.Receive(new Dictionary<Guid, int>());
            db.ReturnRequests.Add(returned);
            await db.SaveChangesAsync(Cancellation);
        });

        // 290 for three, less 96.67 for the one that came back.
        var totals = (await ReadAsync("products", day, day)).GetProperty("totals").EnumerateArray();
        Assert.Equal([2, 1, 193.33m], totals.Skip(1).Select(cell => cell.GetDecimal()));
    }

    [Fact]
    public async Task Sales_are_compared_with_the_days_before()
    {
        var day = new DateOnly(2020, 6, 10);
        var (now, before, cancelled) = (await StartAsync(), await StartAsync(), await StartAsync());
        foreach (var order in new[] { now, before })
        {
            await SendAsync(Paid(order));
            await RefundAsync(order.PaymentId, 20);
        }

        await RefundAsync(now.PaymentId, 40);
        await MoveToAsync(EgyptTime.StartOf(day), now.OrderId, cancelled.OrderId);
        await MoveToAsync(EgyptTime.StartOf(day.AddDays(-1)), before.OrderId);
        await WithDatabaseAsync(db => db.Orders.Where(order => order.Id == cancelled.OrderId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(order => order.Status, Domain.Orders.OrderStatus.Cancelled), Cancellation));

        // Two days, and the last of the two before them.
        var report = await ReadAsync("sales", day, day.AddDays(1));
        var sales = report.GetProperty("sales");

        Assert.Equal(
            """{"from":"2020-06-10","to":"2020-06-11","revenue":100.00,"refunded":60.00,"refundedOrders":1,"orders":2,"averageOrder":160.00}""",
            sales.GetProperty("current").GetRawText());
        Assert.Equal(
            """{"from":"2020-06-08","to":"2020-06-09","revenue":140.00,"refunded":20.00,"refundedOrders":1,"orders":1,"averageOrder":160.00}""",
            sales.GetProperty("previous").GetRawText());
        // The chart goes from the oldest day to the newest, the table the other way.
        Assert.Equal(
            ["2020-06-10", "2020-06-11"],
            sales.GetProperty("days").EnumerateArray().Select(row => row.GetProperty("day").GetString()));
        Assert.Equal("""["2020-06-11","2020-06-10"]""", report.GetProperty("keys").GetRawText());

        var empty = (await ReadAsync("sales", day.AddDays(5), day.AddDays(5))).GetProperty("sales");
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("current").GetProperty("averageOrder").ValueKind);
        Assert.Equal(JsonValueKind.Null, (await ReadAsync("orders", day, day)).GetProperty("sales").ValueKind);
    }

    [Fact]
    public async Task Rows_say_what_they_are_about()
    {
        var day = new DateOnly(2020, 7, 5);
        var order = await StartAsync();
        await SendAsync(Paid(order));
        await MoveToAsync(EgyptTime.StartOf(day), order.OrderId);
        Guid userId = default, productId = default;
        await WithDatabaseAsync(async db =>
        {
            var orders = db.Orders.Where(row => row.Id == order.OrderId);
            userId = await orders.Select(row => row.UserId).SingleAsync(Cancellation);
            productId = await orders.SelectMany(row => row.Items)
                .Join(db.ProductVariants, item => item.ProductVariantId, variant => variant.Id, (_, v) => v.ProductId)
                .SingleAsync(Cancellation);
            // A coupon that the store no longer has.
            await orders.ExecuteUpdateAsync(set => set.SetProperty(row => row.CouponCode, "GONE"), Cancellation);
        });

        Assert.Equal([$"{order.OrderId}"], await KeysAsync("orders"));
        Assert.Equal([$"{productId}"], await KeysAsync("products"));
        Assert.Equal([$"{userId}"], await KeysAsync("customers"));
        Assert.Equal([null], await KeysAsync("coupons"));

        async Task<IEnumerable<string?>> KeysAsync(string type) =>
            (await ReadAsync(type, day, day)).GetProperty("keys").EnumerateArray().Select(key => key.GetString());
    }

    [Fact]
    public async Task Inventory_is_as_it_is_now()
    {
        var product = await AddPublishedAsync("S");
        await ReceiveAsync(product.VariantIds[0], 5);

        var file = await ExportAsync("inventory");
        var sheet = file.Workbook.Worksheets.Single();
        var sku = "";
        await WithDatabaseAsync(async db => sku = await db.ProductVariants
            .Where(variant => variant.Id == product.VariantIds[0])
            .Select(variant => variant.Sku).SingleAsync(Cancellation));
        var row = sheet.RowsUsed().Single(used => used.Cell(3).GetString() == sku);

        Assert.Equal([5, 0, 5, 100, 500], row.Cells(4, 8).Select(cell => cell.GetDouble()));
        Assert.Equal($"inventory-{EgyptTime.DayOf(DateTimeOffset.UtcNow):yyyy-MM-dd}.xlsx", file.Name);
        var report = await ReadAsync("inventory");
        Assert.Equal(JsonValueKind.Null, report.GetProperty("from").ValueKind);
        Assert.Equal(JsonValueKind.Null, report.GetProperty("totals")[6].ValueKind);
    }

    [Fact]
    public async Task File_has_all_rows_and_is_recorded()
    {
        var day = new DateOnly(2020, 5, 5);
        var orders = new[] { await StartAsync(), await StartAsync(), await StartAsync() };
        await MoveToAsync(EgyptTime.StartOf(day), [.. orders.Select(order => order.OrderId)]);
        const string formula = "=HYPERLINK(\"http://example.com\")";
        await WithDatabaseAsync(db => db.Users
            .Where(user => db.Orders.Any(order => order.Id == orders[0].OrderId && order.UserId == user.Id))
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.FullName, formula), Cancellation));

        var page = await ReadAsync("customers", day, day, "&page=2&pageSize=2");
        Assert.Equal(1, page.GetProperty("rows").GetProperty("items").GetArrayLength());
        Assert.Equal(3, Count(page));
        Assert.Equal(3, page.GetProperty("totals")[2].GetInt32());

        // The page doesn't matter for the file.
        var file = await ExportAsync("customers", $"?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}&page=2&language=ar");
        var sheet = file.Workbook.Worksheets.Single();
        Assert.True(sheet.RightToLeft);
        Assert.Equal("العميل", sheet.Cell(1, 1).GetString());
        Assert.Equal(5, sheet.LastRowUsed()!.RowNumber());
        Assert.Equal("الإجمالي", sheet.Cell(5, 1).GetString());
        Assert.Equal(3, sheet.Cell(5, 3).GetDouble());
        // What customers write never runs in Excel.
        var name = sheet.Column(1).CellsUsed().Single(cell => cell.GetString() == formula);
        Assert.False(name.HasFormula);
        Assert.Equal(XLDataType.Text, name.DataType);
        Assert.Equal("customers-2020-05-05.xlsx", file.Name);

        var sales = (await ExportAsync("sales", $"?from={day:yyyy-MM-dd}&to={day.AddDays(1):yyyy-MM-dd}")).Workbook
            .Worksheets.Single();
        // The newest day comes first.
        Assert.Equal(day.ToDateTime(TimeOnly.MinValue), sales.Cell(3, 1).GetDateTime());
        Assert.Equal("Total", sales.Cell(4, 1).GetString());

        await WithDatabaseAsync(async db =>
        {
            var record = await db.AuditLogs
                .Where(log => log.Action == "report.exported" && log.EntityId == "Customers")
                .OrderByDescending(log => log.Id)
                .FirstAsync(Cancellation);
            Assert.NotNull(record.UserId);
            Assert.Contains("2020-05-05", record.Details, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData(Roles.StoreManager, "sales orders products customers coupons inventory")]
    [InlineData(Roles.OrderManager, "sales orders customers coupons")]
    [InlineData(Roles.ProductManager, "products")]
    [InlineData(Roles.InventoryManager, "inventory")]
    public async Task Employees_get_only_their_reports(string role, string expected)
    {
        var token = (await SignInAsAsync(role)).AccessToken;

        foreach (var type in Enum.GetNames<ReportType>().Select(name => name.ToLowerInvariant()))
        {
            var status = expected.Split(' ').Contains(type) ? HttpStatusCode.OK : HttpStatusCode.Forbidden;
            Assert.Equal(status, (await GetAsync($"{Reports}/{type}", token)).Status);
            using var file = await DownloadAsync(type, "", token);
            Assert.Equal(status, file.StatusCode);
        }
    }

    [Theory]
    [InlineData("sales?from=2026-01-01", HttpStatusCode.BadRequest)]
    [InlineData("sales?to=2026-01-01", HttpStatusCode.BadRequest)]
    [InlineData("sales?from=2026-01-02&to=2026-01-01", HttpStatusCode.BadRequest)]
    [InlineData("sales?from=2024-01-01&to=2025-01-01", HttpStatusCode.BadRequest)]
    [InlineData("sales?from=2024-01-01&to=2024-12-31", HttpStatusCode.OK)]
    [InlineData("sales?from=0001-01-01&to=0001-01-02", HttpStatusCode.BadRequest)]
    [InlineData("sales?language=fr", HttpStatusCode.BadRequest)]
    [InlineData("sales?pageSize=1001", HttpStatusCode.BadRequest)]
    [InlineData("99", HttpStatusCode.BadRequest)]
    [InlineData("nothing", HttpStatusCode.BadRequest)]
    public async Task Requests_are_checked(string address, HttpStatusCode expected) =>
        Assert.Equal(expected, (await GetAsync($"{Reports}/{address}", Token)).Status);

    [Fact]
    public async Task Customers_have_no_reports()
    {
        var customer = await SignInNewUserAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync($"{Reports}/sales", customer.AccessToken)).Status);
    }

    private async Task<JsonElement> ReadAsync(
        string type, DateOnly? from = null, DateOnly? to = null, string more = "")
    {
        var days = from is null ? "" : $"?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}{more}";
        var read = await GetAsync($"{Reports}/{type}{days}", Token);
        Assert.Equal(HttpStatusCode.OK, read.Status);
        return read.Data;
    }

    private async Task<(string Name, XLWorkbook Workbook)> ExportAsync(string type, string query = "")
    {
        using var response = await DownloadAsync(type, query, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ReportFile.ContentType, response.Content.Headers.ContentType!.MediaType);
        await using var content = await response.Content.ReadAsStreamAsync(Cancellation);
        return (response.Content.Headers.ContentDisposition!.FileName!, new XLWorkbook(content));
    }

    private async Task<HttpResponseMessage> DownloadAsync(string type, string query, string token)
    {
        using var client = CreateClient(Factory);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.GetAsync($"{Reports}/{type}/excel{query}", Cancellation);
    }

    /// <summary>Moves orders and their money to another time.</summary>
    private Task MoveToAsync(DateTimeOffset time, params Guid[] orderIds) => WithDatabaseAsync(async db =>
    {
        await db.Orders.Where(order => orderIds.Contains(order.Id))
            .ExecuteUpdateAsync(set => set.SetProperty(order => order.CreatedAt, time), Cancellation);
        var payments = db.Payments.Where(payment => orderIds.Contains(payment.OrderId));
        await payments.Where(payment => payment.PaidAt != null)
            .ExecuteUpdateAsync(set => set.SetProperty(payment => payment.PaidAt, time), Cancellation);
        await db.Refunds.Where(refund => payments.Any(payment => payment.Id == refund.PaymentId))
            .ExecuteUpdateAsync(set => set.SetProperty(refund => refund.CreatedAt, time), Cancellation);
    });

    private static string Rows(JsonElement report) => report.GetProperty("rows").GetProperty("items").GetRawText();

    private static int Count(JsonElement report) =>
        report.GetProperty("rows").GetProperty("totalCount").GetInt32();
}
