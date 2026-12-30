namespace NexaCart.Application.Users;

/// <summary>The languages of the store, used for the emails sent to a user.</summary>
public static class Languages
{
    public const string English = "en";
    public const string Arabic = "ar";

    public static bool IsSupported(string language) => language is English or Arabic;
}
