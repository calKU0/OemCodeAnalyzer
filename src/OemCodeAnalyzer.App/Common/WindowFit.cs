using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace OemCodeAnalyzer.App.Common;

/// <summary>
/// Keeps every window of the application within the work area of its monitor (screen without the task bar):
/// on a small or highly scaled screen a window larger than the screen is shrunk and moved back on screen,
/// its minimum size is lowered, and the content scrolls (<see cref="FitScrollViewer"/>).
/// </summary>
internal static class WindowFit
{
    private const uint MonitorDefaultToNearest = 2;

    /// <summary>Applies the rule to all windows (call once at start-up).</summary>
    public static void Register() =>
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnLoaded));

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Window { WindowState: WindowState.Normal } window || GetWorkArea(window) is not { } area)
        {
            return;
        }

        window.MinWidth = Math.Min(window.MinWidth, area.Width);
        window.MinHeight = Math.Min(window.MinHeight, area.Height);

        var width = Math.Min(window.ActualWidth, area.Width);
        var height = Math.Min(window.ActualHeight, area.Height);
        if (width < window.ActualWidth)
        {
            window.Width = width;
        }

        if (height < window.ActualHeight)
        {
            window.Height = height;
        }

        window.Left = Math.Clamp(window.Left, area.Left, area.Right - width);
        window.Top = Math.Clamp(window.Top, area.Top, area.Bottom - height);
    }

    /// <summary>Work area of the monitor the window is on, in device independent units (WPF coordinates).</summary>
    private static Rect? GetWorkArea(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        var source = PresentationSource.FromVisual(window);
        if (handle == IntPtr.Zero || source?.CompositionTarget is null)
        {
            return SystemParameters.WorkArea;
        }

        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        var monitor = MonitorFromWindow(handle, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info))
        {
            return SystemParameters.WorkArea;
        }

        var toDip = source.CompositionTarget.TransformFromDevice;
        var topLeft = toDip.Transform(new Point(info.WorkLeft, info.WorkTop));
        var bottomRight = toDip.Transform(new Point(info.WorkRight, info.WorkBottom));
        return new Rect(topLeft, bottomRight);
    }

    // DllImport (not LibraryImport): the App project does not allow unsafe code.
    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public int MonitorLeft, MonitorTop, MonitorRight, MonitorBottom;
        public int WorkLeft, WorkTop, WorkRight, WorkBottom;
        public uint Flags;
    }
}
