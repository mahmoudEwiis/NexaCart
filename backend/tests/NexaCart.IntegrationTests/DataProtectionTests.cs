using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class DataProtectionTests(ApiFactory factory)
{
    [Fact]
    public async Task Links_in_emails_still_work_after_a_new_release()
    {
        var keys = Directory.CreateTempSubdirectory("nexacart-keys-");
        try
        {
            var sent = await WithAppAsync(protector => protector.Protect("link"));
            var opened = await WithAppAsync(protector => protector.Unprotect(sent));

            Assert.Equal("link", opened);
            Assert.NotEmpty(keys.GetFiles("key-*.xml"));
        }
        finally
        {
            keys.Delete(recursive: true);
        }

        // Every call starts the application anew.
        async Task<string> WithAppAsync(Func<IDataProtector, string> use)
        {
            await using var app = factory.WithWebHostBuilder(builder =>
                builder.UseSetting("DataProtection:Directory", keys.FullName));
            return use(app.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("test"));
        }
    }
}
