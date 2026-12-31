using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;

/// A see-through window that always stays on top.
class Layer : OverlayWindow
{
    const string NonRude = "NonRudeHWND";
    const uint Popup = 0x80000000, NoRedirectionBitmap = 0x00200000, Layered = 0x80000;
    const uint Topmost = 0x8, ToolWindow = 0x80, NoActivate = 0x08000000, Transparent = 0x20;
    public bool ExcludedFromFullscreen { get; }

    public Layer(bool clickable = false) : base("TinyTails layer", Popup,
        NoRedirectionBitmap | Layered | Topmost | ToolWindow | NoActivate | (clickable ? 0u : Transparent))
    {
        // Mark the HWND before its first show. Otherwise the monitor-sized effect
        // toggles Windows Do Not Disturb whenever a particle burst starts or ends.
        ExcludedFromFullscreen = Native.SetProp(Handle, NonRude, (IntPtr)1);
        if (!Native.SetLayeredWindowAttributes(Handle, 0, 255, 2))
        {
            var error = new Win32Exception();
            Dispose();
            throw error;
        }
    }
    protected bool Visible { get; private set; }
    int x, y, width, height;

    public void Place(int left, int top, int w, int h)
    {
        if (width != w || height != h)
        {
            if (!Native.SetWindowPos(Handle, IntPtr.Zero, left, top, w, h, 0x14))
                throw new InvalidOperationException("Cannot position overlay window");
            width = w; height = h;
        }
        else if ((x != left || y != top) && !Move(left, top)) return;
        x = left; y = top;
        if (!Visible) { Show(true); Visible = true; }
    }

    public virtual void Hide()
    {
        if (!Visible) return;
        Show(false); Visible = false;
    }

    bool Move(int x, int y) => Native.SetWindowPos(Handle, IntPtr.Zero, x, y, 0, 0, 0x15); // NOSIZE | NOZORDER | NOACTIVATE
    public void Show(bool on) => Native.ShowWindow(Handle, on ? 8 : 0);
    public void Raise() => Native.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x413);        // other always-on-top windows may have covered us
    protected override void Release()
    {
        Show(false);
        if (ExcludedFromFullscreen) Native.RemoveProp(Handle, NonRude);
    }
}

enum PetFrame { Presented, Reused, Dropped }

// Both the desktop and Studio render the same pose, ink and optional trail.
sealed class PetPainter : IDisposable
{
    readonly Renderer.Composition gpu = new(Renderer.Shared);
    readonly FrameCache cache = new();
    Surface ink;

    public PetFrame Draw(IntPtr hwnd, Animator a, Style style, int w, int h, float scale,
        float ox, float oy, float alpha, bool bones = false, bool cacheIdle = true,
        List<Spark> sparks = null, Renderer.Composition.Layout? layout = null, RigFrame frame = null,
        Renderer.GpuTimer timer = null)
    {
        frame ??= Still.Build(a, style);
        bool picture = style.animal == Animal.picture;
        bool extras = picture || bones || Effects.Active(a);
        bool reuse = false;
        if (cacheIdle && !extras && sparks is not { Count: > 0 } &&
            (a.act is Act.idle or Act.sit) && a.eyes != EyeMode.dizzy)
            reuse = cache.Reuse(frame, style, scale, ox, oy);
        else cache.Clear();
        if (extras)
        {
            if (ink == null || ink.w != w || ink.h != h)
            {
                ink?.Dispose();
                ink = new Surface(w, h);
            }
            ink.Clear();
            Still.Decorate(ink, a, frame, style, scale, ox, oy, bones);
        }
        var result = gpu.PresentPet(hwnd, w, h, picture ? null : frame, scale, ox, oy,
            extras ? ink : null, alpha, reuse, sparks, layout, timer);
        if (result == PetFrame.Dropped) cache.Clear();
        return result;
    }

    public void Hide() { cache.Clear(); gpu.Hide(); }
    public void Dispose() { gpu.Dispose(); ink?.Dispose(); ink = null; }
}

sealed class PetLayer : Layer
{
    readonly PetPainter painter = new();

    public PetFrame Draw(Animator a, Style style, int w, int h, float scale, float ox, float oy, float alpha,
        RigFrame frame = null, Renderer.GpuTimer timer = null) =>
        painter.Draw(Handle, a, style, w, h, scale, ox, oy, alpha, frame: frame, timer: timer);

