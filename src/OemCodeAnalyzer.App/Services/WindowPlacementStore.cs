using System.IO;
using System.Text.Json;
using System.Windows;

namespace OemCodeAnalyzer.App.Services;

/// <summary>
/// Remembers position and size of dialog windows between uses (stored in %LocalAppData%\OemCodeAnalyzer\windows.json).
/// </summary>
public static class WindowPlacementStore
{
    private static readonly string FilePath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OemCodeAnalyzer", "windows.json");

    public static void Restore(Window window, string key)
    {
        ArgumentNullException.ThrowIfNull(window);
        var placements = Load();
        if (!placements.TryGetValue(key, out var p) || p.Width < 200 || p.Height < 200)
        {
            return;
        }

        // Ignore positions outside of the current virtual screen (e.g. a disconnected monitor).
        var visible = p.Left >= SystemParameters.VirtualScreenLeft - 50
                   && p.Top >= SystemParameters.VirtualScreenTop - 50
                   && p.Left + 100 <= SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth
                   && p.Top + 100 <= SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight;
        if (!visible)
        {
            return;
        }

        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = p.Left;
        window.Top = p.Top;
        window.Width = p.Width;
        window.Height = p.Height;
        if (p.Maximized)
        {
            window.WindowState = WindowState.Maximized;
        }
    }

    public static void Save(Window window, string key)
    {
        ArgumentNullException.ThrowIfNull(window);
        var bounds = window.WindowState == WindowState.Normal
            ? new Rect(window.Left, window.Top, window.Width, window.Height)
            : window.RestoreBounds;

        var placements = Load();
        placements[key] = new Placement(bounds.Left, bounds.Top, bounds.Width, bounds.Height, window.WindowState == WindowState.Maximized);

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(placements));
        }
        catch (IOException)
        {
            // Not important enough to bother the user.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static Dictionary<string, Placement> Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<Dictionary<string, Placement>>(File.ReadAllText(FilePath)) ?? []
                : [];
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private sealed record Placement(double Left, double Top, double Width, double Height, bool Maximized);
}
