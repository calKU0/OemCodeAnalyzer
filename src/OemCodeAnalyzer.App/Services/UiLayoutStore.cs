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
/// program does not break the saved layout - unknown columns are skipped, new columns keep their defaults.
/// </remarks>
public static class UiLayoutStore
{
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

        Update(layout => layout.Grids[key] = columns);
    }

    /// <summary>Restores width and display order of the grid columns saved under <paramref name="key"/>.</summary>
    public static void RestoreColumns(DataGrid grid, string key)
    {
        ArgumentNullException.ThrowIfNull(grid);
        if (!Load().Grids.TryGetValue(key, out var saved))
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

        // Display order: apply from the lowest index so every assignment lands where it was saved.
        foreach (var column in saved.OrderBy(c => c.DisplayIndex))
        {
            if (byHeader.TryGetValue(column.Header, out var target) && column.DisplayIndex >= 0 && column.DisplayIndex < grid.Columns.Count)
            {
                target.DisplayIndex = column.DisplayIndex;
            }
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

        public Dictionary<string, double> Sizes { get; set; } = [];
    }

    /// <param name="Header">Column header text.</param>
    /// <param name="DisplayIndex">Position of the column.</param>
    /// <param name="Width">Width in pixels (or star factor when <paramref name="IsStar"/>); null = automatic width.</param>
    /// <param name="IsStar">The column takes a share of the remaining space.</param>
    private sealed record ColumnLayout(string Header, int DisplayIndex, double? Width, bool IsStar);
}
