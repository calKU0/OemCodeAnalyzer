namespace OemCodeAnalyzer.App.Common;

/// <summary>Polish plural forms, e.g. 1 wiersz, 2 wiersze, 5 wierszy.</summary>
public static class Plural
{
    public static string Format(int count, string one, string few, string many) => $"{count} {Choose(count, one, few, many)}";

    public static string Choose(int count, string one, string few, string many)
    {
        if (count == 1)
        {
            return one;
        }

        var lastDigit = count % 10;
        var lastTwoDigits = count % 100;
        return lastDigit is >= 2 and <= 4 && lastTwoDigits is < 12 or > 14 ? few : many;
    }

    public static string Rows(int count) => Format(count, "wiersz", "wiersze", "wierszy");

    public static string Codes(int count) => Format(count, "kod", "kody", "kodów");

    public static string Products(int count) => Format(count, "towar", "towary", "towarów");
}
