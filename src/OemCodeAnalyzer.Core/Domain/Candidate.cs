namespace OemCodeAnalyzer.Core.Domain;

/// <summary>XL product found for a supplier code.</summary>
/// <param name="Product">The product.</param>
/// <param name="MatchedOems">OEM numbers of the supplier code that matched this product (empty = added by hand from the XL list).</param>
public sealed record Candidate(ProductInfo Product, IReadOnlyList<string> MatchedOems)
{
    public bool IsAddedManually => MatchedOems.Count == 0;
}