    public override void Hide()
    {
        if (Visible) painter.Hide();
        base.Hide();
    }

    protected override void Release()
    {
        painter.Dispose();
        base.Release();
    }
}

/// Hears clicks and scrolling anywhere on the screen. It never registers for the keyboard.
sealed class Ears : OverlayWindow
{
    const int InputSink = 0x100, Remove = 1, Input = 0x10000003;
    const uint WM_INPUT = 0xFF;
    static readonly int headerSize = Marshal.SizeOf<Native.RAWINPUTHEADER>();
    static readonly int packetSize = Marshal.SizeOf<Native.MOUSEPACKET>();
    static readonly object gate = new();
    static nint target;
    public int left, right, other, events; public double scroll;
    bool swapped, busy, menu;
    uint lastInput;
    float? volume;

    static bool Register(nint hwnd) => Native.RegisterRawInputDevices(
        new[] { new Native.RAWDEVICE { page = 1, usage = 2, flags = hwnd == 0 ? Remove : InputSink, target = hwnd } },
        1, Marshal.SizeOf<Native.RAWDEVICE>());

    public Ears() : base("TinyTails mouse", 0, 0, -3 /* HWND_MESSAGE */)
    {
        lock (gate)
        {
            if (!Register(Handle))
            {
                var error = new Win32Exception();
                Dispose();
                throw error;
            }
            target = Handle;
        }
    }

    protected override bool OnMessage(uint message, nint lParam)
    {
        if (message == WM_INPUT)
        {
            int size = packetSize;
            if (Native.GetRawInputData(lParam, Input, out var packet, ref size, headerSize) == packetSize &&
                packet.header.type == 0) Receive(packet.mouse);
        }
        return false; // Let DefWindowProc clean up WM_INPUT.
    }

    internal void Receive(Native.RAWMOUSE mouse)
    {
        events++;
        if ((mouse.buttons & 1) != 0) left++;
        if ((mouse.buttons & 4) != 0) right++;
        if ((mouse.buttons & 0x10) != 0) other++;
        if ((mouse.buttons & 0xC00) != 0) scroll += mouse.wheel / 120.0 * 6;
    }

    static bool Down(int key) => (Native.GetAsyncKeyState(key) & 0x8000) != 0;

    public MouseSample Sample(Native.POINT at, double scale, bool refresh)
    {
        float? said = null;
        if (refresh)
        {
            swapped = Native.GetSystemMetrics(23) != 0;
            var v = SystemVolume.Read();
            if (v is float a && volume is float b && Math.Abs(a - b) > .004f) said = a;
            volume = v;
            var ci = new Native.CURSORINFO { size = Marshal.SizeOf<Native.CURSORINFO>() };
            busy = Native.GetCursorInfo(ref ci) && (ci.cursor == SystemPointer.Starting || ci.cursor == SystemPointer.Wait);
            var gt = new Native.GUITHREAD { size = Marshal.SizeOf<Native.GUITHREAD>() };
            menu = Native.GetGUIThreadInfo(0, ref gt) && (gt.flags & 0x14) != 0;
        }
        // Something was typed if Windows saw input but the mouse did nothing.
        // Never infer a keystroke from activity before this pointer session.
        var li = new Native.LASTINPUT { size = 8 };
        Native.GetLastInputInfo(ref li);
        var sample = new MouseSample
        {
            p = new P2(at.x / scale, -at.y / scale),
            left = Down(swapped ? 2 : 1), right = Down(swapped ? 1 : 2), other = Down(4),
            leftClicks = swapped ? right : left, rightClicks = swapped ? left : right, otherClicks = other,
            scroll = scroll, volume = said, busy = busy, small = menu,
            typed = lastInput != 0 && li.time != lastInput && events == 0
        };
        lastInput = li.time;
        left = right = other = events = 0;
        scroll = 0;
        return sample;
    }

    protected override void Release()
    {
        // Raw input has a single process-wide target. A retiring thread must
        // never unregister a newer session's mouse sink.
        lock (gate)
        {
            if (target != Handle) return;
            target = 0;
            if (!Register(0)) throw new Win32Exception();
        }
    }
}

