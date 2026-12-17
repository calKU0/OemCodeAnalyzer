using OemCodeAnalyzer.Core.Domain;
using OemCodeAnalyzer.Core.ProductCards;

namespace OemCodeAnalyzer.Core.Tests.ProductCards;

public class NewProductCardValidatorTests
{
    private static NewProductCard Valid() => new()
    {
        Code = "ABC.01",
        Name = "Tulejka",
        Group = new ProductGroup(10, "1.1/A"),
        PcnCode = "84339000",
        Supplier = new Contractor(5, "ALASKA", "Alaska"),
        SupplierCode = "AE50444",
        PurchasePrice = 12.5m,
        Currency = "EUR",
        Oems = [new NewOemNumber("71386962", null, true, true)],
    };

    [Fact]
    public void Valid_card_has_no_errors() => Assert.Empty(NewProductCardValidator.Validate(Valid()));

    [Fact]
    public void Reports_missing_values()
    {
        var card = Valid() with { Code = " ", Name = "", PcnCode = "", Group = null, Supplier = null, Currency = "" };

        var errors = NewProductCardValidator.Validate(card);

        Assert.Equal(6, errors.Count);
    }

    [Fact]
    public void Reports_too_long_values_and_duplicate_oems()
    {
        var card = Valid() with
        {
            Code = new string('X', 41),
            PcnCode = "12345678901",
            Oems = [new("A1", null, true, true), new("a1 ", null, true, false), new("", null, true, true), new(new string('9', 51), null, true, true)],
        };

        var errors = NewProductCardValidator.Validate(card);

        Assert.Contains(errors, e => e.Contains("40", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("10", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("Powtórzone", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("puste", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("50", StringComparison.Ordinal));
    }
}
