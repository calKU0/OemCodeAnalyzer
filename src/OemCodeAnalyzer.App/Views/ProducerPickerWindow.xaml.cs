using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using OemCodeAnalyzer.App.Services;
using OemCodeAnalyzer.App.ViewModels;

namespace OemCodeAnalyzer.App.Views;

public partial class ProducerPickerWindow : Window
{
    private const string PlacementKey = "ProducerPicker";

    public ProducerPickerWindow()
    {
        InitializeComponent();
        WindowPlacementStore.Restore(this, PlacementKey);
        Loaded += OnLoaded;
        Closing += (_, _) => WindowPlacementStore.Save(this, PlacementKey);
    }

    private ProducerPickerViewModel? ViewModel => DataContext as ProducerPickerViewModel;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (ViewModel is { } viewModel)
        {
            viewModel.CloseRequested += (_, result) => DialogResult = result;
            if (viewModel.Selected is { } selected)
            {
                ProducersGrid.ScrollIntoView(selected);
            }
        }

        // Typing starts filtering immediately.
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && !SearchBox.IsKeyboardFocusWithin && ViewModel is { } viewModel)
        {
            viewModel.ClearProducerCommand.Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>Enter chooses the highlighted producer, Down / Up move the highlight without leaving the search box.</summary>
    private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                Confirm();
                e.Handled = true;
                break;
            case Key.Down:
                MoveSelection(1);
                e.Handled = true;
                break;
            case Key.Up:
                MoveSelection(-1);
                e.Handled = true;
                break;
            case Key.PageDown:
                ProducersGrid.Focus();
                break;
        }
    }

    private void ProducersGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Confirm();
            e.Handled = true;
        }
        else if (e.Key is >= Key.A and <= Key.Z or >= Key.D0 and <= Key.D9 or Key.Back && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift)
        {
            // Typing in the list continues the search.
            SearchBox.Focus();
            SearchBox.CaretIndex = SearchBox.Text.Length;
        }
    }

    private void ProducersGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement { DataContext: Core.Domain.Contractor })
        {
            Confirm();
        }
    }

    private void Confirm()
    {
        if (ViewModel?.ConfirmCommand is { } command && command.CanExecute(null))
        {
            command.Execute(null);
        }
    }

    private void MoveSelection(int delta)
    {
        var count = ProducersGrid.Items.Count;
        if (count == 0)
        {
            return;
        }

        var index = Math.Clamp(ProducersGrid.SelectedIndex + delta, 0, count - 1);
        ProducersGrid.SelectedIndex = index;
        ProducersGrid.ScrollIntoView(ProducersGrid.Items[index]);
    }
}
