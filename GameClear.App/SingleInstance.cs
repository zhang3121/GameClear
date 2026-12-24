namespace GameClear.App;

/// <summary>
/// One controller per interactive desktop session. A second launch does not
/// create another competing guard; it asks the existing instance to surface.
/// Named kernel objects plus a registered window message cover both normal and
/// elevated-primary cases (the elevated window explicitly allows the message).
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\GameClear.SingleController.v030";
    private const string ShowEventName = @"Local\GameClear.ShowExisting.v030";
    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private ManualResetEvent? _stopEvent;
    private Thread? _listener;
    private bool _disposed;

    internal event Action? ShowRequested;

    /// <summary>Returns true for the one owning instance. Handoff waits briefly for the old elevated starter to exit.</summary>
    internal bool Acquire(int retryMilliseconds = 0)
    {
        long deadline = Environment.TickCount64 + Math.Max(0, retryMilliseconds);
        while (true)
        {
            try
            {
                var mutex = new Mutex(true, MutexName, out bool createdNew);
                if (createdNew)
                {
                    _mutex = mutex;
                    break;
                }
                mutex.Dispose();
            }
            catch (UnauthorizedAccessException)
            {
                // The existing owner is elevated; retry/message fallback.
            }
            catch (AbandonedMutexException)
            {
                // Previous owner crashed; try again to become primary.
            }
            if (Environment.TickCount64 >= deadline) return false;
            Thread.Sleep(100);
        }

        try
        {
            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            _stopEvent = new ManualResetEvent(false);
            _listener = new Thread(Listen) { IsBackground = true, Name = "GameClear.ShowWindowListener" };
            _listener.Start();
        }
        catch
        {
            // Window-message fallback still works if event creation is blocked.
        }
        return true;
    }

    private void Listen()
    {
        try
        {
            var handles = new WaitHandle?[] { _showEvent, _stopEvent };
            if (handles[0] == null || handles[1] == null) return;
            while (true)
            {
                int index = WaitHandle.WaitAny(new[] { handles[0]!, handles[1]! });
                if (index == 1) break;
                if (index == 0) ShowRequested?.Invoke();
            }
        }
        catch
        {
            // Listener shutdown or disposal.
        }
    }

    /// <summary>Called by a secondary launch. Allows the primary to take foreground, then signals it.</summary>
    internal static void SignalExisting()
    {
        try { NativeUi.AllowSetForegroundWindow(NativeUi.AsfwAny); } catch { }
        try
        {
            using var ev = EventWaitHandle.OpenExisting(ShowEventName);
            ev.Set();
        }
        catch { }
        try
        {
            // Also covers a primary running elevated: it registered a filter for this message.
            NativeUi.PostMessage((IntPtr)NativeUi.HwndBroadcast, NativeUi.ShowExistingMessage, IntPtr.Zero, IntPtr.Zero);
        }
        catch { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _stopEvent?.Set(); } catch { }
        try { _listener?.Join(500); } catch { }
        try { _showEvent?.Dispose(); } catch { }
        try { _stopEvent?.Dispose(); } catch { }
        if (_mutex != null)
        {
            try { _mutex.ReleaseMutex(); } catch { }
            try { _mutex.Dispose(); } catch { }
            _mutex = null;
        }
    }
}
