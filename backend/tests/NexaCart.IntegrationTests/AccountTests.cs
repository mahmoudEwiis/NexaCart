using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class AccountTests(ApiFactory factory) : AuthTestBase(factory)
{
    private const string NewPassword = "N3w-password";

    [Fact]
    public async Task Verification_link_confirms_the_email()
    {
        var email = NewEmail();
        var registered = await RegisterAsync(email);
        Assert.False(registered.Data.GetProperty("emailConfirmed").GetBoolean());
        var (userId, token) = await ReadLinkAsync(email, "verify-email");

        var verified = await PostAsync("verify-email", new { userId, token });

        Assert.Equal(HttpStatusCode.NoContent, verified.Status);
        var login = await LoginAsync(email);
        Assert.True(login.Data.GetProperty("user").GetProperty("emailConfirmed").GetBoolean());
    }

    [Fact]
    public async Task Verification_link_of_another_user_is_rejected()
    {
        var (first, second) = (NewEmail(), NewEmail());
        await RegisterAsync(first);
        await RegisterAsync(second);
        var (_, token) = await ReadLinkAsync(first, "verify-email");
        var (userId, _) = await ReadLinkAsync(second, "verify-email");

        AssertInvalidLink(await PostAsync("verify-email", new { userId, token }));
    }

    [Theory]
    [InlineData("not*base64")]
    [InlineData("AAAA")]
    public async Task Damaged_links_are_rejected(string token)
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var (userId, _) = await ReadLinkAsync(email, "verify-email");

        AssertInvalidLink(await PostAsync("verify-email", new { userId, token }));
        AssertInvalidLink(await PostAsync("reset-password", new { userId, token, newPassword = NewPassword }));
        AssertInvalidLink(await PostAsync("verify-email", new { userId = Guid.NewGuid(), token }));
    }

    [Fact]
    public async Task Resend_sends_a_new_link_until_the_email_is_confirmed()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var login = await LoginAsync(email);

        var resent = await SendAsync(HttpMethod.Post, "resend-verification", login.AccessToken);

        Assert.Equal(HttpStatusCode.NoContent, resent.Status);
        var emails = await Factory.Emails.WaitForAsync(email, 2, Cancellation);
        var (userId, token) = SentEmails.ReadLink(emails[1], "verify-email");
        await PostAsync("verify-email", new { userId, token });

        await SendAsync(HttpMethod.Post, "resend-verification", login.AccessToken);
        await FlushEmailsAsync();
        Assert.Equal(2, Factory.Emails.To(email).Count);
    }

    [Fact]
    public async Task Emails_use_the_language_of_the_user()
    {
        var email = NewEmail();
        await RegisterAsync(email, "ar");

        var message = Assert.Single(await Factory.Emails.WaitForAsync(email, 1, Cancellation));

        Assert.Equal("أكّد بريدك الإلكتروني", message.Subject);
        Assert.Contains("dir=\"rtl\"", message.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Register_rejects_an_unknown_language()
    {
        var result = await RegisterAsync(NewEmail(), "fr");

        Assert.Equal(HttpStatusCode.BadRequest, result.Status);
        var error = Assert.Single(result.Body.GetProperty("errors").EnumerateArray());
        Assert.Equal("unsupported_language", error.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Forgot_password_gives_the_same_answer_for_an_unknown_email()
    {
        var unknown = NewEmail();

        var result = await PostAsync("forgot-password", new { email = unknown });

        Assert.Equal(HttpStatusCode.NoContent, result.Status);
        await FlushEmailsAsync();
        Assert.Empty(Factory.Emails.To(unknown));
    }

    [Fact]
    public async Task Reset_replaces_the_password_unlocks_the_account_and_ends_every_session()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var login = await LoginAsync(email);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await LoginAsync(email, "Wrong-passw0rd");
        }

        var (userId, token) = await ForgotPasswordAsync(email);
        var reset = await PostAsync("reset-password", new { userId, token, newPassword = NewPassword });

        Assert.Equal(HttpStatusCode.NoContent, reset.Status);
        AssertError(await RefreshAsync(login.RefreshToken), HttpStatusCode.Unauthorized, "session_ended");
        AssertError(await LoginAsync(email), HttpStatusCode.Unauthorized, "invalid_credentials");
        var newLogin = await LoginAsync(email, NewPassword);
        Assert.Equal(HttpStatusCode.OK, newLogin.Status);
        Assert.True(newLogin.Data.GetProperty("user").GetProperty("emailConfirmed").GetBoolean());
        var emails = await Factory.Emails.WaitForAsync(email, 3, Cancellation);
        Assert.Equal("Your password was changed", emails[2].Subject);
    }

    [Fact]
    public async Task Reset_link_works_once()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var (userId, token) = await ForgotPasswordAsync(email);
        await PostAsync("reset-password", new { userId, token, newPassword = NewPassword });

        AssertInvalidLink(await PostAsync("reset-password", new { userId, token, newPassword = "An0ther-one" }));
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, NewPassword)).Status);
    }

    [Fact]
    public async Task Verification_link_cannot_reset_the_password()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var (userId, token) = await ReadLinkAsync(email, "verify-email");

        AssertInvalidLink(await PostAsync("reset-password", new { userId, token, newPassword = NewPassword }));
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email)).Status);
    }

    [Fact]
    public async Task Disabled_account_gets_no_reset_link()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        await Factory.Emails.WaitForAsync(email, 1, Cancellation);
        await WithDatabaseAsync(db => db.Users
            .Where(user => user.Email == email)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.IsActive, false), Cancellation));

        await PostAsync("forgot-password", new { email });

        await FlushEmailsAsync();
        Assert.Single(Factory.Emails.To(email));
    }

    [Fact]
    public async Task Links_are_sent_at_most_once_in_the_cooldown()
    {
        await using var app = Factory.WithWebHostBuilder(builder =>
            builder.UseSetting("Email:LinkCooldownSeconds", "60"));
        var email = NewEmail();
        await RegisterAsync(email);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var result = await PostAsync("forgot-password", new { email }, app: app);
            Assert.Equal(HttpStatusCode.NoContent, result.Status);
        }

        // Another user's email goes through the same queue, after the ones that must not exist.
        var other = NewEmail();
        await PostAsync("register", NewUser(other), app: app);
        await Factory.Emails.WaitForAsync(other, 1, Cancellation);
        Assert.Single(Factory.Emails.To(email), message => message.Subject == "Reset your password");
    }

    [Fact]
    public async Task Change_password_keeps_this_device_and_signs_the_others_out()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var here = await LoginAsync(email);
        var there = await LoginAsync(email);

        var changed = await ChangePasswordAsync(here, Password, NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, changed.Status);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(here.RefreshToken)).Status);
        AssertError(await RefreshAsync(there.RefreshToken), HttpStatusCode.Unauthorized, "session_ended");
        AssertError(await LoginAsync(email), HttpStatusCode.Unauthorized, "invalid_credentials");
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, NewPassword)).Status);
    }

    [Fact]
    public async Task Guessing_the_current_password_locks_the_account()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var login = await LoginAsync(email);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            AssertError(
                await ChangePasswordAsync(login, "Wrong-passw0rd", NewPassword),
                HttpStatusCode.UnprocessableEntity,
                "wrong_password");
        }

        AssertError(
            await ChangePasswordAsync(login, Password, NewPassword),
            HttpStatusCode.UnprocessableEntity,
            "wrong_password");
    }

    [Fact]
    public async Task New_password_must_be_different()
    {
        var login = await SignInNewUserAsync();

        var result = await ChangePasswordAsync(login, Password, Password);

        Assert.Equal(HttpStatusCode.BadRequest, result.Status);
        var error = Assert.Single(result.Body.GetProperty("errors").EnumerateArray());
        Assert.Equal("password_unchanged", error.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("POST", "change-password")]
    [InlineData("POST", "resend-verification")]
    [InlineData("GET", "sessions")]
    [InlineData("DELETE", "sessions/others")]
    public async Task Account_endpoints_need_a_signed_in_user(string method, string action) => AssertError(
        await SendAsync(new HttpMethod(method), action, accessToken: null, new { }),
        HttpStatusCode.Unauthorized,
        "unauthorized");

    [Fact]
    public async Task Sessions_lists_only_the_active_sessions_of_the_user()
    {
        await SignInNewUserAsync();
        var email = NewEmail();
        await RegisterAsync(email);
        var ended = await LoginAsync(email);
        await PostAsync("logout", cookie: ended.RefreshToken);
        await LoginAsync(email);
        var current = await LoginAsync(email);

        var sessions = await GetSessionsAsync(current);

        Assert.Equal(2, sessions.Count);
        Assert.True(sessions[0].GetProperty("isCurrent").GetBoolean());
        Assert.False(sessions[1].GetProperty("isCurrent").GetBoolean());
    }

    [Fact]
    public async Task Ending_a_session_signs_that_device_out()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var phone = await LoginAsync(email);
        var laptop = await LoginAsync(email);
        var phoneSession = (await GetSessionsAsync(laptop))[1].GetProperty("id").GetGuid();

        var result = await SendAsync(HttpMethod.Delete, $"sessions/{phoneSession}", laptop.AccessToken);

        Assert.Equal(HttpStatusCode.NoContent, result.Status);
        AssertError(await RefreshAsync(phone.RefreshToken), HttpStatusCode.Unauthorized, "session_ended");
        AssertError(
            await SendAsync(HttpMethod.Delete, $"sessions/{phoneSession}", laptop.AccessToken),
            HttpStatusCode.NotFound,
            "session_not_found");
    }

    [Fact]
    public async Task Session_of_another_user_cannot_be_ended()
    {
        var victim = await SignInNewUserAsync();
        var attacker = await SignInNewUserAsync();
        var session = Assert.Single(await GetSessionsAsync(victim)).GetProperty("id").GetGuid();

        AssertError(
            await SendAsync(HttpMethod.Delete, $"sessions/{session}", attacker.AccessToken),
            HttpStatusCode.NotFound,
            "session_not_found");
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(victim.RefreshToken)).Status);
    }

    [Fact]
    public async Task Ending_the_other_sessions_keeps_this_one()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var other = await LoginAsync(email);
        var current = await LoginAsync(email);

        var result = await SendAsync(HttpMethod.Delete, "sessions/others", current.AccessToken);

        Assert.Equal(HttpStatusCode.NoContent, result.Status);
        AssertError(await RefreshAsync(other.RefreshToken), HttpStatusCode.Unauthorized, "session_ended");
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(current.RefreshToken)).Status);
    }

    private static object NewUser(string email, string? language = null) =>
        new { fullName = "Sara Ali", email, phoneNumber = "01012345678", password = Password, language };

    private static void AssertInvalidLink(AuthResult result) =>
        AssertError(result, HttpStatusCode.UnprocessableEntity, "invalid_link");

    private Task<AuthResult> RegisterAsync(string email, string language) =>
        PostAsync("register", NewUser(email, language));

    private Task<AuthResult> ChangePasswordAsync(AuthResult login, string currentPassword, string newPassword) =>
        SendAsync(HttpMethod.Post, "change-password", login.AccessToken, new { currentPassword, newPassword });

    private async Task<IReadOnlyList<JsonElement>> GetSessionsAsync(AuthResult login) =>
        [.. (await SendAsync(HttpMethod.Get, "sessions", login.AccessToken)).Data.EnumerateArray()];

    private async Task<(Guid UserId, string Token)> ReadLinkAsync(string email, string page) =>
        SentEmails.ReadLink((await Factory.Emails.WaitForAsync(email, 1, Cancellation))[0], page);

    /// <summary>For an account whose only email so far is the verification link.</summary>
    private async Task<(Guid UserId, string Token)> ForgotPasswordAsync(string email)
    {
        await PostAsync("forgot-password", new { email });
        return SentEmails.ReadLink((await Factory.Emails.WaitForAsync(email, 2, Cancellation))[1], "reset-password");
    }

    /// <summary>Emails are sent in order, so everything queued earlier was sent when this one arrives.</summary>
    private async Task FlushEmailsAsync()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        await Factory.Emails.WaitForAsync(email, 1, Cancellation);
    }
}
