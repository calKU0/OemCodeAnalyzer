namespace OemCodeAnalyzer.Core.Domain;

/// <summary>Totals shown above the list of product clicks.</summary>
/// <param name="TotalClicks">Sum of all clicks.</param>
/// <param name="Customers">Number of distinct customers.</param>
/// <param name="TopPhrase">Phrase that led to the product most often, null when none was recorded.</param>
/// <param name="TopPhraseCount">Number of clicks with <paramref name="TopPhrase"/>.</param>
public sealed record ProductClickSummary(int TotalClicks, int Customers, string? TopPhrase, int TopPhraseCount)
{
    public static ProductClickSummary From(IReadOnlyCollection<ProductClick> clicks)
    {
        ArgumentNullException.ThrowIfNull(clicks);

        var top = clicks
            .Where(c => !string.IsNullOrWhiteSpace(c.Phrase))
            .GroupBy(c => c.Phrase.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => (Phrase: g.Key, Count: g.Sum(c => c.Clicks)))
            .OrderByDescending(g => g.Count)
            .ThenBy(g => g.Phrase, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

        return new ProductClickSummary(
            clicks.Sum(c => c.Clicks),
            clicks.Select(c => c.Customer).Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            top.Phrase,
            top.Count);
    }
}
