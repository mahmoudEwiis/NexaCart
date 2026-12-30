using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace NexaCart.Infrastructure.Email;

/// <summary>Writes each email to a file that mail programs can open, instead of sending it.</summary>
internal sealed class FileEmailSender(IOptions<EmailOptions> options, IHostEnvironment environment, TimeProvider clock)
    : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var directory = Path.Combine(environment.ContentRootPath, options.Value.PickupDirectory!);
        Directory.CreateDirectory(directory);

        // Sorted by name, the newest file is the last one.
        var name = $"{clock.GetLocalNow():yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.eml";
        using var mime = MimeMessageFactory.Create(message, options.Value);
        await mime.WriteToAsync(Path.Combine(directory, name), cancellationToken);
    }
}
