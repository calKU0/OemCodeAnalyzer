using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OemCodeAnalyzer.Core.Domain;

namespace OemCodeAnalyzer.App.ViewModels;

/// <summary>Chooses the producer of OEM numbers (the previous "Dostawcy" window), with instant filtering.</summary>
public sealed partial class ProducerPickerViewModel : ObservableObject
{
    private readonly List<Contractor> _producers;

    [ObservableProperty]
    private string _searchText;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    private Contractor? _selected;

    public ProducerPickerViewModel(IReadOnlyList<Contractor> producers, string searchText, Contractor? current, int oemCount)
    {
        _producers = [.. producers];
        _searchText = searchText;
        Title = oemCount > 1 ? $"Wybierz producenta ({oemCount} numerów OEM)" : "Wybierz producenta";

        Producers = new ListCollectionView(_producers) { Filter = Matches };
        Selected = current is not null ? _producers.FirstOrDefault(p => p.Id == current.Id) : null;
        SelectFirstIfNeeded();
    }

    /// <summary>Raised when the window should close; the argument is the dialog result.</summary>
    public event EventHandler<bool>? CloseRequested;

    public ICollectionView Producers { get; }

    public string Title { get; }

    public int VisibleCount => Producers.Cast<object>().Count();

    public string CountText => $"{VisibleCount} z {_producers.Count}";

    /// <summary>The chosen producer; null with a positive dialog result means "no producer".</summary>
    public Contractor? Result { get; private set; }

    partial void OnSearchTextChanged(string value)
    {
        Producers.Refresh();
        OnPropertyChanged(nameof(VisibleCount));
        OnPropertyChanged(nameof(CountText));
        SelectFirstIfNeeded();
    }

    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private void Confirm()
    {
        Result = Selected;
        CloseRequested?.Invoke(this, true);
    }

    [RelayCommand]
    private void ClearProducer()
    {
        Result = null;
        CloseRequested?.Invoke(this, true);
    }

    private bool CanConfirm() => Selected is not null;

    /// <summary>True when the producer's acronym or name contains the search text (empty text matches everything).</summary>
    public static bool IsMatch(Contractor producer, string searchText)
    {
        ArgumentNullException.ThrowIfNull(producer);
        var search = searchText.Trim();
        return search.Length == 0
               || producer.Acronym.Contains(search, StringComparison.CurrentCultureIgnoreCase)
               || producer.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase);
    }

    private bool Matches(object item) => IsMatch((Contractor)item, SearchText);

    /// <summary>Keeps a visible item highlighted, so Enter in the search box chooses it.</summary>
    private void SelectFirstIfNeeded()
    {
        if (Selected is null || !Matches(Selected))
        {
            Selected = Producers.Cast<Contractor>().FirstOrDefault();
        }
    }
}
