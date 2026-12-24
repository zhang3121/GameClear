using System.Runtime.InteropServices;

namespace GameClear.App;

internal static class NativeUi
{
    [DllImport("dwmapi.dll")]
    internal static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [DllImport("user32.dll")]
    internal static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    internal static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    internal static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool ChangeWindowMessageFilterEx(IntPtr hwnd, uint message, uint action, IntPtr changeFilterStruct);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    internal static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    internal static extern bool AllowSetForegroundWindow(int processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern uint RegisterWindowMessageW(string message);

    [DllImport("user32.dll")]
    internal static extern bool FlashWindowEx(ref FLASHWINFO pwfi);

    [StructLayout(LayoutKind.Sequential)]
    internal struct FLASHWINFO
    {
        internal uint cbSize;
        internal IntPtr hwnd;
        internal uint dwFlags;
        internal uint uCount;
        internal uint dwTimeout;
    }

    internal const int WmHotkey = 0x0312;
    internal const int WmNclButtonDown = 0x00A1;
    internal const int HtCaption = 0x0002;
    internal const uint ModAlt = 0x0001;
    internal const uint ModControl = 0x0002;
    internal const uint VkG = 0x47;
    internal const uint MsgFliterAllow = 1;
    internal const int HwndBroadcast = 0xFFFF;
    internal const int AsfwAny = -1;
    internal const uint FlashwTray = 0x00000002;
    internal const uint FlashwTimerNoFg = 0x0000000C;

    internal static readonly uint ShowExistingMessage = RegisterWindowMessageW("GameClear.ShowExistingWindow.v030");

    /// <summary>Allow this elevated window to receive the show request from a normal-integrity second launch.</summary>
    internal static void AllowShowMessages(IntPtr handle)
    {
        try
        {
            if (ShowExistingMessage != 0)
                _ = ChangeWindowMessageFilterEx(handle, ShowExistingMessage, MsgFliterAllow, IntPtr.Zero);
        }
        catch { }
    }

    internal static void FlashTaskbar(IntPtr handle)
    {
        try
        {
            var info = new FLASHWINFO
            {
                cbSize = (uint)Marshal.SizeOf<FLASHWINFO>(),
                hwnd = handle,
                dwFlags = FlashwTray | FlashwTimerNoFg | 0x00000004, // TIMERNOFG | TRAY | TIMER
                uCount = 3,
                dwTimeout = 0
            };
            _ = FlashWindowEx(ref info);
        }
        catch { }
    }

    internal static void EnableDarkTitleBar(IntPtr handle, bool enabled = true)
    {
        try
        {
            int value = enabled ? 1 : 0;
            _ = DwmSetWindowAttribute(handle, 20, ref value, sizeof(int));
            _ = DwmSetWindowAttribute(handle, 19, ref value, sizeof(int));
        }
        catch { }
    }

    internal static void EnableRoundedCorners(IntPtr handle)
    {
        try
        {
            int preference = 2; // DWMWCP_ROUND
            _ = DwmSetWindowAttribute(handle, 33, ref preference, sizeof(int));
        }
        catch { }
    }

    internal static void BeginWindowDrag(IntPtr handle)
    {
        ReleaseCapture();
        SendMessage(handle, WmNclButtonDown, (IntPtr)HtCaption, IntPtr.Zero);
    }
}
