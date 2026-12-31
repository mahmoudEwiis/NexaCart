using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexaCart.API.Authorization;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class AuthorizationTests(ApiFactory factory) : AuthTestBase(factory)
{
    private const string AuditLogs = "/api/v1/admin/audit-logs";

    [Fact]
    public void Every_admin_endpoint_needs_a_known_permission()
    {
        var endpoints = Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.Contains("/admin/", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(endpoints);
        Assert.All(endpoints, endpoint =>
        {
            var required = endpoint.Metadata.GetOrderedMetadata<HasPermissionAttribute>();
            Assert.NotEmpty(required);
            Assert.All(required, attribute =>
            {
                Assert.NotEmpty(attribute.Permissions);
                Assert.All(attribute.Permissions, permission => Assert.Contains(permission, Permissions.All));
            });
        });
    }

    [Fact]
    public async Task Anonymous_gets_401() =>
        AssertError(await GetAsync(AuditLogs, accessToken: null), HttpStatusCode.Unauthorized, "unauthorized");

    [Fact]
    public async Task Customer_has_no_permissions_and_gets_403()
    {
        var login = await SignInNewUserAsync();

        Assert.Empty(ReadPermissions(login));
        AssertError(await GetAsync(AuditLogs, login.AccessToken), HttpStatusCode.Forbidden, "forbidden");
    }

    [Theory]
    [InlineData(Roles.StoreManager, Permissions.SettingsManage, Permissions.UsersManage)]
    [InlineData(Roles.ProductManager, Permissions.ProductsCreate, Permissions.OrdersRead)]
    [InlineData(Roles.OrderManager, Permissions.OrdersUpdateStatus, Permissions.PaymentsRefund)]
    [InlineData(Roles.InventoryManager, Permissions.InventoryAdjust, Permissions.ProductsUpdate)]
    public async Task Employee_has_only_the_permissions_of_the_role(string role, string granted, string denied)
    {
        var login = await SignInAsAsync(role);

        var permissions = ReadPermissions(login);
        Assert.Contains(granted, permissions);
        Assert.DoesNotContain(denied, permissions);
        Assert.All(permissions, permission => Assert.Contains(permission, Permissions.All));
        AssertError(await GetAsync(AuditLogs, login.AccessToken), HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Several_roles_add_up()
    {
        var login = await SignInAsAsync(Roles.ProductManager, Roles.InventoryManager);

        var permissions = ReadPermissions(login);
        Assert.Contains(Permissions.ProductsCreate, permissions);
        Assert.Contains(Permissions.InventoryAdjust, permissions);
        Assert.Equal(permissions.Distinct(), permissions);
    }

    [Fact]
    public async Task Super_admin_can_do_everything()
    {
        var login = await SignInAsAsync(Roles.SuperAdmin);

        Assert.Equal(Permissions.All, ReadPermissions(login));
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(AuditLogs, login.AccessToken)).Status);
    }

    [Fact]
    public async Task Removing_the_role_works_before_the_access_token_expires()
    {
        var login = await SignInAsAsync(Roles.SuperAdmin);
        var userId = UserId(login);

        await WithDatabaseAsync(db => db.UserRoles
            .Where(userRole => userRole.UserId == userId)
            .ExecuteDeleteAsync(Cancellation));

        AssertError(await GetAsync(AuditLogs, login.AccessToken), HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Disabling_the_employee_works_before_the_access_token_expires()
    {
        var login = await SignInAsAsync(Roles.SuperAdmin);
        var userId = UserId(login);

        await WithDatabaseAsync(db => db.Users
            .Where(user => user.Id == userId)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.IsActive, false), Cancellation));

        AssertError(await GetAsync(AuditLogs, login.AccessToken), HttpStatusCode.Unauthorized, "session_ended");
    }

    [Fact]
    public async Task Logout_works_before_the_access_token_expires()
    {
        var login = await SignInAsAsync(Roles.SuperAdmin);

        await PostAsync("logout", cookie: login.RefreshToken);

        AssertError(await GetAsync(AuditLogs, login.AccessToken), HttpStatusCode.Unauthorized, "session_ended");
    }

    [Fact]
    public async Task Super_admin_is_created_once_from_the_configuration()
    {
        await RemoveSuperAdminsAsync();
        var (first, second) = (NewEmail(), NewEmail());

        await using var app = StartWithSuperAdmin(first);
        var login = await LoginAsync(first, app: app);

        Assert.Equal(HttpStatusCode.OK, login.Status);
        Assert.Equal(Permissions.All, ReadPermissions(login));
        Assert.True(login.Data.GetProperty("user").GetProperty("emailConfirmed").GetBoolean());

        await using var restarted = StartWithSuperAdmin(second);
        AssertError(
            await LoginAsync(second, app: restarted), HttpStatusCode.Unauthorized, "invalid_credentials");
    }

    [Fact]
    public async Task Existing_customer_is_never_made_super_admin()
    {
        await RemoveSuperAdminsAsync();
        var email = NewEmail();
        await RegisterAsync(email);

        await using var app = StartWithSuperAdmin(email);

        Assert.Empty(ReadPermissions(await LoginAsync(email, app: app)));
    }

    private WebApplicationFactory<Program> StartWithSuperAdmin(string email) => Factory.WithWebHostBuilder(builder =>
    {
        builder.UseSetting("SuperAdmin:Email", email);
        builder.UseSetting("SuperAdmin:Password", Password);
    });

    private Task RemoveSuperAdminsAsync() => WithDatabaseAsync(db => db.UserRoles
        .Where(userRole => db.Roles.Any(role => role.Id == userRole.RoleId && role.Name == Roles.SuperAdmin))
        .ExecuteDeleteAsync(Cancellation));

    private static List<string> ReadPermissions(AuthResult login) =>
    [
        .. login.Data.GetProperty("user").GetProperty("permissions").EnumerateArray()
            .Select(permission => permission.GetString()!)
    ];
}
