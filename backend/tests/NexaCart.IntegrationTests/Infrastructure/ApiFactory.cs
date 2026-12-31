using FluentValidation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexaCart.Infrastructure.Email;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<ApiFactory>
{
    public const string Name = "API";
}

/// <summary>
/// Runs the real API, with <see cref="ProbeController"/> added to it, against a SQL Server database that is
/// rebuilt from the migrations on every run.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // CI points this at its own server. The database is dropped on every run.
    public static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("NEXACART_TEST_CONNECTION")
        ?? @"Server=.\SQLEXPRESS;Database=NexaCartDb_Tests;Trusted_Connection=True;TrustServerCertificate=True";

    private readonly DirectoryInfo _uploads = Directory.CreateTempSubdirectory("nexacart-tests-");

    public SentEmails Emails { get; } = new();

    public async ValueTask InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(ConnectionString).Options;
        await using var db = new ApplicationDbContext(options);

        var database = db.Database.GetDbConnection().Database;
        if (!database.EndsWith("_Tests", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Refusing to drop '{database}': its name must end with _Tests.");
        }

        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        _uploads.Delete(recursive: true);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
        builder.UseSetting("Jwt:Key", "integration-tests-only-signing-key-0123456789");
        // Every test shares one address, so only the rate limit tests use a real limit.
        builder.UseSetting("RateLimiting:CredentialsPerMinute", "100000");
        builder.UseSetting("RateLimiting:SessionPerMinute", "100000");
        builder.UseSetting("RateLimiting:CouponsPerMinute", "100000");
        // Development has these in its appsettings; one test runs as production.
        builder.UseSetting("Email:WebBaseUrl", "http://localhost:4300");
        builder.UseSetting("Email:PickupDirectory", "unused");
        builder.UseSetting("Email:LinkCooldownSeconds", "0");
        // The tests send the emails of notifications themselves.
        builder.UseSetting("Email:CheckSeconds", "3600");
        builder.UseSetting("Images:Directory", _uploads.FullName);
        // Whatever a developer has in appsettings.Local.json.
        builder.UseSetting("Payments:Provider", "Fake");
        builder.UseSetting("SuperAdmin:Email", "");
        // The tests decide themselves when to look for unpaid orders.
        builder.UseSetting("Payments:CheckSeconds", "3600");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IEmailSender>(Emails);
            services.AddControllers().AddApplicationPart(typeof(ProbeController).Assembly);
            services.AddScoped<IValidator<ProbeRequest>, ProbeRequestValidator>();
        });
    }
}
