using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace OemCodeAnalyzer.App.Services;

/// <summary>
/// Remembers layout changes made by the user between uses (stored per Windows user in %LocalAppData%\OemCodeAnalyzer\layout.json):
/// width and order of DataGrid columns and sizes of resizable panels.
/// </summary>
/// <remarks>
/// Columns are identified by their header text, so adding, removing or reordering columns in a new version of the
/// program does not break the saved layout - unknown columns are skipped, new columns appear next to the column
/// they follow in the program (not at the end).
/// </remarks>
public static class UiLayoutStore
{
    /// <summary>
    /// Version of the saved column order. Orders saved with a lower version are ignored once (widths are kept):
    /// version 1 - earlier versions pushed newly added columns (e.g. "Zam. ZZ") to the end and saved them there.
    /// </summary>
    private const int ColumnOrderVersion = 1;

    private static readonly string FilePath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OemCodeAnalyzer", "layout.json");

    /// <summary>Saves width and display order of the grid columns under <paramref name="key"/>.</summary>
    public static void SaveColumns(DataGrid grid, string key)
    {
        ArgumentNullException.ThrowIfNull(grid);

        var columns = grid.Columns
            .Where(c => c.Header is string)
            .Select(c => new ColumnLayout(
                (string)c.Header,
                c.DisplayIndex,
                c.Width.IsAuto || c.Width.IsSizeToCells || c.Width.IsSizeToHeader ? null : c.Width.IsStar ? c.Width.Value : c.ActualWidth,
                c.Width.IsStar))
            .ToList();

        Update(layout =>
        {
            layout.Grids[key] = columns;
            layout.ColumnOrderVersions[key] = ColumnOrderVersion;
        });
    }

    /// <summary>Restores width and display order of the grid columns saved under <paramref name="key"/>.</summary>
    public static void RestoreColumns(DataGrid grid, string key)
    {
        ArgumentNullException.ThrowIfNull(grid);
        var layout = Load();
        if (!layout.Grids.TryGetValue(key, out var saved))
        {
            return;
        }

        var byHeader = grid.Columns.Where(c => c.Header is string).ToDictionary(c => (string)c.Header);

        foreach (var column in saved)
        {
            if (byHeader.TryGetValue(column.Header, out var target) && column.Width is > 0 and < 5000)
            {
                target.Width = column.IsStar
                    ? new DataGridLength(column.Width.Value, DataGridLengthUnitType.Star)
                    : new DataGridLength(Math.Max(column.Width.Value, target.MinWidth));
            }
        }

        if (layout.ColumnOrderVersions.GetValueOrDefault(key) < ColumnOrderVersion)
        {
            return;
        }

        // Display order: the saved columns in their saved order; a column the saved layout does not know
        // (added in a newer version of the program) goes right after the column it follows in the program.
        var savedIndex = saved.GroupBy(c => c.Header).ToDictionary(g => g.Key, g => g.First().DisplayIndex);
        var order = grid.Columns
            .Where(c => c.Header is string header && savedIndex.ContainsKey(header))
            .OrderBy(c => savedIndex[(string)c.Header])
            .ToList();

        for (var i = 0; i < grid.Columns.Count; i++)
        {
            if (!order.Contains(grid.Columns[i]))
            {
                order.Insert(i == 0 ? 0 : order.IndexOf(grid.Columns[i - 1]) + 1, grid.Columns[i]);
            }
        }

        // Apply from the lowest index so every assignment lands where it belongs.
        for (var i = 0; i < order.Count; i++)
        {
            order[i].DisplayIndex = i;
        }
    }

    /// <summary>Saves a size (e.g. width of a panel) under <paramref name="key"/>.</summary>
    public static void SaveSize(string key, double value)
    {
        if (double.IsFinite(value) && value > 0)
        {
            Update(layout => layout.Sizes[key] = value);
        }
    }

    /// <summary>Returns the saved size, or null when there is none.</summary>
    public static double? GetSize(string key) =>
        Load().Sizes.TryGetValue(key, out var value) ? value : null;

    private static void Update(Action<Layout> change)
    {
        var layout = Load();
        change(layout);

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(layout));
        }
        catch (IOException)
        {
            // Layout is a convenience - never bother the user with it.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static Layout Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<Layout>(File.ReadAllText(FilePath)) ?? new Layout()
                : new Layout();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new Layout();
        }
    }

    private sealed class Layout
    {
        public Dictionary<string, List<ColumnLayout>> Grids { get; set; } = [];

        /// <summary>Version of the column order saved for each grid (missing = 0, saved by an old version).</summary>
        public Dictionary<string, int> ColumnOrderVersions { get; set; } = [];

        public Dictionary<string, double> Sizes { get; set; } = [];
    }

    /// <param name="Header">Column header text.</param>
    /// <param name="DisplayIndex">Position of the column.</param>
    /// <param name="Width">Width in pixels (or star factor when <paramref name="IsStar"/>); null = automatic width.</param>
    /// <param name="IsStar">The column takes a share of the remaining space.</param>
    private sealed record ColumnLayout(string Header, int DisplayIndex, double? Width, bool IsStar);
}
