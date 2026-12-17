using OemCodeAnalyzer.Core.Domain;

namespace OemCodeAnalyzer.Core.ProductCards;

/// <summary>Product card created in Comarch ERP XL for a supplier code (the previous "Dodaj towar" window).</summary>
public sealed record NewProductCard
{
    public required string Code { get; init; }

    public required string Name { get; init; }

    public required ProductGroup? Group { get; init; }

    /// <summary>Customs tariff code (Twr_PCN).</summary>
    public required string PcnCode { get; init; }

    /// <summary>Supplier added to the product card (TwrDost).</summary>
    public required Contractor? Supplier { get; init; }

    /// <summary>Product code used by the supplier (column A of the file).</summary>
    public required string SupplierCode { get; init; }

    public decimal? PurchasePrice { get; init; }

    public required string Currency { get; init; }

    public IReadOnlyList<NewOemNumber> Oems { get; init; } = [];
}
