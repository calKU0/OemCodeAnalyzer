using System.Collections.ObjectModel;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using OemCodeAnalyzer.App.Services;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Domain;

namespace OemCodeAnalyzer.App.ViewModels;

/// <summary>
/// Lets the user choose one or more XL products for a supplier code: from the products matched by the OEM numbers
/// or from the full XL product list. Pictures of the highlighted product are loaded lazily in the background.
/// </summary>
public sealed partial class ProductPickerViewModel : ObservableObject, IDisposable
{
    private readonly ProductImageCache _imageCache;
    private readonly CancellationTokenSource _lifetime = new();
    private CancellationTokenSource? _imageLoading;
    private IReadOnlyList<BitmapSource> _images = [];
    private int _imageIndex;

    [ObservableProperty]
    private BitmapSource? _image;

    [ObservableProperty]
    private bool _isImageLoading;

    [ObservableProperty]
    private string? _imageCounter;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NextImageCommand), nameof(PreviousImageCommand))]
    private bool _hasManyImages;

    private readonly CodeGroup _group;
    private readonly IXlClient _xl;
    private readonly IProductRepository _products;
    private readonly IDialogService _dialogs;
    private readonly ILogger _logger;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand), nameof(ShowInXlCommand))]
    private CandidateItemViewModel? _selected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConfirmText))]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    private int _checkedCount;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand), nameof(ShowInXlCommand), nameof(AddFromXlCommand))]
    private bool _isWaitingForXl;

    [ObservableProperty]
    private string _waitingText = string.Empty;

    public ProductPickerViewModel(
        CodeGroup group,
        ProductInfo? current,
        IXlClient xl,
        IProductRepository products,
        ProductImageCache images,
        IDialogService dialogs,
        ILogger logger)
    {
        _imageCache = images;
        _group = group;
        _xl = xl;
        _products = products;
        _dialogs = dialogs;
        _logger = logger;

        Candidates = new ObservableCollection<CandidateItemViewModel>(group.Candidates.Select(CreateItem));
        _selected = Candidates.FirstOrDefault(c => c.Product.Id == current?.Id) ?? Candidates.FirstOrDefault();
        _ = LoadImagesAsync(_selected);
    }

    /// <summary>Raised when the window should close; the argument is the dialog result.</summary>
    public event EventHandler<bool>? CloseRequested;

    /// <summary>Raised after a product was added from the XL list - the view selects and focuses it.</summary>
    public event EventHandler<CandidateItemViewModel>? ItemFocusRequested;

    public ObservableCollection<CandidateItemViewModel> Candidates { get; }

    public string Title => _group.SupplierCode.Length > 0 ? $"Kod dostawcy: {_group.SupplierCode}" : "Sprawdzany numer OEM";

    public string OemsText => _group.HasTruncatedCandidates
        ? $"OEM: {_group.OemsText}   ·   pokazano tylko pierwsze {_group.Candidates.Count} pasujące towary - jeśli brak właściwego, dodaj go z listy XL"
        : $"OEM: {_group.OemsText}";

    public string ConfirmText => CheckedCount > 0 ? $"Wybierz zaznaczone ({CheckedCount})" : "Wybierz";

    public bool HasCandidates => Candidates.Count > 0;

    /// <summary>Products chosen by the user (set when the dialog is confirmed).</summary>
    public IReadOnlyList<ProductInfo> Result { get; private set; } = [];

    /// <summary>Checks or unchecks the given items (Space on the highlighted rows).</summary>
    public void ToggleChecked(IReadOnlyCollection<CandidateItemViewModel> items)
    {
        if (items.Count == 0)
        {
            return;
        }

        var check = !items.All(i => i.IsChecked);
        foreach (var item in items)
        {
            item.IsChecked = check;
        }
    }

    /// <summary>Confirms a single product (double click on a row).</summary>
    public void ConfirmSingle(CandidateItemViewModel item)
    {
        if (!IsWaitingForXl)
        {
            Close([item.Product]);
        }
    }

    /// <summary>Checked products, or the highlighted one when nothing is checked.</summary>
    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private void Confirm()
    {
        var chosen = CheckedCount > 0
            ? Candidates.Where(c => c.IsChecked).Select(c => c.Product).ToList()
            : Selected is { } selected ? [selected.Product] : [];

        if (chosen.Count > 0)
        {
            Close(chosen);
        }
    }

    [RelayCommand(CanExecute = nameof(CanShowInXl))]
    private async Task ShowInXlAsync()
    {
        if (Selected is not { } item)
        {
            return;
        }

        await WaitForXlAsync("Karta towaru jest otwarta w Comarch ERP XL", () => _xl.ShowProductAsync(item.Product.Id));
    }

    [RelayCommand(CanExecute = nameof(IsNotWaitingForXl))]
    private async Task AddFromXlAsync()
    {
        int? productId = null;
        await WaitForXlAsync("Lista towarów jest otwarta w Comarch ERP XL - wybierz towar", async () => productId = await _xl.PickProductAsync());
        if (productId is not { } id)
        {
            return;
        }

        var existing = Candidates.FirstOrDefault(c => c.Product.Id == id);
        if (existing is null)
        {
            ProductInfo? product;
            try
            {
                var found = await _products.GetProductsAsync([id]);
                product = found.GetValueOrDefault(id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Loading product {ProductId} failed", id);
                _dialogs.ShowError("Wybór towaru", $"Nie udało się pobrać danych towaru:\n{ex.Message}");
                return;
            }

            if (product is null)
            {
                _dialogs.ShowWarning("Wybór towaru", "Wybrany towar jest archiwalny albo nie istnieje.");
                return;
            }

            existing = CreateItem(_group.AddManualCandidate(product));
            Candidates.Add(existing);
            OnPropertyChanged(nameof(HasCandidates));
        }

        existing.IsChecked = true;
        Selected = existing;
        ItemFocusRequested?.Invoke(this, existing);
    }

    [RelayCommand(CanExecute = nameof(HasManyImages))]
    private void NextImage() => ShowImage(_imageIndex + 1);

    [RelayCommand(CanExecute = nameof(HasManyImages))]
    private void PreviousImage() => ShowImage(_imageIndex - 1);

    /// <summary>Stops loading pictures and drops the references to them (the cache keeps a size limited copy).</summary>
    public void Dispose()
    {
        _lifetime.Cancel();
        _imageLoading?.Cancel();
        _images = [];
        Image = null;
        _lifetime.Dispose();
    }

    partial void OnSelectedChanged(CandidateItemViewModel? value) => _ = LoadImagesAsync(value);

    private async Task LoadImagesAsync(CandidateItemViewModel? candidate)
    {
        _imageLoading?.Cancel();
        _images = [];
        ShowImage(0);

        if (candidate is null || _lifetime.IsCancellationRequested)
        {
            return;
        }

        var productId = candidate.Product.Id;
        var loading = _imageLoading = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        IsImageLoading = true;
        try
        {
            // Short delay so that quickly scrolling through the list does not load every product.
            await Task.Delay(150, loading.Token);
            var decoded = await _imageCache.GetAsync(productId);
            if (!loading.IsCancellationRequested)
            {
                _images = decoded;
                ShowImage(0);
            }
        }
        catch (OperationCanceledException)
        {
            // Another product was selected or the window was closed in the meantime.
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Loading pictures of product {ProductId} failed", productId);
        }
        finally
        {
            if (ReferenceEquals(_imageLoading, loading))
            {
                _imageLoading = null;
                IsImageLoading = false;
            }

            loading.Dispose();
        }
    }

    private void ShowImage(int index)
    {
        if (_images.Count == 0)
        {
            _imageIndex = 0;
            Image = null;
            ImageCounter = null;
            HasManyImages = false;
            return;
        }

        _imageIndex = (index + _images.Count) % _images.Count;
        Image = _images[_imageIndex];
        ImageCounter = $"{_imageIndex + 1} / {_images.Count}";
        HasManyImages = _images.Count > 1;
    }

    private bool CanConfirm() => !IsWaitingForXl && (CheckedCount > 0 || Selected is not null);

    private bool CanShowInXl() => !IsWaitingForXl && Selected is not null;

    private bool IsNotWaitingForXl() => !IsWaitingForXl;

    private async Task WaitForXlAsync(string text, Func<Task> action)
    {
        WaitingText = text;
        IsWaitingForXl = true;
        try
        {
            await action();
        }
        catch (XlApiException ex)
        {
            _dialogs.ShowError("Comarch ERP XL", ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "XL call failed");
            _dialogs.ShowError("Comarch ERP XL", $"Wystąpił błąd: {ex.Message}");
        }
        finally
        {
            IsWaitingForXl = false;
        }
    }

    private CandidateItemViewModel CreateItem(Candidate candidate)
    {
        var item = new CandidateItemViewModel(candidate);
        item.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CandidateItemViewModel.IsChecked))
            {
                CheckedCount = Candidates.Count(c => c.IsChecked);
            }
        };
        return item;
    }

    private void Close(IReadOnlyList<ProductInfo> chosen)
    {
        Result = chosen;
        CloseRequested?.Invoke(this, true);
    }
}
