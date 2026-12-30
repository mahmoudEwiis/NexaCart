using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace NexaCart.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Messages stay in English whatever the server's culture is; the frontend translates the error codes.
        ValidatorOptions.Global.LanguageManager.Enabled = false;
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        return services;
    }
}
