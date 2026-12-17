using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using OemCodeAnalyzer.App.Common;
using OemCodeAnalyzer.App.Services;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Analysis;
using OemCodeAnalyzer.Core.Domain;
using OemCodeAnalyzer.Core.Export;
using OemCodeAnalyzer.Core.Matching;
using OemCodeAnalyzer.Core.Text;

namespace OemCodeAnalyzer.App.ViewModels;

/// <summary>
/// Main screen: load a file with supplier codes and OEM numbers -> review the matched XL products,
/// choose products where several were found -> export the result to Excel.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly ISessionService _session;
    private readonly ISourceFileReader _fileReader;
    private readonly CodeAnalyzer _analyzer;
    private readonly OemIndexProvider _oemIndex;
    private readonly IProductRepository _products;
    private readonly IXlClient _xl;
    private readonly IAnalysisExporter _exporter;
    private readonly IDialogService _dialogs;
    private readonly CreateProductViewModelFactory _createProduct;
    private readonly AnalysisOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<MainViewModel> _logger;
    private readonly ProductImageCache _images;

    private CancellationTokenSource? _busyCancellation;

    [ObservableProperty]
    private string _operatorName = "—";

    [ObservableProperty]
    private string _databaseName = "—";

    [ObservableProperty]
    private bool _isSessionReady;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string? _busyMessage;

    [ObservableProperty]
    private string? _busyDetail;

    [ObservableProperty]
    private double _busyPercent;

    [ObservableProperty]
    private bool _isBusyIndeterminate = true;

    [ObservableProperty]
    private bool _canCancelBusy;

    [ObservableProperty]
    private bool _isWaitingForXl;

    [ObservableProperty]
    private string _statusText = "Uruchamianie…";

    /// <summary>Short information about background work shown in the status bar.</summary>
    [ObservableProperty]
    private string? _backgroundStatus;

    [ObservableProperty]
    private RowFilter _filter = RowFilter.All;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private CodeRowViewModel? _selectedRow;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckOemCommand))]
    private string _oemToCheck = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Subtitle))]
    private string? _fileName;

    [ObservableProperty]
    private int _totalCount;

    [ObservableProperty]
    private int _assignedCount;

    [ObservableProperty]
    private int _ambiguousCount;

    [ObservableProperty]
    private int _notFoundCount;

    public MainViewModel(
        ISessionService session,
        ISourceFileReader fileReader,
        CodeAnalyzer analyzer,
        OemIndexProvider oemIndex,
        IProductRepository products,
        IXlClient xl,
        IAnalysisExporter exporter,
        IDialogService dialogs,
        CreateProductViewModelFactory createProduct,
        AnalysisOptions options,
        TimeProvider timeProvider,
        ProductImageCache images,
        ILogger<MainViewModel> logger)
    {
        _images = images;
        _session = session;
        _fileReader = fileReader;
        _analyzer = analyzer;
        _oemIndex = oemIndex;
        _products = products;
        _xl = xl;
        _exporter = exporter;
        _dialogs = dialogs;
        _createProduct = createProduct;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;

        RowsView = CollectionViewSource.GetDefaultView(Rows);
        RowsView.Filter = FilterRow;
        SetDefaultSort();
    }

    public BulkObservableCollection<CodeRowViewModel> Rows { get; } = [];

    public ICollectionView RowsView { get; }

    public ObservableCollection<Notification> Notifications { get; } = [];

    /// <summary>Raised when a row should be selected and focused (after choosing a product, deleting, adding a row).</summary>
    public event EventHandler<CodeRowViewModel>? RowFocusRequested;

    /// <summary>Raised when the sorting was changed by the view model - the view updates the column headers.</summary>
    public event EventHandler? SortChanged;

    public bool HasRows => Rows.Count > 0;

    public string Subtitle => FileName is null
        ? HasRows ? "Sprawdzane numery OEM" : "Wczytaj plik Excel z kodami dostawcy i numerami OEM"
        : $"{FileName}   ·   {Plural.Format(TotalCount, "pozycja", "pozycje", "pozycji")}";

    public string FileFilter => _fileReader.FileFilter;

    private bool CanWork => IsSessionReady && !IsBusy && !IsWaitingForXl;

    /// <summary>Logs in to XL. Returns false when the application cannot work and should close.</summary>
    public async Task<bool> InitializeAsync()
    {
        StartBusy("Logowanie do Comarch ERP XL…", cancellable: false);
        BusyDetail = "Jeśli pojawi się okno logowania XL, zaloguj się w nim.";
        try
        {
            var session = await _session.StartAsync();
            OperatorName = session.Operator.Length > 0 ? session.Operator : "—";
            DatabaseName = session.Database;
            IsSessionReady = true;
            StatusText = "Gotowe. Wczytaj plik Excel (Ctrl+O) albo sprawdź pojedynczy numer OEM (Ctrl+K).";
            _ = WarmUpOemIndexAsync();
            return true;
        }
        catch (XlApiException ex)
        {
            _dialogs.ShowError("Logowanie", $"{ex.Message}\n\nProgram zostanie zamknięty.");
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Starting the session failed");
            _dialogs.ShowError("Połączenie z bazą", $"Nie udało się połączyć z bazą danych Comarch ERP XL:\n{ex.Message}\n\nProgram zostanie zamknięty.");
            return false;
        }
        finally
        {
            StopBusy();
        }
    }

    /// <summary>Loads a file dropped on the window.</summary>
    public async Task LoadDroppedFileAsync(string path)
    {
        if (!CanWork)
        {
            return;
        }

        if (!_fileReader.CanRead(path))
        {
            _dialogs.ShowWarning("Wczytywanie pliku", $"Nieobsługiwany typ pliku: {Path.GetFileName(path)}\nObsługiwane są arkusze Excel (.xlsx, .xlsm, .xls, .xlsb) i pliki .csv.");
            return;
        }

        await LoadFileAsync(path);
    }

    /// <summary>The overlay covers the window during long operations and while an XL window is open.</summary>
    public bool IsOverlayVisible => IsBusy || IsWaitingForXl;

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(IsOverlayVisible));
        RefreshCommands();
    }

    partial void OnIsSessionReadyChanged(bool value) => RefreshCommands();

    partial void OnIsWaitingForXlChanged(bool value)
    {
        OnPropertyChanged(nameof(IsOverlayVisible));
        RefreshCommands();
    }

    partial void OnFilterChanged(RowFilter value) => RowsView.Refresh();

    partial void OnSearchTextChanged(string value) => RowsView.Refresh();

    // ===================== File =====================

    [RelayCommand(CanExecute = nameof(CanWork))]
    private async Task LoadFile()
    {
        if (!ConfirmReplace())
        {
            return;
        }

        var path = _dialogs.PickFileToOpen("Wybierz plik z kodami dostawcy", _fileReader.FileFilter);
        if (path is not null)
        {
            await LoadFileAsync(path, confirmed: true);
        }
    }

    private async Task LoadFileAsync(string path, bool confirmed = false)
    {
        if (!confirmed && !ConfirmReplace())
        {
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        SourceFile? file = null;
        IReadOnlyList<CodeGroup> groups = [];
        var progress = new Progress<AnalysisProgress>(ShowProgress);

        var completed = await RunBusyAsync("Wczytywanie pliku…", "Wczytywanie pliku", async cancellationToken =>
        {
            file = await _fileReader.ReadAsync(path, cancellationToken);
            groups = await _analyzer.AnalyzeAsync(file.Rows, progress, cancellationToken);
        });

        if (!completed || file is null)
        {
            return;
        }

        Notifications.Clear();
        Filter = RowFilter.All;
        SearchText = string.Empty;
        SetDefaultSort();
        Rows.ReplaceAll(groups.Select(g => new CodeRowViewModel(g)));
        FileName = file.FileName;
        UpdateCounts();

        if (file.Rows.Count == 0)
        {
            Notify(NotificationSeverity.Warning, "Plik nie zawiera żadnego wiersza z kodem dostawcy i numerem OEM (pierwsze dwie kolumny tabeli).");
        }
        else
        {
            Notify(NotificationSeverity.Success,
                $"Wczytano {Plural.Rows(file.Rows.Count)} ({Plural.Format(groups.Count, "kod dostawcy", "kody dostawcy", "kodów dostawcy")}) " +
                $"w {stopwatch.Elapsed.TotalSeconds:0.0} s.   Przypisane: {AssignedCount}   ·   do wyboru: {AmbiguousCount}   ·   brak w XL: {NotFoundCount}");
        }

        if (file.IncompleteRows.Count > 0)
        {
            var numbers = string.Join(", ", file.IncompleteRows.Take(15)) + (file.IncompleteRows.Count > 15 ? "…" : string.Empty);
            Notify(NotificationSeverity.Warning,
                $"Pominięto {Plural.Rows(file.IncompleteRows.Count)} bez kodu dostawcy lub numeru OEM (wiersze: {numbers}).");
        }

        StatusText = $"Wczytano plik {file.FileName}";
        if (RowsView.Cast<CodeRowViewModel>().FirstOrDefault() is { } first)
        {
            RowFocusRequested?.Invoke(this, first);
        }
    }

    private void ShowProgress(AnalysisProgress progress)
    {
        (BusyMessage, BusyDetail) = progress.Stage switch
        {
            AnalysisStage.ReadingFile => ("Wczytywanie pliku…", null),
            AnalysisStage.LoadingIndex => ("Przygotowywanie indeksu numerów OEM…", "Pierwsze wczytanie po uruchomieniu programu trwa kilka sekund."),
            AnalysisStage.Searching => ("Wyszukiwanie numerów OEM…", progress.Total > 0 ? $"{progress.Done} z {progress.Total}" : null),
            AnalysisStage.LoadingDetails => ("Pobieranie danych towarów i statystyk wyszukiwań…", null),
            _ => (BusyMessage, BusyDetail),
        };

        IsBusyIndeterminate = progress.Total == 0;
        BusyPercent = progress.Total == 0 ? 0 : 100d * progress.Done / progress.Total;
    }

    [RelayCommand(CanExecute = nameof(CanCheckOem))]
    private async Task CheckOem()
    {
        var code = CellText.ToCode(OemToCheck);
        if (code.Length == 0)
        {
            return;
        }

        IReadOnlyList<CodeGroup> groups = [];
        var completed = await RunBusyAsync($"Sprawdzanie numeru OEM {code}…", "Sprawdzanie numeru OEM", async cancellationToken =>
            groups = await _analyzer.AnalyzeAsync([new SourceRow(0, string.Empty, code, null, string.Empty, string.Empty)], null, cancellationToken));

        if (!completed || groups.Count == 0)
        {
            return;
        }

        // Checked numbers are listed in the order they were typed (at the end), not jumping to a sorted position.
        ClearSort();
        var row = new CodeRowViewModel(groups[0]);
        Rows.Add(row);
        UpdateCounts();
        if (!FilterRow(row))
        {
            Filter = RowFilter.All;
            SearchText = string.Empty;
        }

        OemToCheck = string.Empty;
        StatusText = $"OEM {code}: znaleziono {Plural.Products(row.CandidateCount)}, wyszukiwania: {row.Searches}";
        RowFocusRequested?.Invoke(this, row);
    }

    /// <summary>Most searched first - the order of a loaded file.</summary>
    private void SetDefaultSort()
    {
        using (RowsView.DeferRefresh())
        {
            RowsView.SortDescriptions.Clear();
            RowsView.SortDescriptions.Add(new SortDescription(nameof(CodeRowViewModel.Searches), ListSortDirection.Descending));
        }

        SortChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>No sorting: rows in the order they were added (file order, then the checked numbers).</summary>
    private void ClearSort()
    {
        if (RowsView.SortDescriptions.Count > 0)
        {
            RowsView.SortDescriptions.Clear();
            SortChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private bool CanCheckOem() => CanWork && !string.IsNullOrWhiteSpace(OemToCheck);

    [RelayCommand]
    private void CancelBusy() => _busyCancellation?.Cancel();

    [RelayCommand(CanExecute = nameof(CanWorkWithRows))]
    private void Clear()
    {
        if (!_dialogs.Confirm("Wyczyść", "Czy na pewno chcesz usunąć wszystkie wczytane dane?"))
        {
            return;
        }

        Rows.Clear();
        Notifications.Clear();
        FileName = null;
        UpdateCounts();
        StatusText = "Wyczyszczono dane.";
    }

    // ===================== Rows =====================

    [RelayCommand(CanExecute = nameof(CanUseRow))]
    private void ChooseProduct(CodeRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        using var picker = new ProductPickerViewModel(row.Group, row.Product, _xl, _products, _images, _dialogs, _logger);
        var confirmed = _dialogs.ShowProductPicker(picker);

        // Products may have been added from the XL list even when the dialog was cancelled.
        NotifyGroupChanged(row.Group);

        if (!confirmed || picker.Result.Count == 0)
        {
            return;
        }

        ApplyChoice(row, picker.Result);
        StatusText = picker.Result.Count == 1
            ? $"Kod dostawcy {row.SupplierCode}: wybrano {picker.Result[0].Code}"
            : $"Kod dostawcy {row.SupplierCode}: wybrano {Plural.Products(picker.Result.Count)}";

        // Move on to the next supplier code that still needs a choice.
        var visible = RowsView.Cast<CodeRowViewModel>().ToList();
        var next = visible.Skip(visible.IndexOf(row) + 1).FirstOrDefault(r => r.State == RowState.Ambiguous);
        RowFocusRequested?.Invoke(this, next ?? row);
    }

    /// <summary>Loads the picture of the row's product when its tooltip opens.</summary>
    [RelayCommand]
    private async Task LoadPreviewAsync(CodeRowViewModel? row)
    {
        if (row?.BeginPreview() is not { } productId)
        {
            return;
        }

        var images = await _images.GetAsync(productId);
        row.SetPreview(productId, images.Count > 0 ? images[0] : null, images.Count);
    }

    [RelayCommand(CanExecute = nameof(CanUseRow))]
    private async Task PickFromXl(CodeRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        int? productId = null;
        await WaitForXlAsync("Lista towarów jest otwarta w Comarch ERP XL - wybierz towar", async () => productId = await _xl.PickProductAsync());
        if (productId is not { } id)
        {
            return;
        }

        ProductInfo? product = null;
        var completed = await RunBusyAsync("Pobieranie danych towaru…", "Wybór towaru", async cancellationToken =>
            product = (await _products.GetProductsAsync([id], cancellationToken)).GetValueOrDefault(id));
        if (!completed)
        {
            return;
        }

        if (product is null)
        {
            _dialogs.ShowWarning("Wybór towaru", "Wybrany towar jest archiwalny albo nie istnieje.");
            return;
        }

        row.Group.AddManualCandidate(product);
        NotifyGroupChanged(row.Group);
        ApplyChoice(row, [product]);
        StatusText = $"Kod dostawcy {row.SupplierCode}: wybrano {product.Code} z listy XL";
        RowFocusRequested?.Invoke(this, row);
    }

    /// <summary>Creates a new XL product card for the supplier code and assigns it to the row (the previous "Dodaj towar").</summary>
    [RelayCommand(CanExecute = nameof(CanCreateProduct))]
    private void CreateProduct(CodeRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        var viewModel = _createProduct.Create(row.Group);
        if (!_dialogs.ShowCreateProduct(viewModel) || viewModel.Result is not { } result)
        {
            return;
        }

        row.Group.AddManualCandidate(result.Product);
        NotifyGroupChanged(row.Group);
        ApplyChoice(row, [result.Product]);

        // The OEM index was invalidated - reload it in the background, so the next file is analysed quickly.
        _ = WarmUpOemIndexAsync();

        StatusText = $"Kod dostawcy {row.SupplierCode}: założono kartę {result.Product.Code}";
        Notify(NotificationSeverity.Success, $"Założono kartę towaru {result.Product.Code} dla kodu dostawcy {row.SupplierCode}.");
        foreach (var warning in result.Warnings)
        {
            Notify(NotificationSeverity.Warning, $"{result.Product.Code}: {warning}");
        }

        RowFocusRequested?.Invoke(this, row);
    }

    private bool CanCreateProduct(CodeRowViewModel? row) => CanWork && row is not null && row.Group.SupplierCode.Length > 0;

    [RelayCommand(CanExecute = nameof(CanUseRowProduct))]
    private async Task ShowInXl(CodeRowViewModel? row)
    {
        if (row?.Product is { } product)
        {
            await WaitForXlAsync("Karta towaru jest otwarta w Comarch ERP XL", () => _xl.ShowProductAsync(product.Id));
        }
    }

    [RelayCommand(CanExecute = nameof(CanUseRowProduct))]
    private void ShowClicks(CodeRowViewModel? row)
    {
        if (row?.Product is { } product)
        {
            _dialogs.ShowProductClicks(new ProductClicksViewModel(product, _products, _timeProvider, _options.ClickHistoryDays, _logger));
        }
    }

    [RelayCommand(CanExecute = nameof(CanUseRow))]
    private void ShowSearches(CodeRowViewModel? row)
    {
        if (row is not null)
        {
            _dialogs.ShowOemSearches(new OemSearchesViewModel(row.Group, _options.SearchHistoryDays));
        }
    }

    [RelayCommand(CanExecute = nameof(CanResetChoice))]
    private void ResetChoice(CodeRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        if (row.IsExtra)
        {
            RemoveRows([row]);
            StatusText = $"Usunięto dodatkowy towar kodu dostawcy {row.SupplierCode}";
            return;
        }

        row.ResetChoice();
        UpdateCounts();
        StatusText = $"Kod dostawcy {row.SupplierCode}: cofnięto wybór towaru";
        RowFocusRequested?.Invoke(this, row);
    }

    private bool CanResetChoice(CodeRowViewModel? row) => CanWork && row is { CanResetChoice: true };

    /// <summary>Deletes the highlighted rows (Del).</summary>
    public void DeleteRows(IReadOnlyList<CodeRowViewModel> rows)
    {
        if (!CanWork || rows.Count == 0)
        {
            return;
        }

        if (rows.Count > 1 && !_dialogs.Confirm("Usuń wiersze", $"Czy na pewno usunąć zaznaczone wiersze ({rows.Count})?"))
        {
            return;
        }

        RemoveRows(rows);
        StatusText = $"Usunięto {Plural.Rows(rows.Count)}";
    }

    /// <summary>
    /// For every supplier code with several candidates and no choice yet, assigns all candidates
    /// (the first one in the row, the others in new rows) - the old "merge codes" button.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanWorkWithRows))]
    private void AssignAll()
    {
        var ambiguous = Rows.Where(r => r.State == RowState.Ambiguous).ToList();
        if (ambiguous.Count == 0)
        {
            _dialogs.ShowInfo("Przypisz wszystkie", "Nie ma pozycji do wyboru.");
            return;
        }

        var products = ambiguous.Sum(r => r.CandidateCount);
        if (!_dialogs.Confirm("Przypisz wszystkie",
                $"Do {Plural.Format(ambiguous.Count, "pozycji", "pozycji", "pozycji")} do wyboru zostaną przypisane wszystkie znalezione towary " +
                $"({Plural.Products(products)}) - każdy towar w osobnym wierszu.\n\nKontynuować?"))
        {
            return;
        }

        var ambiguousSet = ambiguous.ToHashSet();
        var assignedByGroup = Rows.Where(r => r.Product is not null)
                                  .GroupBy(r => r.Group)
                                  .ToDictionary(g => g.Key, g => g.Select(r => r.Product!.Id).ToHashSet());
        var result = new List<CodeRowViewModel>(Rows.Count + products);
        foreach (var row in Rows)
        {
            result.Add(row);
            if (ambiguousSet.Contains(row))
            {
                var taken = assignedByGroup.GetValueOrDefault(row.Group) ?? [];
                result.AddRange(Assign(row, [.. row.Group.Candidates.Select(c => c.Product)], taken));
            }
        }

        Rows.ReplaceAll(result);
        UpdateCounts();
        StatusText = $"Przypisano {Plural.Products(products)} do {ambiguous.Count} kodów dostawcy";
    }

    // ===================== Export =====================

    [RelayCommand(CanExecute = nameof(CanWorkWithRows))]
    private async Task Export()
    {
        var rows = RowsView.Cast<CodeRowViewModel>().Select(ToExportRow).ToList();
        if (rows.Count == 0)
        {
            _dialogs.ShowInfo("Eksport", "Brak wierszy do eksportu - zmień filtr lub wyszukiwanie.");
            return;
        }

        var baseName = FileName is null ? "kodow" : Path.GetFileNameWithoutExtension(FileName);
        var defaultName = string.Concat($"Analiza_{baseName}_{_timeProvider.GetLocalNow():yyyyMMdd_HHmm}{_exporter.DefaultExtension}"
            .Split(Path.GetInvalidFileNameChars()));
        var path = _dialogs.PickFileToSave("Eksport do Excela", _exporter.FileFilter, defaultName);
        if (path is null)
        {
            return;
        }

        var completed = await RunBusyAsync($"Eksportowanie {Plural.Rows(rows.Count)} do Excela…", "Eksport",
            cancellationToken => _exporter.ExportAsync(path, rows, cancellationToken));
        if (!completed)
        {
            return;
        }

        StatusText = $"Wyeksportowano {Plural.Rows(rows.Count)} do pliku {Path.GetFileName(path)}";
        try
        {
            _dialogs.OpenWithShell(path);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Opening the exported file failed");
            Notify(NotificationSeverity.Info, $"Zapisano plik: {path}");
        }
    }

    private static ExportRow ToExportRow(CodeRowViewModel row) => new()
    {
        Status = row.State switch
        {
            RowState.Automatic => "Automatycznie",
            RowState.Manual => "Ręcznie",
            RowState.Ambiguous => "Do wyboru",
            _ => "Brak w XL",
        },
        ProductCode = row.Product?.Code ?? string.Empty,
        ProductName = row.ProductName,
        SupplierCode = row.Group.SupplierCode,
        LastSupplier = row.LastSupplier,
        Stock = row.Stock,
        Ordered = row.OrderedQuantity,
        PurchasePrice = row.Group.PurchasePrice,
        PurchasePriceText = row.Group.PurchasePriceText,
        LastPurchasePrice = row.LastPurchasePrice,
        Currency = row.Currency,
        Oems = row.OemsText,
        OemSearches = row.OemSearchesText,
        Application = row.ApplicationText,
        Searches = row.Searches,
        CandidateCount = row.CandidateCount,
        ProductId = row.Product?.Id,
    };

    [RelayCommand]
    private void DismissNotification(Notification? notification)
    {
        if (notification is not null)
        {
            Notifications.Remove(notification);
        }
    }

    // ===================== Helpers =====================

    private bool CanWorkWithRows() => CanWork && HasRows;

    private bool CanUseRow(CodeRowViewModel? row) => CanWork && row is not null;

    private bool CanUseRowProduct(CodeRowViewModel? row) => CanWork && row?.Product is not null;

    private bool ConfirmReplace() =>
        !HasRows || _dialogs.Confirm("Wczytaj plik", "Wczytanie nowego pliku zastąpi bieżące dane.\nCzy na pewno chcesz kontynuować?");

    private void ApplyChoice(CodeRowViewModel row, IReadOnlyList<ProductInfo> products)
    {
        var taken = Rows.Where(r => r.Group == row.Group && r != row && r.Product is not null)
                        .Select(r => r.Product!.Id)
                        .ToHashSet();

        var index = Rows.IndexOf(row);
        foreach (var extra in Assign(row, products, taken))
        {
            Rows.Insert(++index, extra);
        }

        UpdateCounts();
    }

    /// <summary>Assigns the first product to the row; returns new rows for the other products not assigned yet.</summary>
    private static List<CodeRowViewModel> Assign(CodeRowViewModel row, IReadOnlyList<ProductInfo> products, HashSet<int> taken)
    {
        var extras = new List<CodeRowViewModel>();
        if (products.Count == 0)
        {
            return extras;
        }

        row.Assign(products[0], manual: true);
        taken.Add(products[0].Id);

        foreach (var product in products.Skip(1))
        {
            if (taken.Add(product.Id))
            {
                extras.Add(new CodeRowViewModel(row.Group, product, isManual: true, isExtra: true));
            }
        }

        return extras;
    }

    private void RemoveRows(IReadOnlyCollection<CodeRowViewModel> rows)
    {
        var removed = rows.ToHashSet();
        var visible = RowsView.Cast<CodeRowViewModel>().ToList();
        var firstIndex = visible.FindIndex(removed.Contains);
        var focus = firstIndex < 0
            ? null
            : visible.Skip(firstIndex).FirstOrDefault(r => !removed.Contains(r))
              ?? visible.Take(firstIndex).LastOrDefault(r => !removed.Contains(r));

        if (removed.Count > 50)
        {
            Rows.ReplaceAll(Rows.Where(r => !removed.Contains(r)).ToList());
        }
        else
        {
            foreach (var row in removed)
            {
                Rows.Remove(row);
            }
        }

        UpdateCounts();
        if (focus is not null)
        {
            RowFocusRequested?.Invoke(this, focus);
        }
    }

    private void NotifyGroupChanged(CodeGroup group)
    {
        foreach (var row in Rows.Where(r => r.Group == group))
        {
            row.NotifyCandidatesChanged();
        }

        UpdateCounts();
    }

    private bool FilterRow(object item)
    {
        var row = (CodeRowViewModel)item;
        var matchesFilter = Filter switch
        {
            RowFilter.Assigned => row.HasProduct,
            RowFilter.Ambiguous => row.State == RowState.Ambiguous,
            RowFilter.NotFound => row.State == RowState.NotFound,
            _ => true,
        };

        var search = SearchText.Trim();
        return matchesFilter && (search.Length == 0 || row.Matches(search));
    }

    private void UpdateCounts()
    {
        TotalCount = Rows.Count;
        AssignedCount = Rows.Count(r => r.HasProduct);
        AmbiguousCount = Rows.Count(r => r.State == RowState.Ambiguous);
        NotFoundCount = Rows.Count(r => r.State == RowState.NotFound);
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(Subtitle));
        RefreshCommands();
    }

    private void Notify(NotificationSeverity severity, string message) =>
        Notifications.Add(new Notification(severity, message));

    private void RefreshCommands()
    {
        LoadFileCommand.NotifyCanExecuteChanged();
        CheckOemCommand.NotifyCanExecuteChanged();
        ClearCommand.NotifyCanExecuteChanged();
        ChooseProductCommand.NotifyCanExecuteChanged();
        PickFromXlCommand.NotifyCanExecuteChanged();
        CreateProductCommand.NotifyCanExecuteChanged();
        ShowInXlCommand.NotifyCanExecuteChanged();
        ShowClicksCommand.NotifyCanExecuteChanged();
        ShowSearchesCommand.NotifyCanExecuteChanged();
        ResetChoiceCommand.NotifyCanExecuteChanged();
        AssignAllCommand.NotifyCanExecuteChanged();
        ExportCommand.NotifyCanExecuteChanged();
    }

    private async Task WarmUpOemIndexAsync()
    {
        // The index is loaded in the background right after login, so the first file loads quickly.
        BackgroundStatus = "Przygotowywanie indeksu numerów OEM…";
        try
        {
            var index = await _oemIndex.GetAsync();
            BackgroundStatus = $"Indeks OEM gotowy ({index.ProductCount:N0} towarów)";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Warming up the OEM index failed");
            BackgroundStatus = "Indeks OEM zostanie wczytany przy pierwszej analizie";
        }
    }

    /// <summary>Runs an operation with the busy overlay. Errors are shown to the user; returns false when it failed or was cancelled.</summary>
    private async Task<bool> RunBusyAsync(string message, string errorTitle, Func<CancellationToken, Task> action)
    {
        StartBusy(message, cancellable: true);
        var cancellation = _busyCancellation!;
        try
        {
            await action(cancellation.Token);
            return true;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            StatusText = "Przerwano - dotychczasowe dane pozostały bez zmian.";
            return false;
        }
        catch (IOException ex)
        {
            _logger.LogWarning(ex, "{Operation} failed", errorTitle);
            _dialogs.ShowError(errorTitle, $"Nie można odczytać lub zapisać pliku.\nJeśli jest otwarty w innym programie, zamknij go i spróbuj ponownie.\n\n{ex.Message}");
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "{Operation} failed", errorTitle);
            _dialogs.ShowError(errorTitle, $"Wystąpił błąd:\n{ex.Message}\n\nSzczegóły zapisano w logu:\n{AppServices.LogDirectory}");
            return false;
        }
        finally
        {
            StopBusy();
        }
    }

    private void StartBusy(string message, bool cancellable)
    {
        _busyCancellation?.Dispose();
        _busyCancellation = cancellable ? new CancellationTokenSource() : null;
        BusyMessage = message;
        BusyDetail = null;
        BusyPercent = 0;
        IsBusyIndeterminate = true;
        CanCancelBusy = cancellable;
        IsBusy = true;
    }

    private void StopBusy()
    {
        IsBusy = false;
        CanCancelBusy = false;
        _busyCancellation?.Dispose();
        _busyCancellation = null;
    }

    private async Task WaitForXlAsync(string message, Func<Task> action)
    {
        BusyMessage = message;
        BusyDetail = "Po zamknięciu okna XL program wróci do pracy.";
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
}
