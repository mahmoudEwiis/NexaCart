using System.Globalization;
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
    /// <summary>What the token of an invitation is for. It works for one day, until the employee has a password.</summary>
    public const string InvitationPurpose = "Invitation";

    private static readonly Dictionary<string, EmailContent> InvitationContent = new()
    {
        [Languages.English] = new(
            "Join the NexaCart team",
            ["You were added as an employee of NexaCart. Choose a password to open the store's management. "
            + "The link works for one day. After that, ask for a new one from \"Forgot your password?\" on the sign-in "
            + "page. If you don't know why you got this email, ignore it."],
            "Choose a password"),
        [Languages.Arabic] = new(
            "انضم إلى فريق NexaCart",
            ["تمت إضافتك كموظف في NexaCart. اختر كلمة مرور لفتح إدارة المتجر. "
            + "الرابط صالح لمدة يوم واحد، وبعده اطلب رابطًا جديدًا من \"نسيت كلمة المرور؟\" في صفحة تسجيل الدخول. "
            + "إذا كنت لا تعرف سبب وصول هذه الرسالة، فتجاهلها."],
            "اختيار كلمة المرور")
    };

    private static readonly Dictionary<string, EmailContent> VerificationContent = new()
    {
        [Languages.English] = new(
            "Confirm your email",
            ["Welcome to NexaCart. Confirm that this is your email to finish setting up your account. "
            + "The link works for one day. If you didn't create an account, ignore this email."],
            "Confirm email"),
        [Languages.Arabic] = new(
            "أكّد بريدك الإلكتروني",
            ["أهلًا بك في NexaCart. أكّد أن هذا بريدك الإلكتروني لإكمال إعداد حسابك. "
            + "الرابط صالح لمدة يوم واحد. إذا لم تنشئ حسابًا، فتجاهل هذه الرسالة."],
            "تأكيد البريد الإلكتروني")
    };

    private static readonly Dictionary<string, EmailContent> ResetContent = new()
    {
        [Languages.English] = new(
            "Reset your password",
            ["Use this link to choose a new password. It works once, for one hour. "
            + "If you didn't ask for it, ignore this email and your password stays the same."],
            "Choose a new password"),
        [Languages.Arabic] = new(
            "إعادة تعيين كلمة المرور",
            ["استخدم هذا الرابط لاختيار كلمة مرور جديدة. يعمل الرابط مرة واحدة ولمدة ساعة. "
            + "إذا لم تطلبه، فتجاهل هذه الرسالة وستبقى كلمة مرورك كما هي."],
            "اختيار كلمة مرور جديدة")
    };

    private static readonly Dictionary<string, EmailContent> PasswordChangedContent = new()
    {
        [Languages.English] = new(
            "Your password was changed",
            ["The password of your NexaCart account was just changed, and your other devices were signed out. "
            + "If it wasn't you, reset your password now from the sign-in page."],
            Button: null),
        [Languages.Arabic] = new(
            "تم تغيير كلمة المرور",
            ["تم تغيير كلمة مرور حسابك في NexaCart الآن، وتم تسجيل الخروج من أجهزتك الأخرى. "
            + "إذا لم تكن أنت من غيّرها، فأعد تعيين كلمة المرور فورًا من صفحة تسجيل الدخول."],
            Button: null)
    };

    /// <summary>Opens the same page as a reset, because both choose a password.</summary>
    public void SendInvitation(ApplicationUser user, string token) =>
        SendLink(user, InvitationContent[user.Language], "reset-password", token);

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

    private void SendLink(ApplicationUser user, EmailContent content, string page, string token)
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
    private static EmailMessage Create(string name, ApplicationUser user, EmailContent content, string? link) =>
        EmailTemplate.Create(name, user.Email!, user.Language, content, link);
}
