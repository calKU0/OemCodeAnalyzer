using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Analysis;

namespace OemCodeAnalyzer.Core.Matching;

/// <summary>
/// Provides the OEM index, loading it lazily and reloading it when it gets older than
/// <see cref="AnalysisOptions.IndexMaxAge"/>. Thread safe; concurrent callers share one load.
/// </summary>
public sealed class OemIndexProvider(
    IProductRepository products,
    AnalysisOptions options,
    TimeProvider timeProvider,
    ILogger<OemIndexProvider> logger) : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile OemSearchIndex? _index;
    private int _version;

    public async Task<OemSearchIndex> GetAsync(CancellationToken cancellationToken = default)
    {
        var index = _index;
        if (IsFresh(index))
        {
            return index!;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            index = _index;
            if (IsFresh(index))
            {
                return index!;
            }

            var version = Volatile.Read(ref _version);
            var stopwatch = Stopwatch.StartNew();
            var entries = await products.LoadIndexEntriesAsync(cancellationToken).ConfigureAwait(false);
            index = await Task.Run(() => new OemSearchIndex(entries, timeProvider.GetUtcNow()), cancellationToken)
                              .ConfigureAwait(false);

            // Invalidated while loading (e.g. a new card was created) - the data may be stale, so it is not cached.
            if (version == Volatile.Read(ref _version))
            {
                _index = index;
            }

            logger.LogInformation(
                "OEM index built: {Products} products from {Entries} texts in {Elapsed} ms",
                index.ProductCount, entries.Count, stopwatch.ElapsedMilliseconds);
            return index;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Forces reloading the index on the next use.</summary>
    public void Invalidate()
    {
        Interlocked.Increment(ref _version);
        _index = null;
    }

    public void Dispose() => _gate.Dispose();

    private bool IsFresh(OemSearchIndex? index) =>
        index is not null && timeProvider.GetUtcNow() - index.BuiltAt < options.IndexMaxAge;
}
