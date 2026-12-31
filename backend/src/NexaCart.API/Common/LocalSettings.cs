using Microsoft.Extensions.Configuration.Json;

namespace NexaCart.API.Common;

public static class LocalSettings
{
    private const string FileName = "appsettings.Local.json";

    /// <summary>
    /// Reads the keys of a developer from a file that stays out of the repository. User secrets, environment variables
    /// and the command line still come later, so they win.
    /// </summary>
    public static void AddLocalSettings(this WebApplicationBuilder builder)
    {
        if (!builder.Environment.IsDevelopment())
        {
            return;
        }

        var sources = builder.Configuration.Sources;
        var before = sources.OfType<JsonConfigurationSource>()
            .Last(source => source.Path == $"appsettings.{builder.Environment.EnvironmentName}.json");
        sources.Insert(sources.IndexOf(before) + 1, new JsonConfigurationSource { Path = FileName, Optional = true });
    }
}
