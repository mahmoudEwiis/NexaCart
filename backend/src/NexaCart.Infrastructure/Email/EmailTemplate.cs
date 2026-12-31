using System.Net;
using NexaCart.Application.Users;

namespace NexaCart.Infrastructure.Email;

/// <summary>What an email says, in one language.</summary>
/// <param name="Subject">Also the heading.</param>
/// <param name="Paragraphs">Plain text.</param>
/// <param name="Button">The text of the link, for emails that have one.</param>
internal sealed record EmailContent(string Subject, IReadOnlyList<string> Paragraphs, string? Button);

/// <summary>The look that all emails share.</summary>
internal static class EmailTemplate
{
    /// <param name="name">For the log.</param>
    /// <param name="to">The address of the user.</param>
    /// <param name="language">The language of the content.</param>
    /// <param name="content">What it says.</param>
    /// <param name="link">What the button opens, if there is one.</param>
    public static EmailMessage Create(string name, string to, string language, EmailContent content, string? link)
    {
        var direction = language == Languages.Arabic ? "rtl" : "ltr";
        var subject = WebUtility.HtmlEncode(content.Subject);
        var paragraphs = string.Join(
            "\n    ", content.Paragraphs.Select(paragraph => $"<p>{WebUtility.HtmlEncode(paragraph)}</p>"));
        var button = link is null
            ? ""
            : $"""
                <p style="margin:24px 0">
                  <a href="{WebUtility.HtmlEncode(link)}" style="display:inline-block;padding:12px 20px;border-radius:8px;background:#2340f0;color:#ffffff;text-decoration:none">{WebUtility.HtmlEncode(content.Button)}</a>
                </p>
                """;
        var html = $"""
            <!doctype html>
            <html lang="{language}" dir="{direction}">
            <head><meta charset="utf-8"><title>{subject}</title></head>
            <body style="margin:0;padding:24px;background:#ffffff;color:#17231f;font-family:Tahoma,Arial,sans-serif;font-size:16px;line-height:1.6">
              <div dir="{direction}" style="max-width:560px;margin:0 auto">
                <h1 style="font-size:22px">{subject}</h1>
                {paragraphs}
                {button}
              </div>
            </body>
            </html>
            """;
        var text = string.Join("\n\n", link is null ? content.Paragraphs : [.. content.Paragraphs, link]);

        return new EmailMessage(name, to, content.Subject, html, text);
    }
}
