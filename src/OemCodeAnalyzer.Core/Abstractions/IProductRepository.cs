using OemCodeAnalyzer.Core.Domain;

namespace OemCodeAnalyzer.Core.Abstractions;

/// <summary>Read-only access to products and B2B statistics in the XL database.</summary>
public interface IProductRepository
{
    /// <summary>OEM texts of all active products (CDN.OEM and dbo.TwrKodyOem).</summary>
    Task<IReadOnlyList<OemIndexEntry>> LoadIndexEntriesAsync(CancellationToken cancellationToken = default);

    /// <summary>Details of the given active products. Archived or missing products are not returned.</summary>
    Task<IReadOnlyDictionary<int, ProductInfo>> GetProductsAsync(IReadOnlyCollection<int> productIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Number of distinct B2B customers who searched for each of the OEM numbers since <paramref name="since"/>.
    /// The result is case-insensitive; codes that were never searched are missing.
    /// </summary>
    Task<IReadOnlyDictionary<string, int>> GetSearchCountsAsync(IReadOnlyCollection<string> oemCodes, DateTime since, CancellationToken cancellationToken = default);

    /// <summary>Clicks of the product card on the B2B platform since <paramref name="since"/>, newest first.</summary>
    Task<IReadOnlyList<ProductClick>> GetProductClicksAsync(int productId, DateTime since, CancellationToken cancellationToken = default);
}
