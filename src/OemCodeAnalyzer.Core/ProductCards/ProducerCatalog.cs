using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Domain;

namespace OemCodeAnalyzer.Core.ProductCards;

/// <summary>Producers loaded once per session (the list changes rarely and is needed for every new card).</summary>
public sealed class ProducerCatalog(ICatalogRepository catalog)
{
    private readonly Lock _lock = new();
    private Task<IReadOnlyList<Contractor>>? _producers;

    public Task<IReadOnlyList<Contractor>> GetAsync()
    {
        lock (_lock)
        {
            // A failed load is retried next time.
            if (_producers is null || _producers.IsFaulted || _producers.IsCanceled)
            {
                _producers = catalog.GetProducersAsync();
            }

            return _producers;
        }
    }
}
