using OemCodeAnalyzer.Core.Domain;
using OemCodeAnalyzer.Core.ProductCards;

namespace OemCodeAnalyzer.Core.Abstractions;

/// <summary>Data needed to create product cards: contractors, groups and the OEM numbers table.</summary>
public interface ICatalogRepository
{
    /// <summary>Contractors marked with the "Producent" attribute, ordered by name.</summary>
    Task<IReadOnlyList<Contractor>> GetProducersAsync(CancellationToken cancellationToken = default);

    Task<Contractor?> GetContractorAsync(int contractorId, CancellationToken cancellationToken = default);

    Task<ProductGroup?> GetProductGroupAsync(int groupId, CancellationToken cancellationToken = default);

    /// <summary>Id of the product with the given code (including archived ones), or null.</summary>
    Task<int?> FindProductIdAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>Saves the OEM numbers of a product in dbo.TwrKodyOEM (all or nothing).</summary>
    Task AddOemNumbersAsync(int productId, IReadOnlyCollection<NewOemNumber> oems, CancellationToken cancellationToken = default);
}
