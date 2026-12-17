using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using OemCodeAnalyzer.App.Services;
using OemCodeAnalyzer.App.ViewModels;

namespace OemCodeAnalyzer.App.Views;

public partial class ProductPickerWindow : Window
{
    private const string PlacementKey = "ProductPicker";

    public ProductPickerWindow()
    {
        InitializeComponent();
        WindowPlacementStore.Restore(this, PlacementKey);
        UiLayoutStore.RestoreColumns(CandidatesGrid, PlacementKey);
        Loaded += OnLoaded;
    }

    private ProductPickerViewModel? ViewModel => DataContext as ProductPickerViewModel;

    protected override void OnClosing(CancelEventArgs e)
    {
        // Size and position of the window, column widths and order are kept for the next time.
        WindowPlacementStore.Save(this, PlacementKey);
        UiLayoutStore.SaveColumns(CandidatesGrid, PlacementKey);
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        if (ViewModel is { } viewModel)
        {
            viewModel.CloseRequested -= OnCloseRequested;
            viewModel.ItemFocusRequested -= OnItemFocusRequested;
        }

        base.OnClosed(e);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        viewModel.CloseRequested += OnCloseRequested;
        viewModel.ItemFocusRequested += OnItemFocusRequested;
        FocusItem(viewModel.Selected);
    }

    private void OnCloseRequested(object? sender, bool result) => DialogResult = result;

    private void OnItemFocusRequested(object? sender, CandidateItemViewModel item) =>
        Dispatcher.BeginInvoke(() => FocusItem(item), DispatcherPriority.Input);

    /// <summary>
    /// F2 - XL list, F3 - XL card, Ctrl+Left / Ctrl+Right - previous / next picture
    /// (Esc closes the window through the cancel button).
    /// </summary>
    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.Left or Key.Right)
        {
            var imageCommand = e.Key == Key.Left ? viewModel.PreviousImageCommand : viewModel.NextImageCommand;
            if (imageCommand.CanExecute(null))
            {
                imageCommand.Execute(null);
            }

            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        var command = e.Key switch
        {
            Key.F2 => viewModel.AddFromXlCommand,
            Key.F3 => viewModel.ShowInXlCommand,
            _ => null,
        };

        if (command is not null)
        {
            if (command.CanExecute(null))
            {
                command.Execute(null);
            }

            e.Handled = true;
        }
    }

    /// <summary>Enter - confirm, Space - check/uncheck the highlighted rows.</summary>
    private void CandidatesGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                if (viewModel.ConfirmCommand.CanExecute(null))
                {
                    viewModel.ConfirmCommand.Execute(null);
                }

                e.Handled = true;
                break;
            case Key.Space:
                viewModel.ToggleChecked(CandidatesGrid.SelectedItems.OfType<CandidateItemViewModel>().ToList());
                e.Handled = true;
                break;
        }
    }

    private void CandidatesGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // Only double clicks on rows (not on headers, scroll bars or check boxes) confirm the choice.
        if (e.OriginalSource is FrameworkElement { DataContext: CandidateItemViewModel item } source
            && !IsInside<CheckBox>(source)
            && ViewModel is { } viewModel)
        {
            viewModel.ConfirmSingle(item);
        }
    }

    /// <summary>
    /// Puts the keyboard focus on a cell of the item, so the arrow keys move the selection
    /// immediately (focusing the DataGrid itself requires extra key presses).
    /// </summary>
    private void FocusItem(CandidateItemViewModel? item)
    {
        if (item is null || CandidatesGrid.Columns.Count == 0)
        {
            CandidatesGrid.Focus();
            return;
        }

        var column = CandidatesGrid.Columns.OrderBy(c => c.DisplayIndex).Skip(1).FirstOrDefault() ?? CandidatesGrid.Columns[0];
        CandidatesGrid.SelectedItems.Clear();
        CandidatesGrid.SelectedItem = item;
        CandidatesGrid.ScrollIntoView(item);
        CandidatesGrid.UpdateLayout();
        CandidatesGrid.CurrentCell = new DataGridCellInfo(item, column);

        if (CandidatesGrid.ItemContainerGenerator.ContainerFromItem(item) is DataGridRow row
            && column.GetCellContent(row)?.Parent is DataGridCell cell)
        {
            cell.Focus();
        }
        else
        {
            CandidatesGrid.Focus();
        }
    }

    private static bool IsInside<T>(DependencyObject element)
        where T : DependencyObject
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is T)
            {
                return true;
            }
        }

        return false;
    }
}
