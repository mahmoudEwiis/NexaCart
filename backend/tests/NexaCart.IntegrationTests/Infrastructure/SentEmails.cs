using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using NexaCart.Infrastructure.Email;

namespace NexaCart.IntegrationTests.Infrastructure;

/// <summary>Keeps the emails that the API sends.</summary>
public sealed partial class SentEmails : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _messages = new();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        _messages.Enqueue(message);
        return Task.CompletedTask;
    }

    /// <summary>Waits for the first <paramref name="count"/> emails, which are sent in the background.</summary>
    public async Task<IReadOnlyList<EmailMessage>> WaitForAsync(
        string to, int count, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (true)
        {
            var messages = To(to);
            if (messages.Count >= count)
            {
                return messages;
            }

            await Task.Delay(20, timeout.Token);
        }
    }

    public IReadOnlyList<EmailMessage> To(string email) => [.. _messages.Where(message => message.To == email)];

    /// <summary>Reads the values that the web application takes from a link.</summary>
    public static (int UserId, string Token) ReadLink(EmailMessage message, string page)
    {
        var link = LinkPattern().Match(message.Text);
        Assert.True(link.Success, message.Text);
        Assert.Equal(page, link.Groups["page"].Value);
        return (int.Parse(link.Groups["id"].ValueSpan, CultureInfo.InvariantCulture), link.Groups["token"].Value);
    }

    [GeneratedRegex(@"http://localhost:4300/(?<page>[a-z-]+)#userId=(?<id>\d+)&token=(?<token>[\w-]+)$")]
    private static partial Regex LinkPattern();
}
