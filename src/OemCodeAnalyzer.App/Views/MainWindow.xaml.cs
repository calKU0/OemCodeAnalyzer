using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using OemCodeAnalyzer.App.Common;
using OemCodeAnalyzer.App.Services;
using OemCodeAnalyzer.App.ViewModels;

namespace OemCodeAnalyzer.App.Views;

public partial class MainWindow : Window
{
    private const string GridLayoutKey = "MainGrid";

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.RowFocusRequested += (_, row) => Dispatcher.BeginInvoke(() => SelectAndFocusRow(row), DispatcherPriority.Input);
        UiLayoutStore.RestoreColumns(RowsGrid, GridLayoutKey);

        // The sorting set by the view model (default: most searched first, none after checking an OEM number)
        // is shown in the column headers.
        viewModel.SortChanged += (_, _) => ShowSortInHeaders();
        ShowSortInHeaders();
    }

    private void ShowSortInHeaders()
    {
        var sort = ViewModel.RowsView.SortDescriptions;
        foreach (var column in RowsGrid.Columns)
        {
            column.SortDirection = sort.FirstOrDefault(s => s.PropertyName == column.SortMemberPath) is { PropertyName: not null } match
                ? match.Direction
                : null;
        }
    }

    private MainViewModel ViewModel => (MainViewModel)DataContext;

    /// <summary>Column widths and order changed by the user are kept for the next start.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        UiLayoutStore.SaveColumns(RowsGrid, GridLayoutKey);
        base.OnClosing(e);
    }

    /// <summary>
    /// Window shortcuts: Ctrl+F - filter box, Ctrl+K - "check OEM" box, Esc - cancel the running operation / clear the filter.
    /// Ctrl+O and Ctrl+S are key bindings of the window.
    /// </summary>
    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (ViewModel.CanCancelBusy)
            {
                ViewModel.CancelBusyCommand.Execute(null);
                e.Handled = true;
            }
            else if (SearchBox.IsKeyboardFocusWithin && SearchBox.Text.Length > 0)
            {
                ViewModel.SearchText = string.Empty;
                e.Handled = true;
            }

            return;
        }

        if (Keyboard.Modifiers != ModifierKeys.Control || ViewModel.IsOverlayVisible)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.F:
                SearchBox.Focus();
                SearchBox.SelectAll();
                e.Handled = true;
                break;
            case Key.K:
                OemBox.Focus();
                OemBox.SelectAll();
                e.Handled = true;
                break;
        }
    }

    /// <summary>
    /// Grid shortcuts: Enter - choose product, F2 - XL product list, F3 - XL product card, F4 - B2B clicks,
    /// F6 - OEM searches, Ctrl+Z - undo the choice, Del - delete rows. Ctrl+C is handled by the copy command binding.
    /// </summary>
    private void RowsGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (RowsGrid.SelectedItem is not CodeRowViewModel row)
        {
            return;
        }

        var handled = (e.Key, Keyboard.Modifiers) switch
        {
            (Key.Enter, ModifierKeys.None) => Execute(ViewModel.ChooseProductCommand, row),
            (Key.F2, ModifierKeys.None) => Execute(ViewModel.PickFromXlCommand, row),
            (Key.F3, ModifierKeys.None) => Execute(ViewModel.ShowInXlCommand, row),
            (Key.F4, ModifierKeys.None) => Execute(ViewModel.ShowClicksCommand, row),
            (Key.F6, ModifierKeys.None) => Execute(ViewModel.ShowSearchesCommand, row),
            (Key.F7, ModifierKeys.None) => Execute(ViewModel.CreateProductCommand, row),
            (Key.Z, ModifierKeys.Control) => Execute(ViewModel.ResetChoiceCommand, row),
            (Key.Delete, ModifierKeys.None) => DeleteSelectedRows(),
            (Key.C, ModifierKeys.Control | ModifierKeys.Shift) => CopyRows(),
            _ => false,
        };

        if (handled)
        {
            e.Handled = true;
        }
    }

    /// <summary>Loads the product picture when the product tooltip is about to open.</summary>
    private void ProductChip_ToolTipOpening(object sender, ToolTipEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: CodeRowViewModel row })
        {
            ViewModel.LoadPreviewCommand.Execute(row);
        }
    }

    /// <summary>The picture is released when the tooltip closes - it stays in the (size limited) picture cache.</summary>
    private void ProductChip_ToolTipClosing(object sender, ToolTipEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: CodeRowViewModel row })
        {
            row.ReleasePreview();
        }
    }

    /// <summary>Double click: on OEM, application or searches - OEM searches; elsewhere on a row - choose product.</summary>
    private void RowsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source || FindParent<DataGridCell>(source) is not { DataContext: CodeRowViewModel row } cell)
        {
            return;
        }

        if (FindParent<Button>(source) is not null)
        {
            return; // buttons in cells handle clicks themselves
        }

        var command = cell.Column == OemsColumn || cell.Column == ApplicationColumn || cell.Column == SearchesColumn
            ? ViewModel.ShowSearchesCommand
            : ViewModel.ChooseProductCommand;
        Execute(command, row);
        e.Handled = true;
    }

    private void DeleteRowsMenuItem_Click(object sender, RoutedEventArgs e) => DeleteSelectedRows();

    private bool DeleteSelectedRows()
    {
        ViewModel.DeleteRows(RowsGrid.SelectedItems.OfType<CodeRowViewModel>().ToList());
        return true;
    }

    private void RowsGrid_CanCopy(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = RowsGrid.SelectedItems.Count > 0;
        e.Handled = true;
    }

    /// <summary>
    /// Ctrl+C: copies the value of the current column (e.g. only the code, or only the connected OEM numbers)
    /// of the highlighted rows - one line per row, in the displayed order.
    /// </summary>
    private void RowsGrid_Copy(object sender, ExecutedRoutedEventArgs e)
    {
        e.Handled = true;
        var rows = HighlightedRows();
        var column = RowsGrid.CurrentCell.Column is { ClipboardContentBinding: not null } current
            ? current
            : RowsGrid.Columns.OrderBy(c => c.DisplayIndex).First();
        if (rows.Count == 0)
        {
            return;
        }

        var text = string.Join(Environment.NewLine, rows.Select(r => CellText(column, r)));
        var what = rows.Count == 1 ? $"„{Truncate(text, 60)}”" : $"{column.Header} z {Plural.Rows(rows.Count)}";
        SetClipboard(text, $"Skopiowano do schowka: {what}   ·   Ctrl+Shift+C - całe wiersze");
    }

    private void CopyRowsMenuItem_Click(object sender, RoutedEventArgs e) => CopyRows();

    /// <summary>Ctrl+Shift+C: copies the highlighted rows (in the displayed order, with a header) as a table for Excel.</summary>
    private bool CopyRows()
    {
        var rows = HighlightedRows();
        if (rows.Count > 0)
        {
            SetClipboard(RowsClipboardFormatter.Format(rows, CultureInfo.CurrentCulture),
                $"Skopiowano do schowka: {Plural.Rows(rows.Count)} - wklej w Excelu (Ctrl+V)");
        }

        return true;
    }

    /// <summary>Right click on a cell makes it the current cell (the context menu copies its column).</summary>
    private void RowsGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source || FindParent<DataGridCell>(source) is not { DataContext: CodeRowViewModel row } cell)
        {
            return;
        }

        if (!RowsGrid.SelectedItems.Contains(row))
        {
            RowsGrid.SelectedItems.Clear();
            RowsGrid.SelectedItem = row;
        }

        RowsGrid.CurrentCell = new DataGridCellInfo(row, cell.Column);
    }

    private List<CodeRowViewModel> HighlightedRows()
    {
        var highlighted = RowsGrid.SelectedItems.OfType<CodeRowViewModel>().ToHashSet();
        return RowsGrid.Items.OfType<CodeRowViewModel>().Where(highlighted.Contains).ToList();
    }

    private static string CellText(DataGridColumn column, CodeRowViewModel row)
    {
        var text = column.OnCopyingCellClipboardContent(row) switch
        {
            null => string.Empty,
            decimal number => number.ToString("#,0.####", CultureInfo.CurrentCulture),
            IFormattable value => value.ToString(null, CultureInfo.CurrentCulture),
            var value => value.ToString() ?? string.Empty,
        };
        return text.Replace('\r', ' ').Replace('\n', ' ');
    }

    private static string Truncate(string text, int length) => text.Length <= length ? text : text[..length] + "…";

    private void SetClipboard(string text, string status)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, text), copy: true);
                ViewModel.StatusText = status;
                return;
            }
            catch (COMException) when (attempt < 3)
            {
                // The clipboard is temporarily locked by another application - try again.
                Thread.Sleep(50);
            }
            catch (COMException)
            {
                ViewModel.StatusText = "Nie udało się skopiować - schowek jest zajęty przez inną aplikację";
                return;
            }
        }
    }

    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) && !ViewModel.IsOverlayVisible ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files)
        {
            Activate();
            await ViewModel.LoadDroppedFileAsync(files[0]);
        }
    }

    /// <summary>
    /// Selects the row and puts the keyboard focus on its cell, so Enter / arrows continue from there.
    /// </summary>
    private void SelectAndFocusRow(CodeRowViewModel row)
    {
        if (!RowsGrid.Items.Contains(row))
        {
            return;
        }

        var column = RowsGrid.CurrentColumn ?? RowsGrid.Columns.OrderBy(c => c.DisplayIndex).First();

        RowsGrid.SelectedItems.Clear();
        RowsGrid.SelectedItem = row;
        RowsGrid.ScrollIntoView(row, column);
        RowsGrid.UpdateLayout();
        RowsGrid.CurrentCell = new DataGridCellInfo(row, column);

        if (RowsGrid.ItemContainerGenerator.ContainerFromItem(row) is DataGridRow container
            && column.GetCellContent(container)?.Parent is DataGridCell cell)
        {
            cell.Focus();
        }
    }

    private static bool Execute(ICommand command, object parameter)
    {
        if (command.CanExecute(parameter))
        {
            command.Execute(parameter);
        }

        return true;
    }

    private static T? FindParent<T>(DependencyObject child)
        where T : DependencyObject
    {
        var current = child;
        while (current is not null and not T)
        {
            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return current as T;
    }
}
