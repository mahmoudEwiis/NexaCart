using System.Text.Json.Serialization;
using Asp.Versioning;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using NexaCart.API.Authorization;
using NexaCart.API.Common;
using NexaCart.API.Middleware;
using NexaCart.API.RateLimiting;
using NexaCart.API.Swagger;
using NexaCart.Application.Common.Interfaces;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace NexaCart.API;

public static class DependencyInjection
{
    public static IServiceCollection AddApi(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = ApiProblemDetails.Customize);
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services
            .AddControllers(options =>
            {
                options.Filters.Add<ValidationFilter>();
                // FluentValidation owns "required" rules, so the two don't report the same field twice.
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
            })
            .AddJsonOptions(options =>
            {
                // Keep .NET type names out of the error returned for malformed JSON.
                options.AllowInputFormatterExceptionMessages = false;
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            })
            .ConfigureApiBehaviorOptions(options =>
                options.InvalidModelStateResponseFactory = ThrowValidationException);

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddAuthorization();
        services.AddScoped<IAuthorizationHandler, PermissionHandler>();
        services.AddApiRateLimiting();
        services.AddWebFiles();

        services.AddRouting(options => options.LowercaseUrls = true);

        services
            .AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.ReportApiVersions = true;
                options.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            });

        services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();
        services.AddSwaggerGen();

        return services;
    }

    /// <summary>Sends model binding errors through the same path as FluentValidation errors.</summary>
    private static IActionResult ThrowValidationException(ActionContext context) =>
        throw new ValidationException(context.ModelState.SelectMany(entry =>
            entry.Value!.Errors.Select(error => new ValidationFailure(entry.Key, error.ErrorMessage))));
}
