using CommunityToolkit.Mvvm.ComponentModel;
using OemCodeAnalyzer.Core.Domain;

namespace OemCodeAnalyzer.App.ViewModels;

/// <summary>Row of the product picker.</summary>
public sealed partial class CandidateItemViewModel(Candidate candidate) : ObservableObject
{
    [ObservableProperty]
    private bool _isChecked;

    public Candidate Candidate { get; } = candidate;

    public ProductInfo Product => Candidate.Product;

    /// <summary>Quantity on active purchase orders (ZZ); empty when nothing is ordered.</summary>
    public decimal? OrderedQuantity => Product.OrderedQuantity > 0 ? Product.OrderedQuantity : null;

    public string? OrderedTooltip => CodeRowViewModel.OrderedTooltipText(Product);

    public string MatchedOemsText => Candidate.IsAddedManually ? "dodany z listy XL" : string.Join(", ", Candidate.MatchedOems);
}
