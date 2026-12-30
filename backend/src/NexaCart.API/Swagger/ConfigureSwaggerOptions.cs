using Asp.Versioning.ApiExplorer;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using NexaCart.Application.Common.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace NexaCart.API.Swagger;

/// <summary>Creates one Swagger document for each API version.</summary>
public sealed class ConfigureSwaggerOptions(IApiVersionDescriptionProvider provider)
    : IConfigureOptions<SwaggerGenOptions>
{
    public void Configure(SwaggerGenOptions options)
    {
        foreach (var description in provider.ApiVersionDescriptions)
        {
            options.SwaggerDoc(description.GroupName, new OpenApiInfo
            {
                Title = "NexaCart API",
                Version = description.ApiVersion.ToString(),
                Description = "Storefront and store management for NexaCart."
            });
        }

        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Paste the accessToken returned by the login endpoint."
        });
        options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });

        // The controllers are in this assembly; the requests and responses are in the application layer.
        foreach (var assembly in new[] { typeof(ConfigureSwaggerOptions).Assembly, typeof(ApiResponse).Assembly })
        {
            options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, $"{assembly.GetName().Name}.xml"));
        }
    }
}
