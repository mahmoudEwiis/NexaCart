using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>The accounts for visitors: scripts/demo-accounts.sql adds them, and the README has their password.</summary>
[Collection(ApiTestGroup.Name)]
public sealed partial class DemoAccountsTests(ApiFactory factory) : AuthTestBase(factory)
{
    [Fact]
    public async Task Everybody_can_sign_in_with_what_the_readme_says()
    {
        var root = FindRoot();
        var readme = await File.ReadAllTextAsync(Path.Combine(root, "README.md"), Cancellation);
        var password = PasswordPattern().Match(readme).Groups[1].Value;
        var script = await File.ReadAllTextAsync(Path.Combine(root, "scripts", "demo-accounts.sql"), Cancellation);
        await RunAsync();

        var admin = await SignInAsync("admin", "SuperAdmin");
        Assert.Equal(HttpStatusCode.OK, (await GetAsync("/api/v1/admin/audit-logs", admin.AccessToken)).Status);
        var manager = await SignInAsync("manager", "StoreManager");
        await SignInAsync("products", "ProductManager");
        await SignInAsync("orders", "OrderManager");
        await SignInAsync("stock", "InventoryManager");
        var customer = await SignInAsync("customer", "Customer");
        Assert.Equal(1, (await GetAsync("/api/v1/addresses", customer.AccessToken)).Data.GetArrayLength());
        AssertError(
            await GetAsync("/api/v1/admin/audit-logs", manager.AccessToken), HttpStatusCode.Forbidden, "forbidden");

        // A visitor changes the password, and the script brings it back.
        var changed = await SendAsync(
            HttpMethod.Post,
            "change-password",
            customer.AccessToken,
            new { currentPassword = password, newPassword = Password });
        Assert.Equal(HttpStatusCode.NoContent, changed.Status);
        await RunAsync();
        await SignInAsync("customer", "Customer");

        Task RunAsync() => WithDatabaseAsync(db => db.Database.ExecuteSqlRawAsync(script, Cancellation));

        async Task<AuthResult> SignInAsync(string name, string role)
        {
            var email = $"{name}@nexacart.example";
            Assert.Contains($"| `{email}` |", readme, StringComparison.Ordinal);
            var login = await LoginAsync(email, password);
            Assert.Equal(HttpStatusCode.OK, login.Status);
            Assert.Equal(
                [role],
                login.Data.GetProperty("user").GetProperty("roles").EnumerateArray().Select(item => item.GetString()));
            return login;
        }
    }

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "scripts", "demo-accounts.sql")))
        {
            folder = folder.Parent ?? throw new DirectoryNotFoundException("The tests don't run in the repository.");
        }

        return folder.FullName;
    }

    [GeneratedRegex("all have the password `([^`]+)`")]
    private static partial Regex PasswordPattern();
}
