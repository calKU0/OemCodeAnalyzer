using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Domain;
using OemCodeAnalyzer.Core.Matching;

namespace OemCodeAnalyzer.Core.Analysis;

/// <summary>
/// Finds XL products and B2B statistics for supplier codes and their OEM numbers.
/// </summary>
/// <remarks>
/// All rows are processed in one batch: OEM numbers are searched in the in-memory index (in parallel), then the details
/// of all found products and the search counts of all OEM numbers are loaded with two set-based queries running
/// at the same time. The previous version executed one heavy query per row.
/// </remarks>
public sealed class CodeAnalyzer(
    OemIndexProvider indexProvider,
    IProductRepository products,
    AnalysisOptions options,
    TimeProvider timeProvider,
    ILogger<CodeAnalyzer> logger)
{
    private const int ProgressStep = 25;

    /// <summary>
    /// Analyses the rows. Rows with the same supplier code form one group; the order of the groups follows the file.
    /// </summary>
    public async Task<IReadOnlyList<CodeGroup>> AnalyzeAsync(
        IReadOnlyList<SourceRow> rows,
        IProgress<AnalysisProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0)
        {
            return [];
        }

        var stopwatch = Stopwatch.StartNew();

        progress?.Report(new AnalysisProgress(AnalysisStage.LoadingIndex));
        var index = await indexProvider.GetAsync(cancellationToken).ConfigureAwait(false);

        var oems = rows.Select(r => r.OemCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var hits = await SearchAsync(index, oems, progress, cancellationToken).ConfigureAwait(false);

        progress?.Report(new AnalysisProgress(AnalysisStage.LoadingDetails));
        var productIds = hits.Values.SelectMany(h => h).Distinct().ToList();
        var since = timeProvider.GetLocalNow().Date.AddDays(-options.SearchHistoryDays);
        var detailsTask = products.GetProductsAsync(productIds, cancellationToken);
        var searchesTask = products.GetSearchCountsAsync(oems, since, cancellationToken);
        await Task.WhenAll(detailsTask, searchesTask).ConfigureAwait(false);

        var groups = BuildGroups(
            rows, hits, await detailsTask.ConfigureAwait(false), await searchesTask.ConfigureAwait(false), options.MaxCandidatesPerOem);

        logger.LogInformation(
            "Analysed {Rows} rows: {Groups} supplier codes, {Oems} OEM numbers, {Products} products in {Elapsed} ms",
            rows.Count, groups.Count, oems.Length, productIds.Count, stopwatch.ElapsedMilliseconds);

        return groups;
    }

    private async Task<Dictionary<string, IReadOnlyList<int>>> SearchAsync(
        OemSearchIndex index,
        string[] oems,
        IProgress<AnalysisProgress>? progress,
        CancellationToken cancellationToken)
    {
        var hits = new IReadOnlyList<int>[oems.Length];
        var done = 0;
        progress?.Report(new AnalysisProgress(AnalysisStage.Searching, 0, oems.Length));

        await Task.Run(
            () => Parallel.For(0, oems.Length, new ParallelOptions { CancellationToken = cancellationToken }, i =>
            {
                hits[i] = index.Find(oems[i], options.MaxCandidatesPerOem);
                var count = Interlocked.Increment(ref done);
                if (count % ProgressStep == 0 || count == oems.Length)
                {
                    progress?.Report(new AnalysisProgress(AnalysisStage.Searching, count, oems.Length));
                }
            }),
            cancellationToken).ConfigureAwait(false);

        var result = new Dictionary<string, IReadOnlyList<int>>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < oems.Length; i++)
        {
            result[oems[i]] = hits[i];
        }

        return result;
    }

    internal static List<CodeGroup> BuildGroups(
        IReadOnlyList<SourceRow> rows,
        IReadOnlyDictionary<string, IReadOnlyList<int>> hits,
        IReadOnlyDictionary<int, ProductInfo> details,
        IReadOnlyDictionary<string, int> searches,
        int maxCandidatesPerOem = int.MaxValue)
    {
        var groups = new List<CodeGroup>();

        foreach (var supplierRows in rows.GroupBy(r => r.SupplierCode, StringComparer.OrdinalIgnoreCase))
        {
            var first = supplierRows.First();
            var oems = new List<OemEntry>();

            // Product id -> OEM numbers that matched it, in the order products were found.
            var matched = new Dictionary<int, List<string>>();

            foreach (var oemRows in supplierRows.GroupBy(r => r.OemCode, StringComparer.OrdinalIgnoreCase))
            {
                var found = hits.TryGetValue(oemRows.Key, out var ids) ? ids.Where(details.ContainsKey).ToList() : [];
                foreach (var id in found)
                {
                    if (!matched.TryGetValue(id, out var matchedOems))
                    {
                        matched[id] = matchedOems = [];
                    }

                    matchedOems.Add(oemRows.Key);
                }

                var application = string.Join(", ", oemRows.Select(r => r.Application)
                                                           .Where(a => a.Length > 0)
                                                           .Distinct(StringComparer.OrdinalIgnoreCase));
                var truncated = ids is not null && ids.Count >= maxCandidatesPerOem;
                oems.Add(new OemEntry(oemRows.Key, application, searches.GetValueOrDefault(oemRows.Key), found.Count, truncated));
            }

            // Products matching more OEM numbers of the supplier code are more likely the right ones.
            var candidates = matched
                .Select(m => new Candidate(details[m.Key], m.Value))
                .OrderByDescending(c => c.MatchedOems.Count)
                .ThenBy(c => c.Product.Code, StringComparer.OrdinalIgnoreCase);

            groups.Add(new CodeGroup(first.SupplierCode, first.PurchasePrice, first.PurchasePriceText, oems, candidates));
        }

        return groups;
    }
}
