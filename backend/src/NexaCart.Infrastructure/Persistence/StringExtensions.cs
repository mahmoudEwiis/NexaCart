namespace NexaCart.Infrastructure.Persistence;

internal static class StringExtensions
{
    /// <summary>Stores a missing text in one way only.</summary>
    public static string? TrimToNull(this string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