/// The cat on the screen. Runs on its own thread, so a busy settings window never makes it stutter.
sealed class Overlay
{
    readonly Model model;
    readonly object session = new();
    volatile Thread thread;
    readonly ConcurrentQueue<Action<Yarn>> todo = new();
    public PetController follower;
    public volatile bool HasYarn;
    /// Self-test only: replaces the real mouse, and sees every finished frame.
    public Func<double, MouseSample?> script; public Func<Hearing> hearing = Reach.Now; public Action<double, PetController> watch; public Action done;
    // Self-test can switch inputs or end the session before showing any HWND.
    internal Func<PetController, bool> modeStarted;
    public Exception failed;
    volatile FrameStats stats;
    public string Stats => stats?.summary;

    readonly bool diagnostics;
    public Overlay(Model m, bool diagnostics = false)
    {
        model = m; this.diagnostics = diagnostics;
    }
    public void Start()
    {
        if (thread != null) return;
        thread = new Thread(Loop) { IsBackground = true, Name = "cat" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }
    public void Stop()
    {
        var running = thread;
        if (running == null) return;
        thread = null;
        if (Thread.CurrentThread != running) running.Join(3000);
        HasYarn = false;
        SystemPointer.Restore();
    }
    public void ToggleYarn() => todo.Enqueue(yarn => { if (yarn.Present) yarn.Remove(); else yarn.Toss(); });

    void Loop()
    {
        // Stop bounds the UI wait. Even after a slow GPU shutdown, the next
        // session must wait until the old thread has destroyed all its HWNDs.
        lock (session)
        {
            if (Thread.CurrentThread != thread) return;
            failed = null;
            bool timer = Native.timeBeginPeriod(1) == 0;
            try { RunFrames(); }
            catch (Exception e) { failed = e; SystemPointer.Restore(); Program.Oops(e); }
            finally
            {
                todo.Clear();
                HasYarn = false;
                if (timer) Native.timeEndPeriod(1);
                SystemPointer.Restore();
            }
        }
    }

    bool Autonomous => script == null && model.set.mode == PetMode.Autonomous;

    static Native.POINT ScreenPoint(P2 p, double scale) =>
        new() { x = (int)Math.Floor(p.x * scale), y = (int)Math.Floor(-p.y * scale) };

    static WorkArea Workspace(nint display, double scale)
    {
        var info = new Native.MONITORINFO { size = Marshal.SizeOf<Native.MONITORINFO>() };
        if (!Native.GetMonitorInfo(display, ref info))
            return new WorkArea(0, -Native.GetSystemMetrics(1) / scale, Native.GetSystemMetrics(0) / scale, 0);
        var b = info.work;
        return new WorkArea(b.l / scale, -b.b / scale, b.r / scale, -b.t / scale);
    }

    static WorkArea? Destination(WindowSample? window, nint display, double scale)
    {
        if (window is not WindowSample w) return null;
        // Express both work areas at the pet's current scale until its feet cross.
        var center = new P2((w.Left + w.Right) * .5, (w.Top + w.Bottom) * .5);
        var target = Native.MonitorFromPoint(ScreenPoint(center, scale), 2);
        return target == display ? null : Workspace(target, scale);
    }

    void RunFrames()
    {
        stats = new FrameStats();
        var pacer = new FrameClock();
        using var trace = diagnostics ? FrameTrace.Open() : null;
        using var power = new PowerLayer();
        using var yarn = new Yarn();
        using var win = new PetLayer();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double S = 1, fade = 1, scripted = 0;
        follower = null;
        while (Thread.CurrentThread == thread)
        {
            // Only mode-specific input resources change. Keep the HWNDs, GPU
            // surfaces, toys and physical position across a live switch.
            bool autonomous = Autonomous;
            using var ears = autonomous ? null : new Ears();
            using var tracker = autonomous ? new WindowTracker() : null;
            var previous = follower;
            var at = previous == null ? default : ScreenPoint(previous.pos, S);
            if (!autonomous) Native.GetCursorPos(out at);
            var display = Native.MonitorFromPoint(at, 2);
            double oldScale = S;
            S = Native.MonitorScale(display);
            var area = autonomous ? Workspace(display, S) : default;
            var start = previous != null ? new P2(previous.pos.x * oldScale / S, previous.pos.y * oldScale / S)
                : autonomous ? new P2((area.Left + area.Right) * .5, area.Bottom + 48)
                : new P2(at.x / S + 60, -at.y / S + 30);
            PetController pet = autonomous ? new AutonomousController(start) : new Follower();
            if (pet is Follower pointer) pointer.jump(start);
            if (previous != null) pet.anim.heading = previous.anim.heading;
            follower = pet;
            if (modeStarted?.Invoke(pet) == false) return;

            double before = clock.Elapsed.TotalSeconds, slow = 1, raise = 0;
            bool typing = false, away = false, deaf = false;
            string cursor = "";
            while (Thread.CurrentThread == thread && autonomous == Autonomous)
            {
                OverlayWindow.Pump();
                while (todo.TryDequeue(out var job)) job(yarn);
                double now = clock.Elapsed.TotalSeconds, dt = Math.Clamp(now - before, .001, .05);
                before = now; slow += dt; raise += dt;
                bool refresh = slow > .2;
                if (refresh)
                {
                    slow = 0;
                    away = script == null && Native.SHQueryUserNotificationState(out int q) == 0 && q == 3;
                    var hears = script == null ? hearing() : Hearing.all;
                    deaf = hears != Hearing.all; away |= hears == Hearing.elsewhere;
                    if (!away) win.Raise();
                }

                if (autonomous) at = ScreenPoint(pet.pos, S);
                else if (Native.GetCursorPos(out var spot)) at = spot;
                var monitor = autonomous || refresh ? Native.MonitorFromPoint(at, 2) : display;
                if (refresh || display != monitor)
                {
                    display = monitor;
                    double next = Native.MonitorScale(display);
                    if (next != S)
                    {
                        if (pet is AutonomousController roaming) roaming.Rescale(S / next);
                        else ((Follower)pet).jump(new P2(pet.pos.x * S / next, pet.pos.y * S / next));
                        S = next;
                        power.Clear();
                    }
                    if (autonomous) area = Workspace(display, S);
                }

                double k = model.set.size / 100;
                var style = model.Current;
                pet.size = k; pet.allowSleep = model.set.naps; pet.toy = Toys.Read(model.set.toy);
                pet.anim.Species = style.animal;
                var was = pet.pos;
                bool held = false;
                if (pet is AutonomousController free)
                {
                    var window = away ? null : tracker.Sample(S);
                    free.outlineWidth = style.outlineWidth;
                    free.step(dt, window, area, Destination(window, display, S));
                }
                else
                {
                    var f = (Follower)pet;
                    MouseSample m;
                    if (script != null)
                    {
                        scripted += dt;
                        if (script(scripted) is not MouseSample x) { done?.Invoke(); return; }
                        m = x;
                    }
                    else m = ears.Sample(at, S, refresh);
                    held = m.left;
                    // Administrator windows can hide clicks from us. Do not
                    // mistake a missed click for keyboard input.
                    if (m.typed && !deaf && model.set.hideTyping && f.idle > .3) typing = true;
                    f.step(dt, m);
                    if (f.idle < .05 || deaf || f.calm > 30 && f.anim.act == Act.play) typing = false;

                    // Windows reloads the system pointers on theme changes.
                    string want = script != null || !model.set.hidePointer || away ? "own" : (model.set.showDot && !typing ? "dot" : "none") + S;
                    if (want != cursor || raise > 2)
                    {
                        if (want == "own") SystemPointer.Restore();
                        else SystemPointer.Replace(want.StartsWith("dot"), S);
                        cursor = want; raise = 0;
                    }
                }
                if (script == null && pet.cue is Act cue) model.Sound(cue);

                fade += ((typing || away ? 0 : 1) - fade) * (1 - Math.Exp(-10 * dt));
                double alpha = fade * model.set.opacity;
                trace?.StartStep();
                var frame = power.Step(dt, style, pet, alpha);
                trace?.FinishStep();
                bool quiet = power.Empty && pet.idle > 1.5 && M.hypot(pet.pos.x - was.x, pet.pos.y - was.y) < 0.05 && !yarn.Moving;
                bool hidden = fade <= 0.01 && script == null;
                int fps = hidden ? 0 : FrameClock.Rate(pet, quiet, fade < 0.99 || typing || away, model.set.desktopFps);
                if (script != null || pacer.Due(now, fps))
                {
                    long started = System.Diagnostics.Stopwatch.GetTimestamp();
                    trace?.Begin(started);
                    // Keep a stable swap chain through the menu shrink animation. The
                    // canvas stays anchored at the feet, only the pose scale changes.
                    double size = S * k, z = size * pet.shrink;
                    double x0 = pet.pos.x * S - Rig.OriginX * z, y0 = -pet.pos.y * S + Rig.OriginY * z;
                    int left = (int)Math.Floor(x0), bottom = (int)Math.Ceiling(y0);
                    int w = (int)Math.Ceiling(Rig.CanvasW * size) + 1, h = (int)Math.Ceiling(Rig.CanvasH * size) + 1;
                    var result = win.Draw(pet.anim, style, w, h, (float)z, (float)((left - x0) / z),
                        (float)((y0 - bottom) / z), (float)alpha, frame, trace?.Gpu);
                    trace?.PetDrawn(result);
                    power.Present(style, pet, S, alpha, win, trace);
                    trace?.FinishEffects();
                    if (result != PetFrame.Dropped) win.Place(left, bottom - h, w, h);
                    if (result == PetFrame.Presented || !power.Empty) stats.Record(started);
                    trace?.End();
                    watch?.Invoke(scripted, pet);
                }
                else if (hidden) win.Hide();
                yarn.Step(dt, autonomous ? null : at, held, S); HasYarn = yarn.Present;
                stats.Update(now);
                if (script != null) Thread.Sleep(8);
                else pacer.Wait(now, clock.Elapsed.TotalSeconds, away);
            }
            if (!autonomous) SystemPointer.Restore();
            power.Clear();
        }
    }
}

// Like the Mac PowerLayer, one transparent, click-through window behind the animal.
// The simulation uses logical points. The window covers the entire current monitor in pixels.
sealed class PowerLayer : IDisposable
{
    readonly Powers powers = new();
    Layer win;
    bool showing, disabled;
    Renderer.Composition gpu;
    Native.RECT bounds;

