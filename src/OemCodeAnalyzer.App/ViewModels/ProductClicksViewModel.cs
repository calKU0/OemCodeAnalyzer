using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Domain;

namespace OemCodeAnalyzer.App.ViewModels;

/// <summary>Clicks of a product card on the B2B platform (the old "details" window). Loaded in the background.</summary>
public sealed partial class ProductClicksViewModel(
    ProductInfo product,
    IProductRepository products,
    TimeProvider timeProvider,
    int historyDays,
    ILogger logger) : ObservableObject
{
    [ObservableProperty]
    private bool _isLoading = true;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private IReadOnlyList<ProductClick> _clicks = [];

    [ObservableProperty]
    private ProductClickSummary? _summary;

    public ProductInfo Product { get; } = product;

    public string Subtitle => $"Kliknięcia karty towaru na platformie B2B - ostatnie {historyDays} dni";

    public bool IsEmpty => !IsLoading && Error is null && Clicks.Count == 0;

    public string TopPhraseText => Summary?.TopPhrase is { } phrase ? $"{phrase}  ({Summary.TopPhraseCount}×)" : "brak danych";

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            var since = timeProvider.GetLocalNow().DateTime.AddDays(-historyDays);
            var clicks = await products.GetProductClicksAsync(Product.Id, since, cancellationToken);
            Clicks = clicks;
            Summary = ProductClickSummary.From(clicks);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Loading clicks of product {ProductId} failed", Product.Id);
            Error = $"Nie udało się pobrać danych: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(TopPhraseText));
        }
    }
}
