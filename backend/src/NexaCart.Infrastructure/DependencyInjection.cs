using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NexaCart.Application.Auditing;
using NexaCart.Application.Auth;
using NexaCart.Application.Carts;
using NexaCart.Application.Catalog;
using NexaCart.Application.Coupons;
using NexaCart.Application.Customers;
using NexaCart.Application.Employees;
using NexaCart.Application.Insights;
using NexaCart.Application.Inventory;
using NexaCart.Application.Notifications;
using NexaCart.Application.Orders;
using NexaCart.Application.Payments;
using NexaCart.Application.Returns;
using NexaCart.Application.Reviews;
using NexaCart.Application.Settings;
using NexaCart.Application.Shipping;
using NexaCart.Application.Users;
using NexaCart.Application.Wishlists;
using NexaCart.Infrastructure.Auditing;
using NexaCart.Infrastructure.Carts;
using NexaCart.Infrastructure.Catalog;
using NexaCart.Infrastructure.Coupons;
using NexaCart.Infrastructure.Customers;
using NexaCart.Infrastructure.Email;
using NexaCart.Infrastructure.Employees;
using NexaCart.Infrastructure.Identity;
using NexaCart.Infrastructure.Images;
using NexaCart.Infrastructure.Insights;
using NexaCart.Infrastructure.Inventory;
using NexaCart.Infrastructure.Notifications;
using NexaCart.Infrastructure.Orders;
using NexaCart.Infrastructure.Payments;
using NexaCart.Infrastructure.Persistence;
using NexaCart.Infrastructure.Persistence.Interceptors;
using NexaCart.Infrastructure.Returns;
using NexaCart.Infrastructure.Reviews;
using NexaCart.Infrastructure.Settings;
using NexaCart.Infrastructure.Shipping;
using NexaCart.Infrastructure.Wishlists;