    public bool Empty => powers.Empty;
    public void Clear() { powers.Clear(); Hide(); }
    void Hide() { if (showing) win.Show(false); showing = false; }

    public RigFrame Step(double dt, Style style, PetController f, double alpha)
    {
        if (disabled) return null;
        if (alpha <= .01) { Clear(); return null; }
        var frame = powers.Step((float)dt, style, new((float)f.pos.x, (float)f.pos.y),
            (float)(f.size * f.shrink), f.anim, f.cue, quiet: alpha < .5);
        if (Empty) Hide();
        return frame;
    }

    public void Present(Style style, PetController f, double scale, double alpha, Layer animal, FrameTrace trace = null)
    {
        if (Empty) return;
        var at = new Native.POINT { x = (int)(f.pos.x * scale), y = (int)(-f.pos.y * scale) };
        var info = new Native.MONITORINFO { size = 40 };
        if (!Native.GetMonitorInfo(Native.MonitorFromPoint(at, 2), ref info)) { Hide(); return; }
        var sparks = powers.Sparks(style, (float)(f.size * f.shrink));
        if (sparks.Count == 0) { Hide(); return; }
        try
        {
            if (!Submit(info.all, (float)scale, (float)alpha, sparks, trace))
            {
                trace?.Dropped();
                return;
            }
            if (!showing) { win.Show(true); animal.Raise(); showing = true; }
        }
        catch (Exception e) when (e is InvalidOperationException or DllNotFoundException
            or EntryPointNotFoundException or System.Runtime.InteropServices.ExternalException)
        {
            // Isolate effect failures from the pet. A new overlay can try again.
            disabled = true;
            Dispose();
            trace?.Failed();
            FrameTrace.Failure(e);
        }
    }

