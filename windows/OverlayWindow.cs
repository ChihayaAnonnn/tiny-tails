using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

/// Win32 windows owned by the overlay thread. The window class and its callback
/// live for the process, while each HWND lives for just one overlay session.
abstract class OverlayWindow : IDisposable
{
    const string ClassName = "TinyTails.Overlay";
    const uint WM_CLOSE = 0x10, WM_MOUSEACTIVATE = 0x21, WM_NCDESTROY = 0x82;
    const int MA_NOACTIVATE = 3;

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate nint WindowProc(nint hwnd, uint message, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WindowClass
    {
        public uint style;
        public WindowProc procedure;
        public int classExtra, windowExtra;
        public nint instance, icon, cursor, background, menu;
        public string name;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint GetModuleHandle(string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern ushort RegisterClass(ref WindowClass windowClass);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint CreateWindowEx(uint extended, string name, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint DefWindowProc(nint hwnd, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool DestroyWindow(nint hwnd);

    static readonly WindowProc procedure = Dispatch;
    static readonly nint module = GetModuleHandle(null);
    [ThreadStatic] static Dictionary<nint, OverlayWindow> windows;
    [ThreadStatic] static ExceptionDispatchInfo pending;

    static OverlayWindow()
    {
        if (module == 0) throw new Win32Exception();
        var wc = new WindowClass
        {
            name = ClassName, procedure = procedure, instance = module,
            cursor = Native.LoadCursor(0, 32512) // IDC_ARROW
        };
        if (RegisterClass(ref wc) == 0) throw new Win32Exception();
    }

    public nint Handle { get; private set; }

    protected OverlayWindow(string title, uint style, uint extended, nint parent = 0)
    {
        windows ??= new();
        Handle = CreateWindowEx(extended, ClassName, title, style, 0, 0, 0, 0, parent, 0, module, 0);
        if (Handle == 0) throw new Win32Exception();
        windows.Add(Handle, this);
    }

    static nint Dispatch(nint hwnd, uint message, nint wParam, nint lParam)
    {
        // Creation messages arrive before CreateWindowEx returns. Let Windows
        // handle them without calling into a partially constructed object.
        if (windows != null && windows.TryGetValue(hwnd, out var window))
        {
            if (message == WM_NCDESTROY)
            {
                windows.Remove(hwnd);
                window.Handle = 0;
            }
            else if (message == WM_MOUSEACTIVATE) return MA_NOACTIVATE;
            else if (message == WM_CLOSE) return 0; // The renderer releases its swap chain before closing.
            else
            {
                try
                {
                    if (window.OnMessage(message, lParam)) return 0;
                }
                catch (Exception e)
                {
                    // Re-throw inside the managed frame loop, never across a WNDPROC boundary.
                    pending ??= ExceptionDispatchInfo.Capture(e);
                }
            }
        }
        return DefWindowProc(hwnd, message, wParam, lParam);
    }

    protected virtual bool OnMessage(uint message, nint lParam) => false;

    public static void Pump()
    {
        while (Native.PeekMessage(out var message, 0, 0, 0, 1))
        {
            Native.TranslateMessage(ref message);
            Native.DispatchMessage(ref message);
        }
        var error = pending;
        pending = null;
        error?.Throw();
    }

    protected virtual void Release() { }

    public void Dispose()
    {
        if (Handle == 0) return;
        if (windows == null || !windows.ContainsKey(Handle))
            throw new InvalidOperationException("Overlay windows must be disposed on their creating thread.");
        try { Release(); }
        finally
        {
            if (!DestroyWindow(Handle)) throw new Win32Exception();
        }
    }
}
