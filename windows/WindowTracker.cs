using System;
using System.Runtime.InteropServices;

// Same logical points as the pet's feet. Win32 supplies physical pixels with Y down.
readonly record struct WindowSample(nint Id, double Left, double Bottom, double Right, double Top)
{
    internal static WindowSample FromPixels(nint id, Native.RECT r, double scale) =>
        new(id, r.l / scale, -r.b / scale, r.r / scale, -r.t / scale);
}

/// An out-of-context WinEvent hook delivers move/size notifications to the thread
/// running OverlayWindow.Pump. Only sample geometry for the current operation.
sealed class WindowTracker : IDisposable
{
    const uint MoveSizeStart = 0x000A, MoveSizeEnd = 0x000B;
    const uint OutOfContext = 0, SkipOwnProcess = 2, ExtendedFrameBounds = 9;
    const int InMoveSize = 2;

    delegate void WinEventProc(nint hook, uint kind, nint hwnd, int obj, int child, uint thread, uint time);

    [DllImport("user32.dll")]
    static extern nint SetWinEventHook(uint first, uint last, nint module, WinEventProc callback,
        uint process, uint thread, uint flags);
    [DllImport("user32.dll")]
    static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")]
    static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")]
    static extern bool IsZoomed(nint hwnd);
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(nint hwnd, out Native.RECT rect);
    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(nint hwnd, uint attribute, out Native.RECT rect, int size);

    readonly WinEventProc callback;
    readonly nint hook;
    nint target;
    Native.RECT? previous;
    bool translated, seenLoop, disposed;
    long lastChange;

    public WindowTracker()
    {
        callback = OnEvent;
        hook = SetWinEventHook(MoveSizeStart, MoveSizeEnd, 0, callback, 0, 0, OutOfContext | SkipOwnProcess);
    }

    void OnEvent(nint source, uint kind, nint hwnd, int obj, int child, uint thread, uint time)
    {
        if (source != hook || disposed) return;
        if (kind == MoveSizeStart) Select(hwnd);
        else if (hwnd == target) Select(0);
    }

    void Select(nint hwnd)
    {
        target = hwnd;
        previous = null;
        translated = seenLoop = false;
        lastChange = Environment.TickCount64;
    }

    // Resize uses the same system events. Both opposite edges must move together.
    internal static bool IsTranslation(Native.RECT before, Native.RECT after) =>
        before.r > before.l && before.b > before.t &&
        (before.l != after.l || before.t != after.t) &&
        after.l - before.l == after.r - before.r && after.t - before.t == after.b - before.b;

    public WindowSample? Sample(double scale)
    {
        if (disposed || (hook != 0 && target == 0)) return null;
        var info = new Native.GUITHREAD { size = Marshal.SizeOf<Native.GUITHREAD>() };
        if (Native.GetGUIThreadInfo(0, ref info))
        {
            nint moving = (info.flags & InMoveSize) != 0 ? info.moveSize : 0;
            if (hook == 0 && moving != target) Select(moving); // Poll only if hook registration failed.
            if (seenLoop && moving != target) Select(0);       // Missed end, e.g. desktop switch.
            if (moving == target && target != 0) seenLoop = true;
        }
        if (target == 0) return null;
        // Custom title bars can send events without a native move loop. Expire
        // stationary orphans if their end event never arrives.
        if ((!seenLoop && Environment.TickCount64 - lastChange > 1500) ||
            Native.GetWindowThreadProcessId(target, out uint pid) == 0 || pid == Environment.ProcessId ||
            !IsWindowVisible(target) || IsIconic(target))
        {
            Select(0);
            return null;
        }

        // A drag may begin before a maximized window is restored. Wait for a
        // usable frame and re-establish the baseline after any read failure.
        if (IsZoomed(target) || !ReadBounds(target, out var r))
        {
            previous = null;
            translated = false;
            return null;
        }

        if (previous is Native.RECT p && (p.l != r.l || p.r != r.r || p.t != r.t || p.b != r.b))
        {
            translated = IsTranslation(p, r);
            lastChange = Environment.TickCount64;
        }
        previous = r;
        return translated ? WindowSample.FromPixels(target, r, scale) : null;
    }

    // Exclude the invisible resize border from the paw contact surface.
    static bool ReadBounds(nint hwnd, out Native.RECT r) =>
        (DwmGetWindowAttribute(hwnd, ExtendedFrameBounds, out r, Marshal.SizeOf<Native.RECT>()) == 0 ||
         GetWindowRect(hwnd, out r)) && r.l < r.r && r.t < r.b;

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (hook != 0) UnhookWinEvent(hook);
        GC.KeepAlive(callback);
    }
}
