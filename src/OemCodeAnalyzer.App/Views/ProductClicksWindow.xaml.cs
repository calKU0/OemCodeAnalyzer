using System.Windows;
using OemCodeAnalyzer.App.Services;
using OemCodeAnalyzer.App.ViewModels;

namespace OemCodeAnalyzer.App.Views;

public partial class ProductClicksWindow : Window
{
    private const string PlacementKey = "ProductClicks";

    public ProductClicksWindow()
    {
        InitializeComponent();
        WindowPlacementStore.Restore(this, PlacementKey);
        Loaded += OnLoaded;
        Closing += (_, _) => WindowPlacementStore.Save(this, PlacementKey);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        ClicksGrid.Focus();

        if (DataContext is not ProductClicksViewModel viewModel)
        {
            return;
        }

        // The query is abandoned when the user closes the window before it finished.
        using var closing = new CancellationTokenSource();
        void OnClosed(object? s, EventArgs a) => closing.Cancel();
        Closed += OnClosed;
        try
        {
            await viewModel.LoadAsync(closing.Token);
        }
        finally
        {
            Closed -= OnClosed;
        }
    }
}
