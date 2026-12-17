using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace OemCodeAnalyzer.App.Common;

/// <summary>
/// ObservableCollection that can replace all items with a single "Reset" notification,
/// so loading thousands of lines does not refresh the grid thousands of times.
/// </summary>
public sealed class BulkObservableCollection<T> : ObservableCollection<T>
{
    public void ReplaceAll(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        CheckReentrancy();

        Items.Clear();
        foreach (var item in items)
        {
            Items.Add(item);
        }

        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