    // Submit independently of showing the window, including in the hidden desktop test.
    internal bool Submit(Native.RECT r, float dpi, float alpha, List<Spark> sparks, FrameTrace trace)
    {
        win ??= new Layer();
        // Preserve the fallback when the Shell marker cannot be applied.
        if (!win.ExcludedFromFullscreen && r.b - r.t > 1) r.b--;
        int w = r.r - r.l, h = r.b - r.t;
        var view = new V4(r.l / dpi, -r.b / dpi, w / dpi, h / dpi);
        if (bounds.l != r.l || bounds.t != r.t || bounds.r != r.r || bounds.b != r.b)
        {
            Hide();
            if (!Native.SetWindowPos(win.Handle, IntPtr.Zero, r.l, r.t, w, h, 0x14)) // NOACTIVATE | NOZORDER
                throw new InvalidOperationException("Cannot position composition window");
            bounds = r;
        }
        gpu ??= new Renderer.Composition(Renderer.Shared);
        trace?.Prepared();
        return gpu.Present(win.Handle, w, h, sparks, view, alpha, trace);
    }

    public void Dispose()
    {
        Clear();
        gpu?.Dispose(); gpu = null;
        win?.Dispose(); win = null;
    }
}

/// A ball of yarn that lives on the screen. Drag it, throw it, or let the cat bump into it. Screen pixels, y down.
sealed class Yarn : IDisposable
{
    internal sealed class Ball : Layer
    {
        readonly Renderer.Composition gpu = new(Renderer.Shared);
        Surface atlas;
        bool red, pending;
        public Action grab, away;
        public Ball() : base(true) { }
        public bool NeedsRedraw => pending || gpu.NeedsRedraw || red != Model.Red;
        public bool Draw(int size, float angle)
        {
            bool changed = atlas == null || atlas.h != size || red != Model.Red;
            if (changed)
            {
                red = Model.Red;
                atlas?.Dispose();
                atlas = new Surface(2 * size, size);
                PaintAtlas(atlas, red);
                SetHitRegion();
            }
            pending = !gpu.PresentYarn(Handle, atlas, angle, changed);
            return !pending;
        }

