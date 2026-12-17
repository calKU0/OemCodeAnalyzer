using OemCodeAnalyzer.Core.Domain;

namespace OemCodeAnalyzer.App.ViewModels;

/// <summary>OEM numbers of a supplier code with their B2B searches (the previous "Wyszukiwania" window).</summary>
public sealed class OemSearchesViewModel(CodeGroup group, int historyDays)
{
    public string Title => $"Kod dostawcy: {(group.SupplierCode.Length > 0 ? group.SupplierCode : "—")}";

    public string Subtitle => $"Wyszukiwania numerów OEM na platformie B2B (liczba klientów, ostatnie {historyDays} dni)   ·   Razem: {group.TotalSearches}";

    public IReadOnlyList<OemEntry> Oems { get; } = [.. group.Oems.OrderByDescending(o => o.Searches)];
}
