namespace NexaCart.Infrastructure.Email;

/// <summary>The name says in the log which email it was. The rest is private.</summary>
public sealed record EmailMessage(string Name, string To, string Subject, string Html, string Text);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
