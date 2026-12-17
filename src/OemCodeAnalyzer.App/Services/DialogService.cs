using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;
using OemCodeAnalyzer.App.ViewModels;
using OemCodeAnalyzer.App.Views;

namespace OemCodeAnalyzer.App.Services;

/// <summary>Dialogs and windows used by view models (keeps view models free of WPF window handling).</summary>
public interface IDialogService
{
    string? PickFileToOpen(string title, string filter);

    string? PickFileToSave(string title, string filter, string defaultFileName);

    bool Confirm(string title, string message);

    void ShowInfo(string title, string message);

    void ShowWarning(string title, string message);

    void ShowError(string title, string message);

    /// <summary>Shows the product picker; returns true when products were chosen.</summary>
    bool ShowProductPicker(ProductPickerViewModel viewModel);

    void ShowOemSearches(OemSearchesViewModel viewModel);

    /// <summary>Shows the new product card window; true when a card was created.</summary>
    bool ShowCreateProduct(CreateProductViewModel viewModel);

    /// <summary>Shows the producer picker; true when the user chose a producer (or "no producer").</summary>
    bool ShowProducerPicker(ProducerPickerViewModel viewModel);

    void ShowProductClicks(ProductClicksViewModel viewModel);

    /// <summary>Opens a file with its default application (e.g. the export in Excel).</summary>
    void OpenWithShell(string path);
}

internal sealed class DialogService : IDialogService
{
    private const string AppTitle = "OEM Code Analyzer";

    private static Window? Owner =>
        Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
        ?? (Application.Current?.MainWindow is { IsVisible: true } main ? main : null);

    public string? PickFileToOpen(string title, string filter)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = filter,
            CheckFileExists = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        };
        return dialog.ShowDialog(Owner) == true ? dialog.FileName : null;
    }

    public string? PickFileToSave(string title, string filter, string defaultFileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = title,
            Filter = filter,
            FileName = defaultFileName,
            OverwritePrompt = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        return dialog.ShowDialog(Owner) == true ? dialog.FileName : null;
    }

    public bool Confirm(string title, string message) =>
        Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public void ShowInfo(string title, string message) =>
        Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public void ShowWarning(string title, string message) =>
        Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);

    public void ShowError(string title, string message) =>
        Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);

    public bool ShowProductPicker(ProductPickerViewModel viewModel) =>
        new ProductPickerWindow { DataContext = viewModel, Owner = Owner }.ShowDialog() == true;

    public void ShowOemSearches(OemSearchesViewModel viewModel) =>
        new OemSearchesWindow { DataContext = viewModel, Owner = Owner }.ShowDialog();

    public bool ShowCreateProduct(CreateProductViewModel viewModel) =>
        new CreateProductWindow { DataContext = viewModel, Owner = Owner }.ShowDialog() == true;

    public bool ShowProducerPicker(ProducerPickerViewModel viewModel) =>
        new ProducerPickerWindow { DataContext = viewModel, Owner = Owner }.ShowDialog() == true;

    public void ShowProductClicks(ProductClicksViewModel viewModel) =>
        new ProductClicksWindow { DataContext = viewModel, Owner = Owner }.ShowDialog();

    public void OpenWithShell(string path) =>
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();

    private static MessageBoxResult Show(string message, string title, MessageBoxButton buttons, MessageBoxImage image) =>
        Owner is { } owner
            ? MessageBox.Show(owner, message, $"{AppTitle} - {title}", buttons, image)
            : MessageBox.Show(message, $"{AppTitle} - {title}", buttons, image);
}
