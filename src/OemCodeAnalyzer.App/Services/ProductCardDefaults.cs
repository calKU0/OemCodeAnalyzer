using OemCodeAnalyzer.Core.Domain;

namespace OemCodeAnalyzer.App.Services;

/// <summary>
/// Values remembered between new product cards in one session - cards for one supplier file usually share
/// the supplier, currency and often the group.
/// </summary>
public sealed class ProductCardDefaults
{
    public Contractor? Supplier { get; set; }

    public string? Currency { get; set; }

    public ProductGroup? Group { get; set; }

    public string ProducerSearch { get; set; } = string.Empty;
}
