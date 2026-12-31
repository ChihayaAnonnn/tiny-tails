using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using TrayIcon = Wpf.Ui.Tray.Controls.NotifyIcon;

static class Program
{
    public static readonly string Exe = Environment.ProcessPath ?? throw new InvalidOperationException("Missing executable path");
    const string Id = @"Local\TinyTails.App";
    static Tray tray;

    [STAThread]
    static int Main(string[] args)
    {
        string After(string flag) { int i = Array.IndexOf(args, flag); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        if (After("--guard") is string pid) return Guard(int.Parse(pid));
        bool testing = args.Any(a => a.EndsWith("test") || a == "--heroes" || a == "--sheet" || a == "--icon");
        try
        {
            if (After("--heroes") is string heroes) { Still.Heroes(heroes); return 0; }
            if (After("--sheet") is string sheet) { Still.Sheet(sheet); Toys.Sheet(Path.ChangeExtension(sheet, null) + "-toys.png"); return 0; }
            if (After("--icon") is string icon) { Still.Ico(Style.Builtins[0], icon); return 0; }
            if (After("--logictest") is string log) return SelfTest.Logic(log) ? 0 : 1;
            if (After("--screentest") is string shots) return SelfTest.Screen(shots) ? 0 : 1;
            if (After("--studiotest") is string win) return SelfTest.StudioTest(win, args.Contains("--offscreen")) ? 0 : 1;
            return Run(args);
        }
        catch (Exception e)
        {
            SystemPointer.Restore();
            if (testing) { File.AppendAllText(Path.Combine(Path.GetTempPath(), "tinytails-error.txt"), e + "\n"); return 3; }
            Oops(e); return 2;
        }
    }

    static int Run(string[] args)
    {
        using (var one = new Mutex(true, Id, out bool first)) using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, Id + ".Show"))
        {
            if (!first) { show.Set(); return 0; }       // already running: just open its window
            AppDomain.CurrentDomain.UnhandledException += (o, e) => SystemPointer.Restore();
            AppDomain.CurrentDomain.ProcessExit += (o, e) => SystemPointer.Restore();
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var model = new Model();
            var overlay = new Overlay(model, diagnostics: args.Contains("--frame-trace"));
            Theme.Install(app);
            tray = new Tray(model, overlay, app);
            model.Toggled += () => { if (model.set.enabled) overlay.Start(); else overlay.Stop(); };
            if (model.set.enabled) overlay.Start();
            if (!args.Contains("--background")) tray.OpenStudio();
            app.SessionEnding += (o, e) => { overlay.Stop(); model.Save(); };
            var wait = ThreadPool.RegisterWaitForSingleObject(show, (o, t) => app.Dispatcher.BeginInvoke(new Action(tray.OpenStudio)), null, -1, false);
            app.Exit += (_, _) => tray.Dispose();
            app.Run();
            wait.Unregister(null); overlay.Stop(); model.Save(); return 0;
        }
    }

    // Start the watchdog only when actually replacing a system cursor. The
    // watchdog keeps this event alive if the main process is terminated.
    static EventWaitHandle changedCursor;
    static string GuardName(int pid) => Id + ".Cursor." + pid;
    public static void GuardCursor(bool changed)
    {
        if (!changed) { changedCursor?.Reset(); return; }
        if (changedCursor == null)
        {
            int pid = Environment.ProcessId;
            changedCursor = new EventWaitHandle(true, EventResetMode.ManualReset, GuardName(pid));
            using var guard = Process.Start(new ProcessStartInfo(Exe, "--guard " + pid) { UseShellExecute = false });
        }
        changedCursor.Set();
    }

    static int Guard(int pid)
    {
        EventWaitHandle.TryOpenExisting(GuardName(pid), out var pending);
        using var signal = pending;
        try { using (var p = Process.GetProcessById(pid)) p.WaitForExit(); } catch (ArgumentException) { }
        if (signal != null && !signal.WaitOne(0)) return 0;
        Thread.Sleep(150);
        if (!Mutex.TryOpenExisting(Id, out var again)) SystemPointer.Restore(true); else again.Dispose();     // unless it was started anew
        return 0;
    }

    static int told;
    public static void Oops(Exception e)
    {
        try { File.AppendAllText(Path.Combine(Store.Folder, "errors.txt"), DateTime.Now + " " + e + "\n\n"); } catch (IOException) { }
        if (Interlocked.Exchange(ref told, 1) == 0 && Store.OverrideFolder == null)
            MessageBox.Show(Lang.L("error.stopped", "reason", e.Message) + "\n\n" +
                Lang.L("error.details", "file", Path.Combine(Store.Folder, "errors.txt")),
                "TinyTails", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}

/// The icon in the corner of the taskbar, its menu, and the shortcut.
sealed class Tray : IDisposable
{
    readonly Model model;
    readonly Overlay overlay;
    readonly Application app;
    readonly Window host;
    readonly HwndSource messages;
    readonly TrayIcon icon;
    readonly DispatcherTimer update = new() { Interval = TimeSpan.FromMilliseconds(250) };
    Studio studio;
    TrayPanel panel;
    string drawn;
    readonly uint taskbarCreated = RegisterWindowMessage("TaskbarCreated");

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern uint RegisterWindowMessage(string name);

    public Tray(Model m, Overlay o, Application a)
    {
        model = m; overlay = o; app = a;
        // WPF-UI.Tray attaches to Application.MainWindow. Keep its lifetime independent
        // of Studio, including --background startup and closing the last visible window.
        icon = new TrayIcon { TooltipText = "TinyTails", FocusOnLeftClick = false, MenuOnRightClick = false };
        icon.LeftClick += (_, _) => OpenStudio();
        icon.RightClick += (_, _) => TogglePanel();
        Draw();
        host = new Window
        {
            ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, Width = 1, Height = 1, Opacity = 0,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000,
            Content = icon
        };
        app.MainWindow = host;
        host.Show();
        messages = (HwndSource)PresentationSource.FromVisual(host);
        messages.AddHook(Message);
        Native.RegisterHotKey(messages.Handle, 1, 0x4000 | 1 | 2 | 4, 'C');
        update.Tick += (_, _) => { update.Stop(); Draw(); };
        model.Changed += Schedule;
    }

    IntPtr Message(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == 0x312 && wParam == 1) { model.Toggle(!model.set.enabled); handled = true; }
        if (taskbarCreated != 0 && msg == taskbarCreated)
        {
            icon.Register();
            Draw();
        }
        return IntPtr.Zero;
    }

    void Schedule()
    {
        update.Stop();
        if (drawn != model.Current.Key) update.Start();
    }

    void Draw()
    {
        var s = model.Current;
        drawn = s.Key;
        int size = Math.Max(16, Native.GetSystemMetrics(49));
        if (!icon.IsRegistered)
        {
            icon.Icon = Studio.Source(Still.Head(s, size));
            return;
        }

        // WPF-UI.Tray 4.3 creates a new HICON on each Icon change without freeing
        // the previous handle. Keep registration and clicks in WPF-UI, but own
        // the transient image during live edits. The shell copies it synchronously.
        using var bitmap = Still.Head(s, size);
        var handle = bitmap.GetHicon();
        try
        {
            foreach (var source in PresentationSource.CurrentSources.OfType<HwndSource>())
            {
                if (!source.CheckAccess() || source.IsDisposed || GetWindow(source.Handle, 4 /* GW_OWNER */) != messages.Handle) continue;
                var data = new IconUpdate { size = Marshal.SizeOf<IconUpdate>(), window = source.Handle,
                    id = icon.Id, flags = 2 /* NIF_ICON */, image = handle };
                if (Shell_NotifyIcon(1 /* NIM_MODIFY */, ref data)) return;
            }
        }
        finally { Native.DestroyIcon(handle); }
        // If a future version changes its callback window, use its public API.
        icon.Icon = Studio.Source(new System.Drawing.Bitmap(bitmap));
    }

    // NOTIFYICONDATAW V1 ends with the 64-character tooltip.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct IconUpdate
    {
        public int size;
        public IntPtr window;
        public int id, flags, callback;
        public IntPtr image;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string tip;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern bool Shell_NotifyIcon(int message, ref IconUpdate data);
    [DllImport("user32.dll")]
    static extern IntPtr GetWindow(IntPtr hwnd, int relation);

    void TogglePanel()
    {
        if (panel != null) { panel.Close(); return; }
        if (!Native.GetCursorPos(out var at)) return;
        panel = new TrayPanel(model, overlay, OpenStudio, app.Shutdown);
        panel.Closed += (o, e) => panel = null;
        panel.Open(at);
    }
    public void OpenStudio()
    {
        panel?.Close();
        if (studio == null) { studio = new Studio(model); studio.Closed += (o, e) => studio = null; }
        if (studio.WindowState == WindowState.Minimized) studio.WindowState = WindowState.Normal;
        studio.Show(); studio.Activate();
    }
    public void Dispose()
    {
        model.Changed -= Schedule;
        update.Stop();
        icon.Dispose();
        if (!messages.IsDisposed)
        {
            Native.UnregisterHotKey(messages.Handle, 1);
            messages.RemoveHook(Message);
            host.Close();
        }
    }
}
