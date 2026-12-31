using NexaCart.API;
using NexaCart.API.Common;
using NexaCart.API.Middleware;
using NexaCart.Application;
using NexaCart.Infrastructure;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.AddLocalSettings();

builder.Services.AddSerilog(config => config.ReadFrom.Configuration(builder.Configuration));

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddApi();

var app = builder.Build();

// "dotnet NexaCart.API.dll migrate" changes the database to what this release needs, and stops.
if (args is ["migrate"])
{
    await app.Services.MigrateDatabaseAsync();
    return;
}

// For a hosting where nobody can run that command.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStart"))
{
    await app.Services.MigrateDatabaseAsync();
}

app.UseSecurityHeaders();
app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        foreach (var description in app.DescribeApiVersions())
        {
            options.SwaggerEndpoint(
                $"/swagger/{description.GroupName}/swagger.json", description.GroupName.ToUpperInvariant());
        }
    });
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseUploadedImages();
app.UseWebFiles();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// Endpoints need a signed-in user unless they opt out with [AllowAnonymous].
app.MapControllers().RequireAuthorization();
app.MapHealthChecks("/health");

await app.RunAsync();
