using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace NexaCart.Infrastructure.Email;

/// <summary>
/// Emails wait here for <see cref="EmailDispatcher"/>, so a slow mail server doesn't slow down requests, and the
/// response time of "forgot password" doesn't reveal which emails have an account. Emails still waiting when the
/// application stops are lost; users can ask for another one.
/// </summary>
internal sealed partial class EmailQueue(ILogger<EmailQueue> logger)
{
    private const int Capacity = 1000;

    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(Capacity);

    public void Enqueue(EmailMessage message)
    {
        if (!_channel.Writer.TryWrite(message))
        {
            LogQueueFull(logger, message.Name);
        }
    }

    public IAsyncEnumerable<EmailMessage> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);

    [LoggerMessage(LogLevel.Error, "The email queue is full. Dropped {EmailName}")]
    private static partial void LogQueueFull(ILogger logger, string emailName);
}
