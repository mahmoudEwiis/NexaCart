using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NexaCart.Application.Users;
using NexaCart.Infrastructure.Identity;

namespace NexaCart.Infrastructure.Email;

/// <summary>Writes the emails about a user's account, in the user's language.</summary>
internal sealed class AccountEmails(EmailQueue queue, IMemoryCache cache, IOptions<EmailOptions> options)
{
    private sealed record Content(string Subject, string Body, string? Button);

    private static readonly Dictionary<string, Content> VerificationContent = new()
    {
        [Languages.English] = new(
            "Confirm your email",
            "Welcome to NexaCart. Confirm that this is your email to finish setting up your account. "
            + "The link works for one day. If you didn't create an account, ignore this email.",
            "Confirm email"),
        [Languages.Arabic] = new(
            "أكّد بريدك الإلكتروني",
            "أهلًا بك في NexaCart. أكّد أن هذا بريدك الإلكتروني لإكمال إعداد حسابك. "
            + "الرابط صالح لمدة يوم واحد. إذا لم تنشئ حسابًا، فتجاهل هذه الرسالة.",
            "تأكيد البريد الإلكتروني")
    };

    private static readonly Dictionary<string, Content> ResetContent = new()
    {
        [Languages.English] = new(
            "Reset your password",
            "Use this link to choose a new password. It works once, for one hour. "
            + "If you didn't ask for it, ignore this email and your password stays the same.",
            "Choose a new password"),
        [Languages.Arabic] = new(
            "إعادة تعيين كلمة المرور",
            "استخدم هذا الرابط لاختيار كلمة مرور جديدة. يعمل الرابط مرة واحدة ولمدة ساعة. "
            + "إذا لم تطلبه، فتجاهل هذه الرسالة وستبقى كلمة مرورك كما هي.",
            "اختيار كلمة مرور جديدة")
    };

    private static readonly Dictionary<string, Content> PasswordChangedContent = new()
    {
        [Languages.English] = new(
            "Your password was changed",
            "The password of your NexaCart account was just changed, and your other devices were signed out. "
            + "If it wasn't you, reset your password now from the sign-in page.",
            Button: null),
        [Languages.Arabic] = new(
            "تم تغيير كلمة المرور",
            "تم تغيير كلمة مرور حسابك في NexaCart الآن، وتم تسجيل الخروج من أجهزتك الأخرى. "
            + "إذا لم تكن أنت من غيّرها، فأعد تعيين كلمة المرور فورًا من صفحة تسجيل الدخول.",
            Button: null)
    };

    public void SendVerification(ApplicationUser user, string token) =>
        SendLink(user, VerificationContent[user.Language], "verify-email", token);

    public void SendPasswordReset(ApplicationUser user, string token) =>
        SendLink(user, ResetContent[user.Language], "reset-password", token);

    public void SendPasswordChanged(ApplicationUser user) =>
        queue.Enqueue(Create("password-changed", user, PasswordChangedContent[user.Language], link: null));

    /// <summary>Restores a token from a link. Returns null when it was damaged.</summary>
    public static string? DecodeToken(string value)
    {
        try
        {
            return Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(value));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private void SendLink(ApplicationUser user, Content content, string page, string token)
    {
        var cooldown = TimeSpan.FromSeconds(options.Value.LinkCooldownSeconds);
        if (cooldown > TimeSpan.Zero)
        {
            // The last link still works, and it was sent moments ago.
            var key = (nameof(AccountEmails), page, user.Id);
            if (cache.TryGetValue(key, out _))
            {
                return;
            }

            cache.Set(key, true, cooldown);
        }

        // Browsers don't send the part after "#", so the token stays out of server logs and Referer headers.
        var userId = user.Id.ToString(CultureInfo.InvariantCulture);
        var link = $"{options.Value.WebBaseUrl.TrimEnd('/')}/{page}#userId={userId}&token={Base64UrlEncoder.Encode(token)}";
        queue.Enqueue(Create(page, user, content, link));
    }

    // Has nothing the user typed: anyone can register a stranger's email with a message in place of a name.
    private static EmailMessage Create(string name, ApplicationUser user, Content content, string? link)
    {
        var direction = user.Language == Languages.Arabic ? "rtl" : "ltr";
        var subject = WebUtility.HtmlEncode(content.Subject);
        var button = link is null
            ? ""
            : $"""
                <p style="margin:24px 0">
                  <a href="{WebUtility.HtmlEncode(link)}" style="display:inline-block;padding:12px 20px;border-radius:8px;background:#0b5d4b;color:#ffffff;text-decoration:none">{WebUtility.HtmlEncode(content.Button)}</a>
                </p>
                """;
        var html = $"""
            <!doctype html>
            <html lang="{user.Language}" dir="{direction}">
            <head><meta charset="utf-8"><title>{subject}</title></head>
            <body style="margin:0;padding:24px;background:#ffffff;color:#17231f;font-family:Tahoma,Arial,sans-serif;font-size:16px;line-height:1.6">
              <div dir="{direction}" style="max-width:560px;margin:0 auto">
                <h1 style="font-size:22px">{subject}</h1>
                <p>{WebUtility.HtmlEncode(content.Body)}</p>
                {button}
              </div>
            </body>
            </html>
            """;
        var text = link is null ? content.Body : $"{content.Body}\n\n{link}";

        return new EmailMessage(name, user.Email!, content.Subject, html, text);
    }
}
