using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexaCart.Infrastructure.Identity;
using NexaCart.Infrastructure.Persistence;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class DatabaseTests(ApiFactory factory)
{
    private const string Password = "Passw0rd!";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_is_ok_when_the_database_is_reachable()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health", UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(Cancellation));
    }

    [Fact]
    public async Task Health_fails_when_the_database_is_missing()
    {
        var connection = new SqlConnectionStringBuilder(ApiFactory.ConnectionString)
        {
            InitialCatalog = "NexaCartDb_Missing"
        };
        await using var broken = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:DefaultConnection", connection.ConnectionString));
        using var client = broken.CreateClient();

        using var response = await client.GetAsync(new Uri("/health", UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Migrations_match_the_model()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync(Cancellation));
    }

    [Fact]
    public async Task Saving_a_user_hashes_the_password_and_sets_the_timestamps()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = NewUser();
        var before = DateTimeOffset.UtcNow;

        var created = await users.CreateAsync(user, Password);

        Assert.True(created.Succeeded);
        Assert.True(user.IsActive);
        Assert.NotNull(user.PasswordHash);
        Assert.NotEqual(Password, user.PasswordHash);
        Assert.InRange(user.CreatedAt, before, DateTimeOffset.UtcNow);
        Assert.Null(user.UpdatedAt);

        user.FullName = "Renamed";
        await users.UpdateAsync(user);

        Assert.NotNull(user.UpdatedAt);
    }

    [Fact]
    public async Task Database_rejects_a_duplicate_email()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var first = NewUser();
        var second = NewUser();
        // Skips UserManager, like two sign-ups that both passed its check.
        first.NormalizedEmail = second.NormalizedEmail = first.Email!.ToUpperInvariant();
        db.Users.AddRange(first, second);

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Cancellation));

        Assert.Contains("EmailIndex", error.InnerException!.Message, StringComparison.Ordinal);
    }

    private static ApplicationUser NewUser()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        return new ApplicationUser { FullName = "Test User", Email = email, UserName = email };
    }
}
