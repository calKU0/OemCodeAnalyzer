using OemCodeAnalyzer.Core.ProductCards;

namespace OemCodeAnalyzer.Core.Tests.ProductCards;

public class ProductCardOptionsTests
{
    [Fact]
    public void Uses_default_currencies_when_none_configured() =>
        Assert.Contains("EUR", new ProductCardOptions().CurrencyChoices);

    [Fact]
    public void Configured_currencies_replace_the_defaults() =>
        Assert.Equal(["CHF"], new ProductCardOptions { Currencies = ["CHF"] }.CurrencyChoices);
}
