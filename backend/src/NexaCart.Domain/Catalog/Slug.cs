using System.Globalization;
using System.Text;

namespace NexaCart.Domain.Catalog;

/// <summary>The readable part of a page's address, such as "mens-shoes".</summary>
public static class Slug
{
    /// <summary>What a slug may look like: lowercase English letters and digits, separated by single hyphens.</summary>
    public const string Pattern = @"^[a-z0-9]+(-[a-z0-9]+)*\z";

    /// <summary>Makes a slug from a name. Empty when the name has no English letters or digits.</summary>
    public static string From(string name)
    {
        var slug = new StringBuilder(name.Length);
        foreach (var character in name.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(character))
            {
                slug.Append(character);
            }
            else if (character is not ('\'' or '’')
                && CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark
                && slug.Length > 0
                && slug[^1] != '-')
            {
                slug.Append('-');
            }
        }

        return slug.ToString().TrimEnd('-');
    }
}
