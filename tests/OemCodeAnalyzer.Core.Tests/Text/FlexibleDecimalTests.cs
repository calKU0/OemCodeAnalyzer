using OemCodeAnalyzer.Core.Text;

namespace OemCodeAnalyzer.Core.Tests.Text;

public class FlexibleDecimalTests
{
    /// <summary>
    /// Regression: the previous export parsed "12,50" with the invariant culture and thousands separators allowed,
    /// so prices in the exported sheet were 100 times too high.
    /// </summary>
    [Theory]
    [InlineData("12,50", "12.50")]
    [InlineData("12.50", "12.50")]
    [InlineData("1 234,56", "1234.56")]
    [InlineData("1\u00A0234,56", "1234.56")]
    [InlineData("1.234,56", "1234.56")]
    [InlineData("1,234.56", "1234.56")]
    [InlineData("0,5", "0.5")]
    [InlineData("  7  ", "7")]
    public void Parses_polish_and_invariant_formats(string text, string expected)
    {
        Assert.True(FlexibleDecimal.TryParse(text, out var value));
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData(null)]
    public void Rejects_text_that_is_not_a_number(string? text) =>
        Assert.False(FlexibleDecimal.TryParse(text, out _));

    [Fact]
    public void Accepts_numeric_cell_values()
    {
        Assert.True(FlexibleDecimal.TryParse((object)12.5d, out var fromDouble));
        Assert.Equal(12.5m, fromDouble);
        Assert.True(FlexibleDecimal.TryParse((object)3, out var fromInt));
        Assert.Equal(3m, fromInt);
    }
}
