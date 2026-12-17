using System.Globalization;

namespace OemCodeAnalyzer.Core.Text;

/// <summary>Converts spreadsheet cell values to clean text.</summary>
public static class CellText
{
    /// <summary>
    /// Returns the text of a cell. Numbers are written without exponent and thousand separators,
    /// so a code stored as a number (e.g. 1234567) is not turned into "1,234567E+06".
    /// </summary>
    public static string ToText(object? value) => value switch
    {
        null or DBNull => string.Empty,
        string s => TextNormalizer.Clean(s),
        double d => d.ToString("0.###############", CultureInfo.InvariantCulture),
        decimal m => m.ToString("0.###############", CultureInfo.InvariantCulture),
        DateTime date => date.ToString(date.TimeOfDay == TimeSpan.Zero ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        _ => TextNormalizer.Clean(Convert.ToString(value, CultureInfo.InvariantCulture)),
    };

    /// <summary>
    /// Normalizes an OEM / supplier code: line breaks and tabs (often pasted together with the code) are removed,
    /// other whitespace is collapsed into single spaces.
    /// </summary>
    public static string ToCode(object? value)
    {
        var text = value is string s ? s.Replace("\r", string.Empty, StringComparison.Ordinal)
                                         .Replace("\n", string.Empty, StringComparison.Ordinal)
                                         .Replace("\t", string.Empty, StringComparison.Ordinal)
                                     : value;
        return ToText(text);
    }
}
