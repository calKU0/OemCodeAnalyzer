namespace OemCodeAnalyzer.Core.Domain;

/// <summary>XL product card with stock and the latest purchase (purchase invoice FZ or import invoice FAI).</summary>
public sealed record ProductInfo
{
    /// <summary>Twr_GIDNumer.</summary>
    public required int Id { get; init; }

    public required string Code { get; init; }

    public required string Name { get; init; }

    /// <summary>Quantity in the main warehouse.</summary>
    public decimal Stock { get; init; }

    /// <summary>Price of the latest purchase, null when the product was never bought.</summary>
    public decimal? LastPurchasePrice { get; init; }

    /// <summary>Currency of the latest purchase.</summary>
    public string Currency { get; init; } = string.Empty;

    /// <summary>Supplier (acronym) of the latest purchase.</summary>
    public string LastSupplier { get; init; } = string.Empty;

    /// <summary>Quantity still to be delivered on active purchase orders (ZZ confirmed or in realisation).</summary>
    public decimal OrderedQuantity { get; init; }

    /// <summary>The active purchase orders, one per line: number, quantity still to be delivered, realisation date.</summary>
    public string OrderedDocuments { get; init; } = string.Empty;
}