        // Composition HWNDs don't inherit per-pixel hit testing. Only the circular
        // ball spins, so the clickable silhouette is stable across rotations.
        unsafe void SetHitRegion()
        {
            using var region = new Region();
            region.MakeEmpty();
            int n = atlas.h;
            for (int y = 0; y < n; y++)
            {
                var row = (uint*)atlas.bits + y * 2 * n;
                int first = -1;
                for (int x = 0; x <= n; x++)
                {
                    if (x < n && ((row[x] | row[x + n]) >> 24) != 0)
                    {
                        if (first < 0) first = x;
                    }
                    else if (first >= 0)
                    {
                        region.Union(new Rectangle(first, y, x - first, 1));
                        first = -1;
                    }
                }
            }
            using var g = Graphics.FromImage(atlas.bmp);
            var handle = region.GetHrgn(g);
            // Windows takes ownership on success.
            if (Native.SetWindowRgn(Handle, handle, false) == 0)
            {
                Native.DeleteObject(handle);
                throw new InvalidOperationException("Cannot set the yarn hit area");
            }
        }

        protected override void Release()
        {
            gpu.Dispose();
            atlas?.Dispose(); atlas = null;
            base.Release();
        }

        protected override bool OnMessage(uint message, nint lParam)
        {
            if (message == 0x201) { grab?.Invoke(); return true; }
            if (message == 0x204) { away?.Invoke(); return true; }
            return false;
        }
    }
    Ball win; double x, y, vx, vy, spin, lx, ly, S = 1; bool grabbed, gone;
    const double R = 17;
    public bool Present => win != null;
    public bool Moving => win != null && (grabbed || M.hypot(vx, vy) > 3);

    public void Toss()
    {
        Native.GetCursorPos(out var p); S = Native.Scale(p); gone = false;
        if (win == null) win = new Ball { grab = () => { grabbed = true; vx = vy = 0; }, away = () => gone = true };
        x = lx = p.x; y = ly = p.y; vx = M.random(380, 620) * (M.random(0, 1) < 0.5 ? 1 : -1) * S; vy = M.random(-300, 300) * S;
        Paint(); win.Raise();
    }
    public void Remove() { win?.Dispose(); win = null; grabbed = false; }
    public void Dispose() => Remove();

