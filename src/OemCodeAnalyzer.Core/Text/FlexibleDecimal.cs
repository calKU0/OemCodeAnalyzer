using System.Globalization;

namespace OemCodeAnalyzer.Core.Text;

/// <summary>
/// Lenient decimal parser for numbers typed by people: accepts both "," and "." as the decimal
/// separator, ignores spaces used as thousand separators and invisible characters.
/// </summary>
public static class FlexibleDecimal
{
    public static bool TryParse(object? value, out decimal result)
    {
        switch (value)
        {
            case null:
                result = 0;
                return false;
            case decimal d:
                result = d;
                return true;
            case double d when double.IsFinite(d) && Math.Abs(d) < (double)decimal.MaxValue:
                result = (decimal)d;
                return true;
            case float f when float.IsFinite(f):
                result = (decimal)f;
                return true;
            case int i:
                result = i;
                return true;
            case long l:
                result = l;
                return true;
            case string s:
                return TryParse(s, out result);
            default:
                return TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out result);
        }
    }

    public static bool TryParse(string? text, out decimal result)
    {
        result = 0;

        var value = TextNormalizer.Clean(text).Replace(" ", string.Empty, StringComparison.Ordinal)
                                              .Replace("'", string.Empty, StringComparison.Ordinal);
        if (value.Length == 0)
        {
            return false;
        }

        var lastComma = value.LastIndexOf(',');
        var lastDot = value.LastIndexOf('.');

        if (lastComma >= 0 && lastDot >= 0)
        {
            // Both separators present: the last one is the decimal separator, the other groups thousands.
            value = lastComma > lastDot
                ? value.Replace(".", string.Empty, StringComparison.Ordinal).Replace(',', '.')
                : value.Replace(",", string.Empty, StringComparison.Ordinal);
        }
        else if (lastComma >= 0)
        {
            value = value.Replace(',', '.');
        }

        return decimal.TryParse(
            value,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out result);
    }
}
