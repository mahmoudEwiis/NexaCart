using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class EmployeeTests(ApiFactory factory) : AuthTestBase(factory), IAsyncLifetime
{
    private const string Users = "/api/v1/admin/users";
    private const string RolesPath = "/api/v1/admin/roles";
    private static readonly Guid SuperAdmin = new("9ebd2254-330a-4feb-baa1-9d99e009aede");
    private static readonly Guid StoreManager = new("74b3a7e2-9841-40ed-8433-ca7c58bf9dbd");
    private static readonly Guid ProductManager = new("b1299118-c45d-4203-8a39-04f7acc20a19");
    private static readonly Guid OrderManager = new("10736577-3ca9-4621-bd47-3af45d2f277a");
    private static readonly Guid CustomerRole = new("5d96cf66-eedd-423e-8a72-fa8f5411eb49");

    private AuthResult _admin = null!;

    private string Admin => _admin.AccessToken;

    public async ValueTask InitializeAsync() => _admin = await SignInAsAsync(Roles.SuperAdmin);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Invited_employee_chooses_a_password_and_can_only_do_what_the_role_allows()
    {
        var email = NewEmail();
        var invited = await InviteAsync(email, Admin, ProductManager);
        Assert.Equal(HttpStatusCode.Created, invited.Status);
        var employee = invited.Data.GetProperty("employee");
        Assert.True(employee.GetProperty("isInvited").GetBoolean());
        Assert.Equal(["ProductManager"], RoleNames(employee));
        AssertError(await LoginAsync(email), HttpStatusCode.Unauthorized, "invalid_credentials");

        var id = Id(employee);
        Assert.Equal(HttpStatusCode.NoContent, (await SendInvitationAsync(id)).Status);
        var emails = await Factory.Emails.WaitForAsync(email, 2, Cancellation);
        var (userId, token) = SentEmails.ReadLink(emails[0], "reset-password");
        Assert.Equal(id, userId);
        Assert.Equal(HttpStatusCode.NoContent, (await JoinAsync(userId, token)).Status);
        // The link of the second email stops working too.
        var (_, second) = SentEmails.ReadLink(emails[1], "reset-password");
        AssertError(await JoinAsync(userId, second), HttpStatusCode.UnprocessableEntity, "invalid_link");

        var login = await LoginAsync(email);
        Assert.Equal(HttpStatusCode.OK, login.Status);
        Assert.True(login.Data.GetProperty("user").GetProperty("emailConfirmed").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await GetAsync("/api/v1/admin/products", login.AccessToken)).Status);
        AssertError(await GetAsync(Users, login.AccessToken), HttpStatusCode.Forbidden, "forbidden");

        var details = (await GetAsync($"{Users}/{id}", Admin)).Data;
        Assert.False(details.GetProperty("employee").GetProperty("isInvited").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, details.GetProperty("employee").GetProperty("lastSeenAt").ValueKind);
        AssertError(
            await SendInvitationAsync(id), HttpStatusCode.UnprocessableEntity, "employee_already_joined");
    }

    [Fact]
    public async Task Invitation_has_to_make_sense()
    {
        var taken = NewEmail();
        await RegisterAsync(taken);
        AssertError(await InviteAsync(taken, Admin, OrderManager), HttpStatusCode.Conflict, "email_taken");
        AssertError(
            await InviteAsync(NewEmail(), Admin, Guid.NewGuid()), HttpStatusCode.UnprocessableEntity, "unknown_role");
        AssertError(
            await InviteAsync(NewEmail(), Admin, CustomerRole), HttpStatusCode.UnprocessableEntity, "unknown_role");
        Assert.Equal(HttpStatusCode.BadRequest, (await InviteAsync(NewEmail(), Admin)).Status);
    }

    [Fact]
    public async Task New_roles_work_before_the_access_token_expires()
    {
        var employee = await SignInAsAsync(Roles.ProductManager);
        var id = UserId(employee);

        var changed = await SetRolesAsync(id, Admin, OrderManager);

        Assert.Equal(HttpStatusCode.OK, changed.Status);
        Assert.Equal(["OrderManager"], RoleNames(changed.Data.GetProperty("employee")));
        AssertError(
            await GetAsync("/api/v1/admin/products", employee.AccessToken), HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal(HttpStatusCode.OK, (await GetAsync("/api/v1/admin/orders", employee.AccessToken)).Status);
        // Still a customer too.
        await WithDatabaseAsync(async db => Assert.True(await db.UserRoles.AnyAsync(
            userRole => userRole.UserId == id && userRole.RoleId == CustomerRole, Cancellation)));
        Assert.Equal(HttpStatusCode.BadRequest, (await SetRolesAsync(id, Admin)).Status);
    }

    [Fact]
    public async Task Roles_that_somebody_else_changed_stay_as_they_are()
    {
        var id = UserId(await SignInAsAsync(Roles.ProductManager));
        Task<AuthResult> ChangeAsync(Guid role, params Guid[] seen) => SendToAsync(
            HttpMethod.Put, $"{Users}/{id}/roles", Admin, new { roleIds = new[] { role }, seenRoleIds = seen });

        Assert.Equal(HttpStatusCode.OK, (await ChangeAsync(OrderManager, ProductManager)).Status);
        AssertError(
            await ChangeAsync(StoreManager, ProductManager), HttpStatusCode.Conflict, "employee_roles_changed");
        Assert.Equal(
            ["OrderManager"], RoleNames((await GetAsync($"{Users}/{id}", Admin)).Data.GetProperty("employee")));
    }

    [Fact]
    public async Task Deactivated_employee_is_out_at_once()
    {
        var employee = await SignInAsAsync(Roles.OrderManager);
        var id = UserId(employee);

        var changed = await ChangeStatusAsync(id, Admin, isActive: false, "Left the company");

        Assert.Equal(HttpStatusCode.OK, changed.Status);
        Assert.Equal(
            "Left the company", changed.Data.GetProperty("deactivation").GetProperty("reason").GetString());
        AssertError(
            await GetAsync("/api/v1/admin/orders", employee.AccessToken),
            HttpStatusCode.Unauthorized,
            "session_ended");
        Assert.Equal(HttpStatusCode.BadRequest, (await ChangeStatusAsync(id, Admin, isActive: false)).Status);
        Assert.Equal(HttpStatusCode.OK, (await ChangeStatusAsync(id, Admin, isActive: true)).Status);
    }

    [Fact]
    public async Task Nobody_manages_their_own_account()
    {
        var id = UserId(_admin);

        AssertError(await SetRolesAsync(id, Admin, OrderManager), HttpStatusCode.Forbidden, "own_account");
        AssertError(
            await ChangeStatusAsync(id, Admin, isActive: false, "Test"), HttpStatusCode.Forbidden, "own_account");
        Assert.False(CanManage((await GetAsync($"{Users}/{id}", Admin)).Data.GetProperty("employee")));
    }

    [Fact]
    public async Task Super_admins_cannot_remove_each_other_at_the_same_moment()
    {
        var other = await SignInAsAsync(Roles.SuperAdmin);

        var answers = await Task.WhenAll(
            SetRolesAsync(UserId(other), Admin, OrderManager),
            SetRolesAsync(UserId(_admin), other.AccessToken, OrderManager));

        Assert.Single(answers, answer => answer.Status == HttpStatusCode.OK);
        Assert.Single(answers, answer => answer.Status == HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Managers_cannot_give_or_take_more_than_they_have()
    {
        var role = await AddRoleAsync("users.manage", "roles.manage", "orders.read");
        var manager = await SignInWithRoleAsync(Id(role));
        var ordersOnly = Id(await AddRoleAsync("orders.read"));

        // Up to their own permissions they can.
        Assert.Equal(
            HttpStatusCode.Created, (await InviteAsync(NewEmail(), manager.AccessToken, ordersOnly)).Status);
        foreach (var beyond in new[] { SuperAdmin, StoreManager, OrderManager })
        {
            AssertBeyond(await InviteAsync(NewEmail(), manager.AccessToken, beyond));
        }

        var product = await SignInAsAsync(Roles.ProductManager);
        AssertBeyond(await SetRolesAsync(UserId(product), manager.AccessToken, ordersOnly));
        AssertBeyond(await ChangeStatusAsync(UserId(_admin), manager.AccessToken, isActive: false, "Test"));
        Assert.False(CanManage(
            (await GetAsync($"{Users}/{UserId(product)}", manager.AccessToken)).Data.GetProperty("employee")));
        // The list says the same.
        var email = NewEmail();
        await InviteAsync(email, Admin, ordersOnly);
        Assert.True(CanManage(await FindOneAsync(email, manager.AccessToken)));
        await SetRolesAsync(Id(await FindOneAsync(email, Admin)), Admin, ordersOnly, StoreManager);
        Assert.False(CanManage(await FindOneAsync(email, manager.AccessToken)));
        Assert.True(CanManage(await FindOneAsync(email, Admin)));

        AssertBeyond(await CreateRoleAsync(manager.AccessToken, NewName(), "settings.manage"));
        AssertBeyond(await UpdateRoleAsync(role, manager.AccessToken, "users.manage", "roles.manage", "products.read"));
        // Another role may have more, as long as that stays.
        var bigger = await AddRoleAsync("settings.manage");
        AssertBeyond(await UpdateRoleAsync(bigger, manager.AccessToken, "orders.read"));
        Assert.Equal(
            HttpStatusCode.OK,
            (await UpdateRoleAsync(bigger, manager.AccessToken, "settings.manage", "orders.read")).Status);
        AssertBeyond(await DeleteRoleAsync(Id(bigger), manager.AccessToken));
    }

    [Fact]
    public async Task Role_of_the_store_can_be_added_changed_and_deleted()
    {
        var role = await AddRoleAsync("orders.update-status");
        // Nobody can change orders without reading them, or work without opening the admin area.
        Assert.Equal(["dashboard.read", "orders.read", "orders.update-status"], PermissionsOf(role));
        Assert.False(role.GetProperty("isBuiltIn").GetBoolean());

        var name = role.GetProperty("name").GetString()!;
        AssertError(
            await CreateRoleAsync(Admin, $" {name.ToLowerInvariant()} "), HttpStatusCode.Conflict, "role_name_taken");
        AssertError(await CreateRoleAsync(Admin, "customer"), HttpStatusCode.Conflict, "role_name_taken");
        Assert.Equal(
            HttpStatusCode.BadRequest, (await CreateRoleAsync(Admin, NewName(), "orders.everything")).Status);

        var employee = await SignInWithRoleAsync(Id(role));
        Assert.Equal(HttpStatusCode.OK, (await GetAsync("/api/v1/admin/orders", employee.AccessToken)).Status);
        var changed = await UpdateRoleAsync(role, Admin, "reviews.manage");
        Assert.Equal(["dashboard.read", "reviews.manage"], PermissionsOf(changed.Data));
        Assert.Equal(1, changed.Data.GetProperty("employeeCount").GetInt32());
        AssertError(
            await GetAsync("/api/v1/admin/orders", employee.AccessToken), HttpStatusCode.Forbidden, "forbidden");
        AssertError(await UpdateRoleAsync(role, Admin), HttpStatusCode.Conflict, "role_changed");

        AssertError(await DeleteRoleAsync(Id(role), Admin), HttpStatusCode.Conflict, "role_in_use");
        await SetRolesAsync(UserId(employee), Admin, OrderManager);
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteRoleAsync(Id(role), Admin)).Status);
        AssertError(await GetAsync($"{RolesPath}/{Id(role)}", Admin), HttpStatusCode.NotFound, "role_not_found");
        await WithDatabaseAsync(async db => Assert.Equal(
            ["role.created", "role.changed", "role.deleted"],
            await db.AuditLogs
                .Where(entry => entry.EntityName == "Role" && entry.EntityId == $"{Id(role)}")
                .OrderBy(entry => entry.Id)
                .Select(entry => entry.Action)
                .ToListAsync(Cancellation)));
    }

    [Fact]
    public async Task Built_in_roles_keep_their_name_and_super_admins_their_permissions()
    {
        var roles = (await GetAsync(RolesPath, Admin)).Data.EnumerateArray().ToList();
        Assert.DoesNotContain(roles, role => Id(role) == CustomerRole);
        var superAdmin = roles.Single(role => Id(role) == SuperAdmin);
        Assert.Equal(Permissions.All, PermissionsOf(superAdmin));

        AssertError(await UpdateRoleAsync(superAdmin, Admin), HttpStatusCode.UnprocessableEntity, "role_built_in");
        AssertError(
            await DeleteRoleAsync(ProductManager, Admin), HttpStatusCode.UnprocessableEntity, "role_built_in");
        AssertError(
            await SendToAsync(
                HttpMethod.Put, $"{RolesPath}/{ProductManager}", Admin, new { name = "Other", permissions = Array.Empty<string>() }),
            HttpStatusCode.UnprocessableEntity,
            "role_built_in");
        AssertError(await GetAsync($"{RolesPath}/{CustomerRole}", Admin), HttpStatusCode.NotFound, "role_not_found");
    }

    [Fact]
    public async Task Employees_are_found_and_customers_are_not()
    {
        var email = NewEmail();
        await InviteAsync(email, Admin, OrderManager, ProductManager);

        foreach (var (filter, count) in new[]
            { ("", 1), ($"&roleId={OrderManager}", 1), ($"&roleId={StoreManager}", 0), ("&status=Invited", 1),
                ("&status=Active", 0), ("&status=Inactive", 0) })
        {
            var page = await GetAsync($"{Users}?search={email}{filter}", Admin);
            Assert.Equal(count, page.Data.GetProperty("totalCount").GetInt32());
        }

        var invited = await FindOneAsync(email, Admin);
        Assert.Equal(JsonValueKind.Null, invited.GetProperty("lastSeenAt").ValueKind);
        Assert.Equal((0, 1, 0), await CountAsync($"search={email}&roleId={OrderManager}"));
        Assert.Equal((0, 0, 0), await CountAsync($"search={email}&roleId={StoreManager}"));
        await ChangeStatusAsync(Id(invited), Admin, isActive: false, "Test");
        Assert.Equal((0, 0, 1), await CountAsync($"search={email}"));

        var customer = NewEmail();
        var registered = await RegisterAsync(customer);
        Assert.Equal(
            0, (await GetAsync($"{Users}?search={customer}", Admin)).Data.GetProperty("totalCount").GetInt32());
        AssertError(
            await GetAsync($"{Users}/{Id(registered.Data)}", Admin), HttpStatusCode.NotFound, "employee_not_found");
        AssertError(
            await SetRolesAsync(Id(registered.Data), Admin, OrderManager),
            HttpStatusCode.NotFound,
            "employee_not_found");
    }

    [Fact]
    public async Task Store_manager_sees_employees_but_changes_nothing()
    {
        var manager = (await SignInAsAsync(Roles.StoreManager)).AccessToken;

        var seen = await GetAsync(Users, manager);
        Assert.Equal(HttpStatusCode.OK, seen.Status);
        Assert.DoesNotContain(seen.Data.GetProperty("items").EnumerateArray(), CanManage);
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(RolesPath, manager)).Status);
        AssertError(await InviteAsync(NewEmail(), manager, OrderManager), HttpStatusCode.Forbidden, "forbidden");
        AssertError(await CreateRoleAsync(manager, NewName()), HttpStatusCode.Forbidden, "forbidden");
    }

    private static void AssertBeyond(AuthResult result) =>
        AssertError(result, HttpStatusCode.Forbidden, "beyond_own_permissions");

    private static bool CanManage(JsonElement employee) => employee.GetProperty("canManage").GetBoolean();

    private async Task<JsonElement> FindOneAsync(string email, string token) => Assert.Single(
        (await GetAsync($"{Users}?search={email}", token)).Data.GetProperty("items").EnumerateArray());

    private async Task<(int Active, int Invited, int Inactive)> CountAsync(string filter)
    {
        var counts = (await GetAsync($"{Users}/counts?{filter}", Admin)).Data;
        return (
            counts.GetProperty("active").GetInt32(),
            counts.GetProperty("invited").GetInt32(),
            counts.GetProperty("inactive").GetInt32());
    }

    private static string NewName() => $"Role {Guid.NewGuid():N}";

    private static List<string> RoleNames(JsonElement employee) =>
        [.. employee.GetProperty("roles").EnumerateArray().Select(role => role.GetProperty("name").GetString()!)];

    private static List<string> PermissionsOf(JsonElement role) =>
        [.. role.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()!)];

    private Task<AuthResult> InviteAsync(string email, string token, params Guid[] roleIds) => SendToAsync(
        HttpMethod.Post,
        Users,
        token,
        new { fullName = "Omar Adel", email, phoneNumber = "01212345678", language = "ar", roleIds });

    private Task<AuthResult> SendInvitationAsync(Guid id) =>
        SendToAsync(HttpMethod.Post, $"{Users}/{id}/invitation", Admin);

    private Task<AuthResult> JoinAsync(Guid userId, string token) =>
        PostAsync("reset-password", new { userId, token, newPassword = Password });

    private Task<AuthResult> SetRolesAsync(Guid id, string token, params Guid[] roleIds) =>
        SendToAsync(HttpMethod.Put, $"{Users}/{id}/roles", token, new { roleIds });

    private Task<AuthResult> ChangeStatusAsync(Guid id, string token, bool isActive, string? reason = null) =>
        SendToAsync(HttpMethod.Patch, $"{Users}/{id}/status", token, new { isActive, reason });

    private Task<AuthResult> CreateRoleAsync(string token, string name, params string[] permissions) =>
        SendToAsync(HttpMethod.Post, RolesPath, token, new { name, permissions });

    private async Task<JsonElement> AddRoleAsync(params string[] permissions)
    {
        var created = await CreateRoleAsync(Admin, NewName(), permissions);
        Assert.Equal(HttpStatusCode.Created, created.Status);
        return created.Data;
    }

    private Task<AuthResult> UpdateRoleAsync(JsonElement role, string token, params string[] permissions) =>
        SendToAsync(HttpMethod.Put, $"{RolesPath}/{Id(role)}", token, new
        {
            name = role.GetProperty("name").GetString(),
            permissions,
            version = role.GetProperty("version").GetString()
        });

    private Task<AuthResult> DeleteRoleAsync(Guid id, string token) =>
        SendToAsync(HttpMethod.Delete, $"{RolesPath}/{id}", token);

    private async Task<AuthResult> SignInWithRoleAsync(Guid roleId)
    {
        var login = await SignInAsAsync(Roles.ProductManager);
        Assert.Equal(HttpStatusCode.OK, (await SetRolesAsync(UserId(login), Admin, roleId)).Status);
        return login;
    }
}
