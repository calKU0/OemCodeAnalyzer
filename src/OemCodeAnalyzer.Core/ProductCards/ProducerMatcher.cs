using OemCodeAnalyzer.Core.Domain;

namespace OemCodeAnalyzer.Core.ProductCards;

/// <summary>
/// Suggests the producer of an OEM number from the brand / application given in the file (e.g. "AGCO" -> "AGCO-PRODUCENT").
/// Only unambiguous, whole-name matches are suggested - the user can always change them.
/// </summary>
public static class ProducerMatcher
{
    private static readonly string[] AcronymSuffixes = ["-PRODUCENT", " PRODUCENT", "_PRODUCENT"];

    public static Contractor? Match(IReadOnlyList<Contractor> producers, string? brand)
    {
        ArgumentNullException.ThrowIfNull(producers);
        var text = brand?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var matches = producers.Where(p => p.Name.Trim().Equals(text, StringComparison.OrdinalIgnoreCase)
                                           || BaseAcronym(p.Acronym).Equals(text, StringComparison.OrdinalIgnoreCase))
                               .Take(2)
                               .ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    private static string BaseAcronym(string acronym)
    {
        var value = acronym.Trim();
        foreach (var suffix in AcronymSuffixes)
        {
            if (value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return value[..^suffix.Length].Trim();
            }
        }

        return value;
    }
}
