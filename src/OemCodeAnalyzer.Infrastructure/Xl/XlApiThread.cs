using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace OemCodeAnalyzer.Infrastructure.Xl;

/// <summary>
/// Dedicated STA thread on which all XL API calls are executed, strictly one at a time.
/// </summary>
/// <remarks>
/// <para>
/// The XL API is not thread safe and its session is bound to the thread that called XLLogin.
/// Running it on its own thread keeps the UI responsive during long calls (price simulation, creating documents).
/// </para>
/// <para>
/// XL functions that show windows (XLLogin, XLUruchomFormatkeWgGID) run their own message loop on this thread.
/// Calls must never start inside such a loop - the XL API is not reentrant and crashes (access violation in
/// CDN_CLS.dll). A WPF Dispatcher cannot be used here: its queue is driven by window messages, so XL's loop would
/// execute the next queued call (e.g. a background price simulation) nested in the running one.
/// </para>
/// <para>
/// Therefore this thread runs a plain Win32 loop: queued calls are signalled by an event (never by a window
/// message) and executed only at the top level of the loop, while window messages are pumped between calls
/// so windows created by XL keep working.
/// </para>
/// </remarks>
internal sealed partial class XlApiThread : IDisposable
{
    private const uint Infinite = 0xFFFFFFFF;
    private const uint QsAllInput = 0x04FF;
    private const uint MwmoInputAvailable = 0x0004;
    private const uint PmRemove = 0x0001;
    private const uint WaitObject0 = 0;

    private readonly ConcurrentQueue<Action> _queue = new();
    private readonly AutoResetEvent _workAvailable = new(false);
    private readonly Thread _thread;
    private volatile bool _stopping;

    public XlApiThread()
    {
        _thread = new Thread(Run)
        {
            Name = "XL API",
            IsBackground = true,
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    public Task<T> InvokeAsync<T>(Func<T> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        ObjectDisposedException.ThrowIf(_stopping, this);

        // Continuations must not run on the XL thread.
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _queue.Enqueue(() =>
        {
            try
            {
                completion.SetResult(action());
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        });
        _workAvailable.Set();
        return completion.Task;
    }

    public Task InvokeAsync(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return InvokeAsync(() =>
        {
            action();
            return true;
        });
    }

    public void Dispose()
    {
        if (_stopping)
        {
            return;
        }

        _stopping = true;
        _workAvailable.Set();
        if (Thread.CurrentThread != _thread)
        {
            _thread.Join(TimeSpan.FromSeconds(5));
        }

        _workAvailable.Dispose();
    }

    private void Run()
    {
        var handles = new[] { _workAvailable.SafeWaitHandle.DangerousGetHandle() };

        while (!_stopping)
        {
            var result = MsgWaitForMultipleObjectsEx(1, handles, Infinite, QsAllInput, MwmoInputAvailable);
            if (result == WaitObject0)
            {
                // One call at a time; window messages are pumped between calls.
                if (_queue.TryDequeue(out var work))
                {
                    work();
                }

                if (!_queue.IsEmpty)
                {
                    _workAvailable.Set();
                }
            }
            else
            {
                PumpMessages();
            }
        }
    }

    private static void PumpMessages()
    {
        while (PeekMessage(out var message, IntPtr.Zero, 0, 0, PmRemove))
        {
            TranslateMessage(ref message);
            DispatchMessage(ref message);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr Hwnd;
        public uint Message;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int PointX;
        public int PointY;
        public uint Private;
    }

    [LibraryImport("user32.dll")]
    private static partial uint MsgWaitForMultipleObjectsEx(uint count, IntPtr[] handles, uint milliseconds, uint wakeMask, uint flags);

    [LibraryImport("user32.dll", EntryPoint = "PeekMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PeekMessage(out Msg message, IntPtr hwnd, uint filterMin, uint filterMax, uint remove);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TranslateMessage(ref Msg message);

    [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
    private static partial IntPtr DispatchMessage(ref Msg message);
}
