namespace OemCodeAnalyzer.Core.Abstractions;

/// <summary>Values of a new product card sent to the XL API (XLNowyTowar + XLDodajDostawce).</summary>
public sealed record XlProductCard(
    string Code,
    string Name,
    int GroupId,
    string PcnCode,
    int EanRange,
    int SupplierId,
    string SupplierCode,
    decimal? PurchasePrice,
    string Currency);

/// <summary>Result of creating a product card. The card exists even when adding the supplier failed.</summary>
public sealed record XlProductCardResult(string? SupplierError);
