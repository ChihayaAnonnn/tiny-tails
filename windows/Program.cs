using System;
using System.Diagnostics;
using System.Windows.Interop;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Threading;
using TrayIcon = Wpf.Ui.Tray.Controls.NotifyIcon;

static class Program
{
    public static readonly string Exe = Environment.ProcessPath ?? throw new InvalidOperationException("Missing executable path");
    const string Id = @"Local\TinyTails.App";
    static Tray tray;

    [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);

    [STAThread]
    static int Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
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
            AppDomain.CurrentDomain.UnhandledException += (o, e) => SystemPointer.Restore(true);
            AppDomain.CurrentDomain.ProcessExit += (o, e) => SystemPointer.Restore();
            Process.Start(new ProcessStartInfo(Exe, "--guard " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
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

    /// A second, sleeping copy of the app that gives the arrow back if the first one is killed.
    static int Guard(int pid)
    {
        try { using (var p = Process.GetProcessById(pid)) p.WaitForExit(); } catch (ArgumentException) { }
        Thread.Sleep(150);
        if (!Mutex.TryOpenExisting(Id, out var again)) SystemPointer.Restore(true); else again.Dispose();     // unless it was started anew
        return 0;
    }

    static int told;
    public static void Oops(Exception e)
    {
        try { File.AppendAllText(Path.Combine(Store.Folder, "errors.txt"), DateTime.Now + " " + e + "\n\n"); } catch (IOException) { }
        if (Interlocked.Exchange(ref told, 1) == 0 && Store.OverrideFolder == null)
            MessageBox.Show(Lang.L("error.stopped", "reason", e.Message) + "\n\n" + Lang.L("error.details", "file", Path.Combine(Store.Folder, "errors.txt")), "TinyTails", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}

/// The icon in the corner of the taskbar, its menu, and the shortcut.
sealed class Tray : IDisposable
{
    readonly Model model;
    readonly Overlay overlay;
    readonly System.Windows.Application app;
    readonly System.Windows.Window host;
    readonly HwndSource messages;
    readonly TrayIcon icon;
    readonly DispatcherTimer update = new() { Interval = TimeSpan.FromMilliseconds(250) };
    Studio studio;
    TrayPanel panel;
    string drawn;
    readonly uint taskbarCreated = RegisterWindowMessage("TaskbarCreated");

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern uint RegisterWindowMessage(string name);

    public Tray(Model m, Overlay o, System.Windows.Application a)
    {
        model = m; overlay = o; app = a;
        // WPF-UI.Tray attaches to Application.MainWindow. Keep its lifetime independent
        // of Studio, including --background startup and closing the last visible window.
        icon = new TrayIcon { TooltipText = "TinyTails", FocusOnLeftClick = false, MenuOnRightClick = false };
        icon.LeftClick += (_, _) => OpenStudio();
        icon.RightClick += (_, _) => TogglePanel();
        Draw();
        host = new System.Windows.Window
        {
            ShowActivated = false, ShowInTaskbar = false, WindowStyle = System.Windows.WindowStyle.None,
            ResizeMode = System.Windows.ResizeMode.NoResize, Width = 1, Height = 1, Opacity = 0,
            WindowStartupLocation = System.Windows.WindowStartupLocation.Manual, Left = -20000, Top = -20000,
            Content = icon
        };
        app.MainWindow = host;
        host.Show();
        messages = (HwndSource)System.Windows.PresentationSource.FromVisual(host);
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
            foreach (var source in System.Windows.PresentationSource.CurrentSources.OfType<HwndSource>())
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
        if (studio.WindowState == System.Windows.WindowState.Minimized) studio.WindowState = System.Windows.WindowState.Normal;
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
