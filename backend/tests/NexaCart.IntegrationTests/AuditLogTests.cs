using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class AuditLogTests(ApiFactory factory) : AuthTestBase(factory)
{
    private const string NewPassword = "N3w-password";

    [Fact]
    public async Task Changing_the_password_is_recorded_without_the_password()
    {
        var user = await SignInNewUserAsync();
        var userId = UserId(user);

        await ChangePasswordAsync(user, Password);

        var entry = Assert.Single(await GetEntriesAsync($"entityName=User&entityId={userId}"));
        Assert.Equal("password.changed", entry.GetProperty("action").GetString());
        Assert.Equal(userId, entry.GetProperty("userId").GetGuid());
        Assert.Equal("Sara Ali", entry.GetProperty("userName").GetString());
        Assert.Equal("Sara Ali", entry.GetProperty("accountName").GetString());
        Assert.DoesNotContain(NewPassword, entry.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Failed_change_is_not_recorded()
    {
        var user = await SignInNewUserAsync();

        await ChangePasswordAsync(user, "Wrong-passw0rd");

        Assert.Empty(await GetEntriesAsync($"entityName=User&entityId={UserId(user)}"));
    }

    [Fact]
    public async Task Creating_the_super_admin_is_recorded_as_done_by_the_system()
    {
        await WithDatabaseAsync(db => db.UserRoles
            .Where(userRole => db.Roles.Any(role => role.Id == userRole.RoleId && role.Name == Roles.SuperAdmin))
            .ExecuteDeleteAsync(Cancellation));
        var email = NewEmail();
        await using var app = Factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("SuperAdmin:Email", email);
            builder.UseSetting("SuperAdmin:Password", Password);
        });
        var userId = UserId(await LoginAsync(email, app: app));

        var entry = Assert.Single(await GetEntriesAsync($"action=employee.created&entityId={userId}"));

        Assert.Equal(JsonValueKind.Null, entry.GetProperty("userId").ValueKind);
        Assert.Equal(Roles.SuperAdmin, entry.GetProperty("details").GetProperty("roles")[0].GetString());
    }

    [Fact]
    public async Task Pages_are_newest_first_and_do_not_overlap()
    {
        var user = await SignInNewUserAsync();
        var userId = UserId(user);
        await ChangePasswordAsync(user, Password);
        await ChangePasswordAsync(user, NewPassword, "An0ther-one");
        await ChangePasswordAsync(user, "An0ther-one", "Th1rd-password");
        var admin = await SignInAsAsync(Roles.SuperAdmin);

        var first = await GetAsync($"/api/v1/admin/audit-logs?userId={userId}&pageSize=2", admin.AccessToken);
        var second = await GetAsync($"/api/v1/admin/audit-logs?userId={userId}&pageSize=2&page=2", admin.AccessToken);

        Assert.Equal(3, first.Data.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, first.Data.GetProperty("totalPages").GetInt32());
        long[] ids = [.. ReadIds(first), .. ReadIds(second)];
        Assert.Equal(3, ids.Length);
        Assert.Equal(ids.OrderDescending(), ids);
    }

    [Fact]
    public async Task Dates_limit_the_records()
    {
        var user = await SignInNewUserAsync();
        await ChangePasswordAsync(user, Password);
        var filter = $"userId={UserId(user)}";
        var (past, future) = (Format(DateTimeOffset.UtcNow.AddHours(-1)), Format(DateTimeOffset.UtcNow.AddHours(1)));

        Assert.Single(await GetEntriesAsync($"{filter}&fromDate={past}&toDate={future}"));
        Assert.Empty(await GetEntriesAsync($"{filter}&fromDate={future}"));
        Assert.Empty(await GetEntriesAsync($"{filter}&toDate={past}"));
    }

    [Theory]
    [InlineData("page=0", "page")]
    [InlineData("pageSize=101", "pageSize")]
    [InlineData("fromDate=2027-01-02T00:00:00Z&toDate=2027-01-01T00:00:00Z", "toDate")]
    public async Task Invalid_filters_are_rejected(string filter, string field)
    {
        var admin = await SignInAsAsync(Roles.SuperAdmin);

        var result = await GetAsync($"/api/v1/admin/audit-logs?{filter}", admin.AccessToken);

        Assert.Equal(HttpStatusCode.BadRequest, result.Status);
        var error = Assert.Single(result.Body.GetProperty("errors").EnumerateArray());
        Assert.Equal(field, error.GetProperty("field").GetString());
    }

    private static string Format(DateTimeOffset value) => Uri.EscapeDataString($"{value:O}");

    private static IEnumerable<long> ReadIds(AuthResult page) =>
        page.Data.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetInt64());

    private Task<AuthResult> ChangePasswordAsync(
        AuthResult login, string currentPassword, string newPassword = NewPassword) =>
        SendAsync(HttpMethod.Post, "change-password", login.AccessToken, new { currentPassword, newPassword });

    private async Task<IReadOnlyList<JsonElement>> GetEntriesAsync(string filter)
    {
        var admin = await SignInAsAsync(Roles.SuperAdmin);
        var result = await GetAsync($"/api/v1/admin/audit-logs?{filter}", admin.AccessToken);
        Assert.Equal(HttpStatusCode.OK, result.Status);
        return [.. result.Data.GetProperty("items").EnumerateArray()];
    }
}
