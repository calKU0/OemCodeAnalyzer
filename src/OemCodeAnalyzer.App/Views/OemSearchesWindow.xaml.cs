using System.Windows;
using OemCodeAnalyzer.App.Services;

namespace OemCodeAnalyzer.App.Views;

public partial class OemSearchesWindow : Window
{
    private const string PlacementKey = "OemSearches";

    public OemSearchesWindow()
    {
        InitializeComponent();
        WindowPlacementStore.Restore(this, PlacementKey);
        Loaded += (_, _) => OemsGrid.Focus();
        Closing += (_, _) => WindowPlacementStore.Save(this, PlacementKey);
    }
}
