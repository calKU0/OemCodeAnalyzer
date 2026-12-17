using System.Runtime.InteropServices;

namespace OemCodeAnalyzer.Infrastructure.Xl;

/// <summary>
/// Adds the maximize button to the windows XL opens through the API (e.g. the product card), which XL shows
/// without it - so the card can be enlarged to the whole monitor (button or double click on the title bar).
/// </summary>
/// <remarks>
/// The XL call (XLUruchomFormatkeWgGID) blocks the XL thread until the window is closed, so the windows of that
/// thread are checked periodically from a timer for as long as the call runs. Only the window style is changed;
/// the window itself (its messages, layout) stays fully under XL's control.
/// </remarks>
internal static partial class XlWindowMaximizer
{
    private const int GwlStyle = -16;
    private const int WsMaximizeBox = 0x00010000;
    private const int WsCaption = 0x00C00000;
    private const int WsChild = 0x40000000;
    private const uint SwpFlags = 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020; // NOSIZE | NOMOVE | NOZORDER | NOACTIVATE | FRAMECHANGED
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);

    /// <summary>Starts watching the windows of the calling (XL) thread; dispose when the XL call returns.</summary>
    public static IDisposable WatchCurrentThread()
    {
        var threadId = GetCurrentThreadId();
        return new Timer(_ => EnableMaximize(threadId), null, Interval, Interval);
    }

    private static void EnableMaximize(uint threadId)
    {
        EnumThreadWindows(threadId, (window, _) =>
        {
            var style = GetWindowLong(window, GwlStyle);
            if (IsWindowVisible(window) && (style & WsCaption) == WsCaption && (style & (WsChild | WsMaximizeBox)) == 0)
            {
                _ = SetWindowLong(window, GwlStyle, style | WsMaximizeBox);
                SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0, SwpFlags); // redraw the title bar with the new button
            }

            return true;
        }, IntPtr.Zero);
    }

    private delegate bool EnumWindowsCallback(IntPtr window, IntPtr parameter);

    // DllImport: LibraryImport does not marshal delegates.
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumThreadWindows(uint threadId, EnumWindowsCallback callback, IntPtr parameter);

    [LibraryImport("kernel32.dll")]
    private static partial uint GetCurrentThreadId();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr window);

    // 32-bit process: GetWindowLongW / SetWindowLongW are the right entry points.
    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr window, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static partial int SetWindowLong(IntPtr window, int index, int value);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
}