    public void Step(double dt, Native.POINT? pointer, bool held, double scale)
    {
        if (win == null) return;
        if (gone) { Remove(); return; }
        // In autonomous mode only a direct grab on the ball needs the cursor.
        // Keep its last point on the ball so the first drag sample is local.
        var p = pointer ?? new Native.POINT { x = (int)x, y = (int)y };
        if (pointer == null && grabbed)
        {
            if (Native.GetCursorPos(out var spot)) p = spot;
            scale = Native.Scale(p); // The ball and autonomous pet can be on different displays.
            held = (Native.GetAsyncKeyState(Native.GetSystemMetrics(23) != 0 ? 2 : 1) & 0x8000) != 0;
        }
        double px = (p.x - lx) / dt, py = (p.y - ly) / dt, r = R * S; lx = p.x; ly = p.y; bool was = Moving;
        if (grabbed)
        {
            if (held) { vx += (px - vx) * 0.35; vy += (py - vy) * 0.35; spin += (p.x - x) / r; x = p.x; y = p.y; }
            else { grabbed = false; double s = M.hypot(vx, vy), top = 1600 * S; if (s > top) { vx *= top / s; vy *= top / s; } }
        }
        else
        {
            double ox = x - p.x, oy = y - p.y, d = M.hypot(ox, oy), sp = M.hypot(px, py);
            if (pointer != null && !held && d < r + 4 && sp > 420 * S) { double n = Math.Max(d, 1), push = Math.Min(700 * S, sp * 0.45); vx = ox / n * push * 0.4 + px / sp * push; vy = oy / n * push * 0.4 + py / sp * push; }
            x += vx * dt; y += vy * dt; spin += vx * dt / r; double f = Math.Exp(-1.5 * dt); vx *= f; vy *= f;
            if (M.hypot(vx, vy) < 3) vx = vy = 0;
            // A released ball can stay on a different display from the pointer.
            var monitor = Native.MonitorFromPoint(new Native.POINT { x = (int)x, y = (int)y }, 2);
            scale = Native.MonitorScale(monitor);
            r = R * scale;
            var i = new Native.MONITORINFO { size = 40 };
            if (!Native.GetMonitorInfo(monitor, ref i)) return;
            var b = i.work;
            if (x < b.l + r) { x = b.l + r; vx = Math.Abs(vx) * 0.7; } if (x > b.r - r) { x = b.r - r; vx = -Math.Abs(vx) * 0.7; }
            if (y < b.t + r) { y = b.t + r; vy = Math.Abs(vy) * 0.7; } if (y > b.b - r) { y = b.b - r; vy = -Math.Abs(vy) * 0.7; }
        }
        if (Moving || was || win.NeedsRedraw || S != scale)
        {
            S = scale;
            Paint();
        }
    }
    void Paint()
    {
        int n = Math.Max(1, (int)Math.Round(64 * S));
        if (win.Draw(n, (float)spin))
            win.Place((int)(x - n / 2.0), (int)(y - n / 2.0), n, n);
    }

    static void PaintAtlas(Surface atlas, bool red)
    {
        int n = atlas.h;
        atlas.Clear();
        using (var g = Graphics.FromImage(atlas.bmp)) using (var gold = new SolidBrush(Style.Rgb(red ? "C23A54" : "E5B437"))) using (var ground = new SolidBrush(Color.FromArgb(36, 0, 0, 0)))
        using (var white = new Pen(Color.White, 4.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) using (var thread = new Pen(gold, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round }) using (var dark = new Pen(Style.Rgb(red ? "8E2239" : "B98A1E"), 1.1f)) using (var clip = new GraphicsPath())
        {
            Effects.Setup(g, n, n / 64f); const float r = 16;
            g.FillEllipse(ground, 20, 11, 34, 11);
            g.DrawBezier(white, 38, 18, 48, 8, 52, 22, 61, 15);
            g.DrawBezier(thread, 38, 18, 48, 8, 52, 22, 61, 15);
            g.TranslateTransform(64, 0);
            g.FillEllipse(Brushes.White, 32 - r - 1.8f, 32 - r - 1.8f, 2 * r + 3.6f, 2 * r + 3.6f);
            g.FillEllipse(gold, 32 - r, 32 - r, 2 * r, 2 * r);
            clip.AddEllipse(32 - r + 0.4f, 32 - r + 0.4f, 2 * r - 0.8f, 2 * r - 0.8f); g.SetClip(clip);
            foreach (var (turn, lines) in new[] { (0.5, 5), (-1.0, 4), (2.2, 4) })
            {
                var st = g.Save(); g.TranslateTransform(32, 32); g.RotateTransform((float)(turn * 57.29578));
                for (int i = 0; i < lines; i++) { float q = 3 + i * 3.2f; g.DrawBezier(dark, -r, q - 5, -r / 3, q + 3, r * 0.23f, q + 3.7f, r * 0.7f, q - 3); }
                g.Restore(st);
            }
        }
    }
}
