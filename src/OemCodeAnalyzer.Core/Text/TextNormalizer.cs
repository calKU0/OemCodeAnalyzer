using System.Globalization;
using System.Text;

namespace OemCodeAnalyzer.Core.Text;

/// <summary>
/// Cleans text coming from user-provided spreadsheets.
/// </summary>
/// <remarks>
/// Spreadsheets sent by customers often contain non-breaking spaces, tabs, line breaks or invisible
/// characters (zero-width spaces, BOM, soft hyphens) copied from e-mails and web pages. They are invisible
/// to the user but break code matching, so every value is normalized before it is used.
/// </remarks>
public static class TextNormalizer
{
    /// <summary>
    /// Removes invisible and control characters, converts every kind of whitespace to a regular space,
    /// collapses runs of whitespace into one space and trims the result.
    /// </summary>
    public static string Clean(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        var pendingSpace = false;

        foreach (var ch in value)
        {
            if (char.IsWhiteSpace(ch))
            {
                // Leading whitespace is dropped, inner whitespace collapses into a single space.
                pendingSpace = builder.Length > 0;
                continue;
            }

            var category = char.GetUnicodeCategory(ch);
            if (category is UnicodeCategory.Format or UnicodeCategory.Control)
            {
                // Zero-width space/joiner, BOM, soft hyphen, other control characters.
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(ch);
        }

        return builder.ToString();
    }
}
