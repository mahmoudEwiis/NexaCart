using MimeKit;
using MimeKit.Utils;

namespace NexaCart.Infrastructure.Email;

internal static class MimeMessageFactory
{
    public static MimeMessage Create(EmailMessage message, EmailOptions options)
    {
        var from = new MailboxAddress(options.FromName, options.From);
        var mime = new MimeMessage
        {
            // The default ends with the name of the server.
            MessageId = MimeUtils.GenerateMessageId(from.Domain),
            Subject = message.Subject,
            Body = new BodyBuilder { HtmlBody = message.Html, TextBody = message.Text }.ToMessageBody()
        };
        mime.From.Add(from);
        mime.To.Add(new MailboxAddress(name: null, message.To));
        return mime;
    }
}
