using System.Text;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Text;

namespace OemCodeAnalyzer.Core.Matching;

/// <summary>
/// Immutable in-memory index of the OEM numbers of all active products.
/// </summary>
/// <remarks>
/// <para>
/// The previous version ran a query with <c>LIKE '%oem%'</c> on CDN.OEM and dbo.TwrKodyOem (full table scans),
/// plus a scan of all purchase documents, for every row of the file. Loading the OEM texts once and searching them
/// in memory is orders of magnitude faster.
/// </para>
/// <para>
/// Texts are stored in a few large strings ("segments") separated by a control character, so a search is a single
/// vectorized <see cref="string.IndexOf(string, int, StringComparison)"/> over each segment. Segments are limited in size
/// to avoid huge allocations in the 32-bit process. Comparison is case-insensitive, like the SQL collation.
/// </para>
/// </remarks>
public sealed class OemSearchIndex
{
    internal const int DefaultSegmentLength = 1 << 20;

    /// <summary>Separates texts. It is a control character, so it never occurs in a prepared search term.</summary>
    private const char Separator = '\u001F';

    private readonly Segment[] _segments;

    public OemSearchIndex(IEnumerable<OemIndexEntry> entries, DateTimeOffset builtAt)
        : this(entries, builtAt, DefaultSegmentLength)
    {
    }

    internal OemSearchIndex(IEnumerable<OemIndexEntry> entries, DateTimeOffset builtAt, int segmentLength)
    {
        ArgumentNullException.ThrowIfNull(entries);

        // All texts of one product are kept together, so each product is found at most once per segment scan.
        var textsByProduct = new Dictionary<int, List<string>>();
        foreach (var entry in entries)
        {
            var text = Prepare(entry.Text);
            if (text.Length == 0)
            {
                continue;
            }

            if (!textsByProduct.TryGetValue(entry.ProductId, out var texts))
            {
                textsByProduct[entry.ProductId] = texts = [];
            }

            if (!texts.Contains(text))
            {
                texts.Add(text);
            }
        }

        var segments = new List<Segment>();
        var builder = new StringBuilder(Math.Min(segmentLength, 1 << 16));
        var starts = new List<int>();
        var ids = new List<int>();

        foreach (var (productId, texts) in textsByProduct.OrderBy(p => p.Key))
        {
            var combined = string.Join(Separator, texts);
            if (builder.Length > 0 && builder.Length + combined.Length + 1 > segmentLength)
            {
                segments.Add(new Segment(builder.ToString(), [.. starts], [.. ids]));
                builder.Clear();
                starts.Clear();
                ids.Clear();
            }

            starts.Add(builder.Length);
            ids.Add(productId);
            builder.Append(combined).Append(Separator);
        }

        if (ids.Count > 0)
        {
            segments.Add(new Segment(builder.ToString(), [.. starts], [.. ids]));
        }

        _segments = [.. segments];
        ProductCount = textsByProduct.Count;
        BuiltAt = builtAt;
    }

    public DateTimeOffset BuiltAt { get; }

    /// <summary>Number of products with at least one OEM text.</summary>
    public int ProductCount { get; }

    internal int SegmentCount => _segments.Length;

    /// <summary>
    /// Returns ids of the products whose OEM texts contain <paramref name="term"/> (at most <paramref name="maxResults"/>).
    /// </summary>
    public IReadOnlyList<int> Find(string term, int maxResults = int.MaxValue)
    {
        var needle = Prepare(term);
        if (needle.Length == 0 || maxResults <= 0)
        {
            return [];
        }

        var result = new List<int>();
        foreach (var segment in _segments)
        {
            var text = segment.Text;
            var position = 0;
            while (position < text.Length && (position = text.IndexOf(needle, position, StringComparison.Ordinal)) >= 0)
            {
                var entry = Array.BinarySearch(segment.Starts, position);
                if (entry < 0)
                {
                    entry = ~entry - 1;
                }

                result.Add(segment.ProductIds[entry]);
                if (result.Count >= maxResults)
                {
                    return result;
                }

                // The product is already found - continue with the next one.
                position = entry + 1 < segment.Starts.Length ? segment.Starts[entry + 1] : text.Length;
            }
        }

        return result;
    }

    /// <summary>Brings text to the canonical form used for comparisons.</summary>
    internal static string Prepare(string? value) => TextNormalizer.Clean(value).ToUpperInvariant();

    private sealed record Segment(string Text, int[] Starts, int[] ProductIds);
}
