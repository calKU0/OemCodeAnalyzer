namespace OemCodeAnalyzer.Core.ProductCards;

/// <summary>Settings of new product cards (configuration section "ProductCard").</summary>
public sealed class ProductCardOptions
{
    public const string SectionName = "ProductCard";

    /// <summary>XL EAN range used to generate the EAN of a new card; 0 = no EAN.</summary>
    public int EanRange { get; set; } = 1;

    private static readonly string[] DefaultCurrencies = ["EUR", "PLN", "USD", "GBP", "RON"];

    /// <summary>
    /// Currencies offered for the supplier price. Empty by default: the configuration binder appends to an existing list,
    /// so the defaults are applied by <see cref="CurrencyChoices"/>.
    /// </summary>
    public List<string> Currencies { get; set; } = [];

    public IReadOnlyList<string> CurrencyChoices => Currencies.Count > 0 ? Currencies : DefaultCurrencies;

    /// <summary>Default of "Szukaj B2B" for new OEM numbers.</summary>
    public bool SearchInB2bByDefault { get; set; } = true;

    /// <summary>Default of the "show on B2B" flag for new OEM numbers.</summary>
    public bool ShowInB2bByDefault { get; set; } = true;
}
