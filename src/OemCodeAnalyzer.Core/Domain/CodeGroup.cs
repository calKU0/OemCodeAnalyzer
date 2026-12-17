namespace OemCodeAnalyzer.Core.Domain;

/// <summary>
/// Result of the analysis of one supplier code: all its OEM numbers (from every row of the file with this code),
/// their search statistics and the XL products matching any of them.
/// </summary>
/// <remarks>
/// Rows of the grid reference their group directly. The previous version kept groups in a list addressed by the grid
/// row index, which went out of sync after sorting or deleting rows (wrong product lists, NullReferenceException).
/// </remarks>
public sealed class CodeGroup
{
    private readonly List<Candidate> _candidates;

    public CodeGroup(
        string supplierCode,
        decimal? purchasePrice,
        string purchasePriceText,
        IReadOnlyList<OemEntry> oems,
        IEnumerable<Candidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(oems);
        ArgumentNullException.ThrowIfNull(candidates);

        SupplierCode = supplierCode;
        PurchasePrice = purchasePrice;
        PurchasePriceText = purchasePriceText;
        Oems = oems;
        _candidates = [.. candidates];

        TotalSearches = oems.Sum(o => o.Searches);
        OemsText = string.Join(", ", oems.Select(o => o.Code));
        OemSearchesText = string.Join("  ", oems.Select(o => $"{o.Code} [{o.Searches}]"));
        ApplicationText = string.Join(", ", oems.Select(o => o.Application)
                                                .Where(a => a.Length > 0)
                                                .Distinct(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>Supplier's code (column A). Empty for a single OEM checked by hand.</summary>
    public string SupplierCode { get; }

    public decimal? PurchasePrice { get; }

    public string PurchasePriceText { get; }

    public IReadOnlyList<OemEntry> Oems { get; }

    /// <summary>Matching XL products, best first.</summary>
    public IReadOnlyList<Candidate> Candidates => _candidates;

    /// <summary>Sum of the searches of all OEM numbers.</summary>
    public int TotalSearches { get; }

    /// <summary>OEM numbers joined with commas.</summary>
    public string OemsText { get; }

    /// <summary>OEM numbers with their number of searches: "123 [4]  456 [0]".</summary>
    public string OemSearchesText { get; }

    public string ApplicationText { get; }

    /// <summary>True when an OEM number matched more products than the limit - <see cref="Candidates"/> is incomplete.</summary>
    public bool HasTruncatedCandidates => Oems.Any(o => o.IsTruncated);

    /// <summary>Adds a product chosen by hand from the XL list. Returns the existing candidate when already present.</summary>
    public Candidate AddManualCandidate(ProductInfo product)
    {
        ArgumentNullException.ThrowIfNull(product);

        var existing = _candidates.Find(c => c.Product.Id == product.Id);
        if (existing is not null)
        {
            return existing;
        }

        var candidate = new Candidate(product, []);
        _candidates.Add(candidate);
        return candidate;
    }
}
