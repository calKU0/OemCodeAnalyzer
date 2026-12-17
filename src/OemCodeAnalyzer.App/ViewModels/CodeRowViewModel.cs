using System.Globalization;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using OemCodeAnalyzer.Core.Domain;

namespace OemCodeAnalyzer.App.ViewModels;

/// <summary>
/// Grid row: a supplier code (its <see cref="CodeGroup"/>) with the XL product assigned to it.
/// When the user assigns several products to one supplier code, every product gets its own row sharing the group.
/// </summary>
public sealed partial class CodeRowViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(State), nameof(HasProduct), nameof(ProductCodeText), nameof(ProductName), nameof(LastSupplier),
        nameof(Stock), nameof(LastPurchasePrice), nameof(Currency), nameof(ProductTooltip), nameof(OrderedQuantity), nameof(OrderedTooltip))]
    private ProductInfo? _product;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(State), nameof(CanResetChoice), nameof(ProductTooltip))]
    private bool _isManual;

    /// <summary>Picture of the assigned product shown in the product tooltip (loaded on demand, released when it closes).</summary>
    [ObservableProperty]
    private BitmapSource? _previewImage;

    /// <summary>"Loading…" / "No picture" text shown in the tooltip instead of the picture.</summary>
    [ObservableProperty]
    private string? _previewText;

    private int? _previewProductId;

    public CodeRowViewModel(CodeGroup group, ProductInfo? product = null, bool isManual = false, bool isExtra = false)
    {
        ArgumentNullException.ThrowIfNull(group);
        Group = group;
        IsExtra = isExtra;

        if (product is not null)
        {
            _product = product;
            _isManual = isManual;
        }
        else
        {
            _product = DefaultProduct(group);
        }
    }

    public CodeGroup Group { get; }

    /// <summary>Additional row created for another product chosen for the same supplier code.</summary>
    public bool IsExtra { get; }

    public RowState State => Product is not null
        ? IsManual ? RowState.Manual : RowState.Automatic
        : CandidateCount > 0 ? RowState.Ambiguous : RowState.NotFound;

    public bool HasProduct => Product is not null;

    public bool CanResetChoice => IsManual || IsExtra;

    public int CandidateCount => Group.Candidates.Count;

    public string SupplierCode => Group.SupplierCode.Length > 0 ? Group.SupplierCode : "—";

    public string ProductCodeText => Product?.Code ?? (CandidateCount > 0 ? $"Wybierz ({CandidateCountText})" : "Brak w XL");

    /// <summary>Number of candidates; "300+" when the search was cut at the limit.</summary>
    public string CandidateCountText => Group.HasTruncatedCandidates ? $"{CandidateCount}+" : CandidateCount.ToString(CultureInfo.CurrentCulture);

    public string ProductName => Product?.Name ?? string.Empty;

    public string LastSupplier => Product?.LastSupplier ?? string.Empty;

    public decimal? Stock => Product?.Stock;

    /// <summary>Quantity still to be delivered on active purchase orders (ZZ); empty when nothing is ordered.</summary>
    public decimal? OrderedQuantity => Product is { OrderedQuantity: > 0 } product ? product.OrderedQuantity : null;

    /// <summary>The active purchase orders of the product (tooltip of the ZZ column).</summary>
    public string? OrderedTooltip => OrderedTooltipText(Product);

    internal static string? OrderedTooltipText(ProductInfo? product) => product is { OrderedQuantity: > 0 }
        ? $"Zamówione u dostawców - aktywne ZZ (zatwierdzone i w realizacji):\n{product.OrderedDocuments}"
        : null;

    public decimal? PurchasePrice => Group.PurchasePrice;

    /// <summary>Price from the file: formatted number, or the text from the file when it is not a number.</summary>
    public string PurchasePriceText => Group.PurchasePrice?.ToString(Formats.Price, CultureInfo.CurrentCulture) ?? Group.PurchasePriceText;

    public decimal? LastPurchasePrice => Product?.LastPurchasePrice;

    public string Currency => Product?.Currency ?? string.Empty;

    public string OemsText => Group.OemsText;

    public string OemSearchesText => Group.OemSearchesText;

    public string ApplicationText => Group.ApplicationText;

    public int Searches => Group.TotalSearches;

    public string ProductTooltip => State switch
    {
        RowState.Automatic => "Jedyny towar znaleziony dla numerów OEM - przypisany automatycznie.\nEnter / kliknięcie - zmień",
        RowState.Manual => "Towar wybrany ręcznie.\nEnter / kliknięcie - zmień,  Ctrl+Z - cofnij wybór",
        RowState.Ambiguous => Group.HasTruncatedCandidates
            ? $"Numer OEM pasuje do ponad {CandidateCount} towarów - pokazano tylko pierwsze {CandidateCount}, właściwego może wśród nich nie być.\nKliknij lub naciśnij Enter, aby wybrać (albo dodaj towar z listy XL)"
            : $"Znaleziono {CandidateCount} towarów - kliknij lub naciśnij Enter, aby wybrać",
        _ => "Nie znaleziono towaru dla żadnego numeru OEM.\nKliknij lub naciśnij Enter, aby wybrać towar z listy XL,\nF7 - załóż nową kartę towaru",
    };

    /// <summary>
    /// Prepares the tooltip for loading the picture; returns the id of the product whose picture should be loaded,
    /// or null when it is already loaded (or there is no product).
    /// </summary>
    public int? BeginPreview()
    {
        if (Product is not { } product || _previewProductId == product.Id)
        {
            return null;
        }

        _previewProductId = product.Id;
        PreviewImage = null;
        PreviewText = "Wczytywanie zdjęcia…";
        return product.Id;
    }

    /// <summary>Drops the reference to the picture (memory) - it comes back from the cache on the next hover.</summary>
    public void ReleasePreview()
    {
        _previewProductId = null;
        PreviewImage = null;
        PreviewText = null;
    }

    public void SetPreview(int productId, BitmapSource? image, int count)
    {
        if (Product?.Id != productId || _previewProductId != productId)
        {
            return; // the product was changed or the tooltip closed in the meantime
        }

        PreviewImage = image;
        PreviewText = image is null ? "Brak zdjęcia" : null;
        PreviewCountText = count > 1 ? $"+{count - 1} zdj. w oknie wyboru (Enter)" : null;
    }

    /// <summary>Hint shown under the picture when the product has more pictures.</summary>
    [ObservableProperty]
    private string? _previewCountText;

    partial void OnProductChanged(ProductInfo? value)
    {
        ReleasePreview();
        PreviewCountText = null;
    }

    public void Assign(ProductInfo product, bool manual)
    {
        ArgumentNullException.ThrowIfNull(product);
        Product = product;
        IsManual = manual;
    }

    /// <summary>Restores the automatic state (the only candidate, or nothing when there are several).</summary>
    public void ResetChoice()
    {
        Product = DefaultProduct(Group);
        IsManual = false;
    }

    /// <summary>Refreshes values depending on the candidates of the group (after a product was added from the XL list).</summary>
    public void NotifyCandidatesChanged()
    {
        OnPropertyChanged(nameof(CandidateCount));
        OnPropertyChanged(nameof(CandidateCountText));
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(ProductCodeText));
        OnPropertyChanged(nameof(ProductTooltip));
    }

    public bool Matches(string text) =>
        Contains(Group.SupplierCode, text)
        || Contains(Product?.Code, text)
        || Contains(Product?.Name, text)
        || Contains(Group.OemsText, text)
        || Contains(Group.ApplicationText, text)
        || Contains(Product?.LastSupplier, text);

    private static bool Contains(string? value, string text) =>
        value is not null && value.Contains(text, StringComparison.CurrentCultureIgnoreCase);

    private static ProductInfo? DefaultProduct(CodeGroup group) =>
        group.Candidates.Count == 1 ? group.Candidates[0].Product : null;
}
