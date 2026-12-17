using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using OemCodeAnalyzer.App.Services;
using OemCodeAnalyzer.App.ViewModels;

namespace OemCodeAnalyzer.App.Views;

public partial class CreateProductWindow : Window
{
    private const string PlacementKey = "CreateProduct";

    public CreateProductWindow()
    {
        InitializeComponent();
        WindowPlacementStore.Restore(this, PlacementKey);
        UiLayoutStore.RestoreColumns(OemsGrid, PlacementKey);
        Loaded += OnLoaded;
    }

    private CreateProductViewModel? ViewModel => DataContext as CreateProductViewModel;

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // The XL call creating the card cannot be interrupted - the window stays open until it finishes.
        if (ViewModel is { IsWorking: true })
        {
            e.Cancel = true;
            return;
        }

        WindowPlacementStore.Save(this, PlacementKey);
        UiLayoutStore.SaveColumns(OemsGrid, PlacementKey);
        base.OnClosing(e);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        CodeBox.Focus();
        if (ViewModel is { } viewModel)
        {
            viewModel.CloseRequested += (_, result) => DialogResult = result;
            await viewModel.InitializeAsync();
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control)
        {
            // Commit the cell being edited, so its value is included.
            OemsGrid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);
            Execute(viewModel.CreateCommand);
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.F4:
                Execute(viewModel.PickGroupCommand);
                e.Handled = true;
                break;
            case Key.F5:
                Execute(viewModel.PickSupplierCommand);
                e.Handled = true;
                break;
            case Key.F2 when OemsGrid.IsKeyboardFocusWithin && !IsEditingCell():
                PickProducerForSelection();
                e.Handled = true;
                break;
        }
    }

    /// <summary>Insert - new number, Delete - remove, Space - toggles "search on B2B", Shift+Space - toggles "show on B2B".</summary>
    private void OemsGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (ViewModel is not { } viewModel || IsEditingCell())
        {
            return;
        }

        var selected = SelectedOems();
        switch (e.Key)
        {
            case Key.Insert:
                AddOem();
                e.Handled = true;
                break;
            case Key.Delete when selected.Count > 0:
                viewModel.RemoveOems(selected);
                e.Handled = true;
                break;
            case Key.Space when selected.Count > 0:
                if (Keyboard.Modifiers == ModifierKeys.Shift)
                {
                    var show = !selected.All(o => o.ShowInB2b);
                    selected.ForEach(o => o.ShowInB2b = show);
                }
                else
                {
                    var search = !selected.All(o => o.SearchInB2b);
                    selected.ForEach(o => o.SearchInB2b = search);
                }

                e.Handled = true;
                break;
        }
    }

    private void AddOem_Click(object sender, RoutedEventArgs e) => AddOem();

    private void RemoveOems_Click(object sender, RoutedEventArgs e) => ViewModel?.RemoveOems(SelectedOems());

    private void PickProducer_Click(object sender, RoutedEventArgs e) => PickProducerForSelection();

    private void ProducerCell_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: OemNumberItemViewModel item } && ViewModel is { } viewModel)
        {
            // Clicking a row that is part of a multi-selection sets the producer of all selected rows.
            var selected = SelectedOems();
            Execute(viewModel.PickProducerCommand, selected.Contains(item) ? selected : [item]);
        }
    }

    private void PickProducerForSelection()
    {
        var selected = SelectedOems();
        if (selected.Count == 0 && OemsGrid.CurrentItem is OemNumberItemViewModel current)
        {
            selected = [current];
        }

        if (ViewModel is { } viewModel)
        {
            Execute(viewModel.PickProducerCommand, selected);
        }
    }

    private void AddOem()
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        viewModel.AddOemCommand.Execute(null);
        var item = viewModel.Oems[^1];
        Dispatcher.BeginInvoke(() =>
        {
            OemsGrid.SelectedItem = item;
            OemsGrid.ScrollIntoView(item);
            OemsGrid.CurrentCell = new DataGridCellInfo(item, OemsGrid.Columns[0]);
            OemsGrid.Focus();
            OemsGrid.BeginEdit();
        }, DispatcherPriority.Background);
    }

    private List<OemNumberItemViewModel> SelectedOems() => [.. OemsGrid.SelectedItems.OfType<OemNumberItemViewModel>()];

    private bool IsEditingCell() =>
        Keyboard.FocusedElement is TextBox textBox && OemsGrid.IsAncestorOf(textBox);

    private static void Execute(ICommand command, object? parameter = null)
    {
        if (command.CanExecute(parameter))
        {
            command.Execute(parameter);
        }
    }
}
