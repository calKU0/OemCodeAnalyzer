namespace OemCodeAnalyzer.Core.Export;

/// <summary>
/// One exported grid row. Numbers are kept as numbers - the previous version exported the text shown in the grid and
/// parsed it again with the invariant culture, so "12,50" became 1250.
/// </summary>
public sealed record ExportRow
{
    public string Status { get; init; } = string.Empty;

    public string ProductCode { get; init; } = string.Empty;

    public string ProductName { get; init; } = string.Empty;

    public string SupplierCode { get; init; } = string.Empty;

    public string LastSupplier { get; init; } = string.Empty;

    public decimal? Stock { get; init; }

    /// <summary>Quantity on active purchase orders (ZZ).</summary>
    public decimal? Ordered { get; init; }

    /// <summary>Purchase price from the file (number when it could be read as one).</summary>
    public decimal? PurchasePrice { get; init; }

    /// <summary>Purchase price from the file as written, used when it is not a number.</summary>
    public string PurchasePriceText { get; init; } = string.Empty;

    public decimal? LastPurchasePrice { get; init; }

    public string Currency { get; init; } = string.Empty;

    public string Oems { get; init; } = string.Empty;

    public string OemSearches { get; init; } = string.Empty;

    public string Application { get; init; } = string.Empty;

    public int Searches { get; init; }

    public int CandidateCount { get; init; }

    public int? ProductId { get; init; }
}
