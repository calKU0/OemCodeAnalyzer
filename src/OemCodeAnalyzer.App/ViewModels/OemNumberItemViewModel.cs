using CommunityToolkit.Mvvm.ComponentModel;
using OemCodeAnalyzer.Core.Domain;
using OemCodeAnalyzer.Core.ProductCards;

namespace OemCodeAnalyzer.App.ViewModels;

/// <summary>Editable OEM number of a new product card.</summary>
public sealed partial class OemNumberItemViewModel(string code, string brand, bool searchInB2b, bool showInB2b) : ObservableObject
{
    [ObservableProperty]
    private string _code = code;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProducerText), nameof(HasProducer))]
    private Contractor? _producer;

    [ObservableProperty]
    private bool _searchInB2b = searchInB2b;

    [ObservableProperty]
    private bool _showInB2b = showInB2b;

    /// <summary>Brand / application from the file, used to suggest the producer.</summary>
    public string Brand { get; } = brand;

    public bool HasProducer => Producer is not null;

    public string ProducerText => Producer?.ToString() ?? "wybierz…";

    public NewOemNumber ToModel() => new(Code, Producer, SearchInB2b, ShowInB2b);
}
