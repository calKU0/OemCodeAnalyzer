using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using OemCodeAnalyzer.App.Services;
using OemCodeAnalyzer.Core.Abstractions;
using OemCodeAnalyzer.Core.Domain;
using OemCodeAnalyzer.Core.ProductCards;
using OemCodeAnalyzer.Core.Text;

namespace OemCodeAnalyzer.App.ViewModels;

/// <summary>
/// Creates a new XL product card for a supplier code (the previous "Dodaj towar" window): code, name, group, PCN,
/// supplier with price and currency, and the OEM numbers with their producers.
/// </summary>
public sealed partial class CreateProductViewModel : ObservableObject
{
    private readonly CodeGroup _source;
    private readonly ProductCardService _service;
    private readonly ProducerCatalog _producers;
    private readonly ICatalogRepository _catalog;
    private readonly IXlClient _xl;
    private readonly IDialogService _dialogs;
    private readonly ProductCardDefaults _defaults;
    private readonly ILogger _logger;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private string _code = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private string _name = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private string _pcnCode = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GroupText), nameof(HasGroup))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private ProductGroup? _group;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SupplierText), nameof(HasSupplier))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private Contractor? _supplier;

    [ObservableProperty]
    private string _purchasePriceText;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private string _currency;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasErrors))]
    private string? _errors;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand), nameof(PickGroupCommand), nameof(PickSupplierCommand), nameof(PickProducerCommand))]
    private bool _isWorking;

    [ObservableProperty]
    private string _workingText = string.Empty;

    public CreateProductViewModel(
        CodeGroup group,
        ProductCardService service,
        ProducerCatalog producers,
        ICatalogRepository catalog,
        IXlClient xl,
        IDialogService dialogs,
        ProductCardOptions options,
        ProductCardDefaults defaults,
        ILogger logger)
    {
        _source = group;
        _service = service;
        _producers = producers;
        _catalog = catalog;
        _xl = xl;
        _dialogs = dialogs;
        _defaults = defaults;
        _logger = logger;

        Currencies = options.CurrencyChoices;
        _currency = defaults.Currency ?? string.Empty;
        _supplier = defaults.Supplier;
        _group = defaults.Group;
        _purchasePriceText = group.PurchasePrice?.ToString("0.00##", CultureInfo.CurrentCulture) ?? group.PurchasePriceText;

        Oems = new ObservableCollection<OemNumberItemViewModel>(group.Oems.Select(o =>
            new OemNumberItemViewModel(o.Code, o.Application, options.SearchInB2bByDefault, options.ShowInB2bByDefault)));
        SearchInB2bByDefault = options.SearchInB2bByDefault;
        ShowInB2bByDefault = options.ShowInB2bByDefault;
    }

    /// <summary>Raised when the window should close; the argument is the dialog result.</summary>
    public event EventHandler<bool>? CloseRequested;

    public string Title => $"Nowa karta towaru - kod dostawcy {SupplierCode}";

    public string SupplierCode => _source.SupplierCode;

    public IReadOnlyList<string> Currencies { get; }

    public ObservableCollection<OemNumberItemViewModel> Oems { get; }

    public bool HasGroup => Group is not null;

    public string GroupText => Group?.Path ?? "Nie wybrano - kliknij „Wybierz…” (F4)";

    public bool HasSupplier => Supplier is not null;

    public string SupplierText => Supplier?.ToString() ?? "Nie wybrano - kliknij „Wybierz…” (F5)";

    public bool HasErrors => !string.IsNullOrEmpty(Errors);

    public int CodeMaxLength => NewProductCardValidator.CodeMaxLength;

    public int NameMaxLength => NewProductCardValidator.NameMaxLength;

    public int PcnMaxLength => NewProductCardValidator.PcnMaxLength;

    public int OemMaxLength => NewProductCardValidator.OemMaxLength;

    private bool SearchInB2bByDefault { get; }

    private bool ShowInB2bByDefault { get; }

    /// <summary>The created card (set when the dialog closes with true).</summary>
    public ProductCardResult? Result { get; private set; }

    /// <summary>Loads the producers and suggests them from the brands in the file. Called when the window opens.</summary>
    public async Task InitializeAsync()
    {
        try
        {
            var producers = await _producers.GetAsync();
            foreach (var oem in Oems.Where(o => o.Producer is null))
            {
                oem.Producer = ProducerMatcher.Match(producers, oem.Brand);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Loading producers failed");
        }
    }

    [RelayCommand]
    private void AddOem() => Oems.Add(new OemNumberItemViewModel(string.Empty, string.Empty, SearchInB2bByDefault, ShowInB2bByDefault));

    public void RemoveOems(IReadOnlyCollection<OemNumberItemViewModel> items)
    {
        foreach (var item in items)
        {
            Oems.Remove(item);
        }
    }

    /// <summary>Opens the XL product group tree.</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task PickGroupAsync()
    {
        int? id = null;
        if (!await RunAsync("Drzewo grup towarowych jest otwarte w Comarch ERP XL - wybierz grupę", async () => id = await _xl.PickProductGroupAsync())
            || id is not { } groupId)
        {
            return;
        }

        ProductGroup? group = null;
        if (await RunAsync("Pobieranie grupy…", async () => group = await _catalog.GetProductGroupAsync(groupId)))
        {
            Group = group ?? Group;
        }
    }

    /// <summary>Opens the XL contractor list.</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task PickSupplierAsync()
    {
        int? id = null;
        if (!await RunAsync("Lista kontrahentów jest otwarta w Comarch ERP XL - wybierz dostawcę", async () => id = await _xl.PickContractorAsync())
            || id is not { } contractorId)
        {
            return;
        }

        Contractor? supplier = null;
        if (await RunAsync("Pobieranie kontrahenta…", async () => supplier = await _catalog.GetContractorAsync(contractorId)))
        {
            Supplier = supplier ?? Supplier;
        }
    }

    /// <summary>Chooses the producer for the given OEM numbers (all selected rows at once).</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task PickProducerAsync(IReadOnlyCollection<OemNumberItemViewModel>? items)
    {
        if (items is null || items.Count == 0)
        {
            return;
        }

        IReadOnlyList<Contractor> producers = [];
        if (!await RunAsync("Pobieranie listy producentów…", async () => producers = await _producers.GetAsync()))
        {
            return;
        }

        var first = items.First();
        var search = first.Producer is not null ? string.Empty : _defaults.ProducerSearch;

        // The brand from the file is used only when it filters to something - an unknown brand would show an empty list.
        if (first.Producer is null && first.Brand.Length > 0 && producers.Any(p => ProducerPickerViewModel.IsMatch(p, first.Brand)))
        {
            search = first.Brand;
        }

        var picker = new ProducerPickerViewModel(producers, search, first.Producer, items.Count);
        if (!_dialogs.ShowProducerPicker(picker))
        {
            return;
        }

        _defaults.ProducerSearch = picker.SearchText;
        foreach (var item in items)
        {
            item.Producer = picker.Result;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task CreateAsync()
    {
        decimal? price = null;
        if (!string.IsNullOrWhiteSpace(PurchasePriceText))
        {
            if (!FlexibleDecimal.TryParse(PurchasePriceText, out var value))
            {
                Errors = "Cena zakupu nie jest liczbą.";
                return;
            }

            price = value;
        }

        var card = new NewProductCard
        {
            Code = Code,
            Name = Name,
            Group = Group,
            PcnCode = PcnCode,
            Supplier = Supplier,
            SupplierCode = SupplierCode,
            PurchasePrice = price,
            Currency = Currency,
            Oems = [.. Oems.Select(o => o.ToModel())],
        };

        var errors = NewProductCardValidator.Validate(card);
        if (errors.Count > 0)
        {
            Errors = string.Join(Environment.NewLine, errors);
            return;
        }

        if (!_dialogs.Confirm("Załóż kartę towaru",
                $"Założyć w Comarch ERP XL kartę towaru {card.Code.Trim()}?\n\n{card.Name.Trim()}\nGrupa: {card.Group!.Path}\n" +
                $"Dostawca: {card.Supplier!.Acronym}, kod {card.SupplierCode}, cena {price?.ToString("0.00##", CultureInfo.CurrentCulture) ?? "—"} {card.Currency.ToUpperInvariant()}\n" +
                $"Numery OEM: {card.Oems.Count}"))
        {
            return;
        }

        Errors = null;
        WorkingText = "Zakładanie karty towaru w Comarch ERP XL…";
        IsWorking = true;
        try
        {
            Result = await _service.CreateAsync(card);
        }
        catch (ProductCardException ex)
        {
            Errors = ex.Message;
            return;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Creating product card {Code} failed", card.Code);
            Errors = $"Wystąpił błąd: {ex.Message}";
            return;
        }
        finally
        {
            IsWorking = false;
        }

        _defaults.Supplier = Supplier;
        _defaults.Currency = Currency.Trim().ToUpperInvariant();
        _defaults.Group = Group;
        CloseRequested?.Invoke(this, true);
    }

    private bool IsIdle() => !IsWorking;

    private bool CanCreate() =>
        !IsWorking && Code.Trim().Length > 0 && Name.Trim().Length > 0 && PcnCode.Trim().Length > 0
        && Group is not null && Supplier is not null && Currency.Trim().Length > 0;

    /// <summary>Runs an XL / database call with the overlay shown; returns false when it failed.</summary>
    private async Task<bool> RunAsync(string text, Func<Task> action)
    {
        WorkingText = text;
        IsWorking = true;
        try
        {
            await action();
            return true;
        }
        catch (XlApiException ex)
        {
            _dialogs.ShowError("Comarch ERP XL", ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Operation failed: {Operation}", text);
            _dialogs.ShowError("Nowa karta towaru", $"Wystąpił błąd: {ex.Message}");
        }
        finally
        {
            IsWorking = false;
        }

        return false;
    }
}
