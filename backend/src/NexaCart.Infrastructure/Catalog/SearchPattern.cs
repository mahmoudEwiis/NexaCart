using System.Text;

namespace NexaCart.Infrastructure.Catalog;

/// <summary>Turns what a customer typed into LIKE patterns.</summary>
internal static class SearchPattern
{
    /// <summary>Ignores capitals and accents.</summary>
    public const string Collation = "Latin1_General_100_CI_AI";

    private const int MaxWords = 8;

    /// <summary>Letters that people often write in place of each other. SQL Server sees them as different.</summary>
    private static readonly string[] SameLetters = ["اأإآ", "هة", "يى"];

    /// <summary>One pattern for each word, which matches the word anywhere in a text.</summary>
    public static IReadOnlyList<string> ForWords(string? search) =>
        [.. (search ?? "").Normalize().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Distinct().Take(MaxWords).Select(ForWord)];

    private static string ForWord(string word)
    {
        var pattern = new StringBuilder("%");
        foreach (var letter in word)
        {
            if (IsArabicMark(letter))
            {
                continue;
            }

            var same = Array.Find(SameLetters, letters => letters.Contains(letter, StringComparison.Ordinal));
            // In brackets, characters such as % have no special meaning.
            pattern.Append(same is not null || letter is '%' or '_' or '[' ? $"[{same ?? letter.ToString()}]" : letter);
        }

        return pattern.Append('%').ToString();
    }

    /// <summary>Vowel marks and the line that stretches a word. Products are written without them.</summary>
    private static bool IsArabicMark(char letter) => letter is (>= '\u064B' and <= '\u0652') or '\u0640';
}