namespace NexaCart.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<AuditInterceptor>();

        services.AddDbContext<ApplicationDbContext>((provider, options) => options
            .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())
            .AddInterceptors(provider.GetRequiredService<AuditInterceptor>()));

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                // The user name is the email, so let the email rules decide which characters are allowed.
                options.User.AllowedUserNameCharacters = "";
                // The same rules as UserRules.ValidNewPassword, which explains them to the user.
                options.Password.RequiredLength = UserRules.PasswordMinLength;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Tokens.PasswordResetTokenProvider = PasswordResetTokenProvider.ProviderName;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<PasswordResetTokenProvider>(PasswordResetTokenProvider.ProviderName);

        // They sign the links in emails. Containers lose their files with every release, so there they need a folder.
        if (configuration["DataProtection:Directory"] is { Length: > 0 } keys)
        {
            services.AddDataProtection().SetApplicationName("NexaCart");
            services.AddOptions<KeyManagementOptions>().Configure<IHostEnvironment, ILoggerFactory>(
                (options, environment, logs) => options.XmlRepository = new FileSystemXmlRepository(
                    new DirectoryInfo(Path.GetFullPath(keys, environment.ContentRootPath)), logs));
        }

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.ConfigureOptions<ConfigureJwtBearerOptions>();

        services.AddSingleton<AccessTokenIssuer>();
        services.AddScoped<SessionService>();
        services.AddScoped<UserCreator>();
        services.AddScoped<PermissionService>();
        services.AddScoped<IPermissionService>(provider => provider.GetRequiredService<PermissionService>());
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<IAuditLogReader, AuditLog>();
        services.AddScoped<ISessionService>(provider => provider.GetRequiredService<SessionService>());
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IAddressService, AddressService>();
        services.AddScoped<IShippingService, ShippingService>();
        services.AddScoped<IStoreSettingsService, StoreSettingsService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IBrandService, BrandService>();
        services.AddScoped<IProductAttributeService, ProductAttributeService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<StoreProducts>();
        services.AddScoped<IStoreProductService, StoreProductService>();
        services.AddScoped<IProductImageService, ProductImageService>();
        services.AddScoped<StockLedger>();
        services.AddScoped<IOrderStock, OrderStock>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<CouponLedger>();
        services.AddScoped<ICouponService, CouponService>();
        services.AddScoped<OrderEffects>();
        services.AddScoped<OrderReader>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IOrderAdminService, OrderAdminService>();
        services.AddScoped<AccountStatus>();
        services.AddScoped<ICustomerAdminService, CustomerAdminService>();
        services.AddScoped<SalesReader>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<Managers>();
        services.AddScoped<IEmployeeService, EmployeeService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<IWishlistService, WishlistService>();

        services.AddOptions<PaymentOptions>()
            .Bind(configuration.GetSection(PaymentOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate<IEnumerable<IPaymentGateway>>(
                (options, gateways) => string.IsNullOrEmpty(options.Provider)
                    || gateways.Any(gateway => gateway.Name == options.Provider),
                "Payments:Provider isn't the name of a payment gateway.")
            .Validate<IHostEnvironment>(
                (options, environment) => options.Provider != FakePaymentGateway.GatewayName
                    || environment.IsDevelopment(),
                "The fake payment gateway gives everything away, so it only works in development.")
            .Validate<IOptions<PaymobOptions>>(
                (options, paymob) => options.Provider != PaymobGateway.GatewayName || paymob.Value.IsComplete,
                "Payments:Paymob needs the API key, the secret key, the public key, the HMAC secret and the integration "
                    + "ids of the account. The README shows where they go.")
            .ValidateOnStart();
        services.AddOptions<PaymobOptions>().Bind(configuration.GetSection(PaymobOptions.SectionName));
        // Less than RefundService waits before it asks again.
        services.AddHttpClient(PaymobGateway.GatewayName, client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddSingleton<IPaymentGateway, FakePaymentGateway>();
        services.AddSingleton<IPaymentGateway, PaymobGateway>();
        services.AddSingleton<PaymentGateways>();
        services.AddSingleton<PaymentLinks>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IPaymentWebhooks, PaymentWebhooks>();
        services.AddScoped<IFakePayments, FakePayments>();
        services.AddScoped<IPaymentDeadlines, PaymentDeadlines>();
        services.AddScoped<RefundService>();
        services.AddScoped<IRefundService>(provider => provider.GetRequiredService<RefundService>());
        services.AddHostedService<PaymentWatcher>();
        services.AddScoped<ReturnPolicy>();
        services.AddScoped<ReturnReader>();
        services.AddScoped<IReturnService, ReturnService>();
        services.AddScoped<IReturnAdminService, ReturnAdminService>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<IReviewAdminService, ReviewAdminService>();

        services.AddOptions<ImageOptions>()
            .Bind(configuration.GetSection(ImageOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<ImageStore>();

        services.Configure<SuperAdminOptions>(configuration.GetSection(SuperAdminOptions.SectionName));
        services.AddHostedService<SuperAdminSeeder>();

        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddMemoryCache();
        services.AddSingleton<EmailQueue>();
        services.AddSingleton<AccountEmails>();
        services.AddSingleton<IEmailSender>(provider =>
            string.IsNullOrEmpty(provider.GetRequiredService<IOptions<EmailOptions>>().Value.Smtp.Host)
                ? ActivatorUtilities.CreateInstance<FileEmailSender>(provider)
                : ActivatorUtilities.CreateInstance<SmtpEmailSender>(provider));
        services.AddHostedService<EmailDispatcher>();
        services.AddSingleton<OrderEmails>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<INotificationEmails, NotificationEmails>();
        services.AddHostedService<NotificationEmailWatcher>();

        services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>("database");

        return services;
    }

    /// <summary>Creates the database when there is none, and runs the migrations that it doesn't have yet.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database;
        // One that changes many rows can take longer than the usual half a minute.
        database.SetCommandTimeout(TimeSpan.FromMinutes(10));
        await database.MigrateAsync();
    }
}
