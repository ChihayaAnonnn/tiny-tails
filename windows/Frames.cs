using System;
using System.Diagnostics;

/// Render deadlines are independent of input and simulation ticks. Never repay a backlog
/// after a slow GPU frame. Keep the fractional deadline to avoid drifting on millisecond timers.
sealed class FrameClock
{
    double next;
    int rate;

    public static int Rate(Follower f, bool quiet, bool fading)
    {
        if (fading || !quiet || f.anim.toyShow > 0.02f) return 60;
        if (f.anim.act == Act.sleep && f.anim.t > 2) return 5;
        if (f.anim.act == Act.idle || f.anim.act == Act.sit && f.anim.t > 0.6f) return 15;
        return 60;
    }

    public bool Due(double now, int fps)
    {
        if (fps == 0) { rate = 0; next = now; return false; }
        if (fps != rate) { rate = fps; next = now; }
        if (now < next) return false;
        double period = 1.0 / fps;
        next = Math.Max(next + period, now + period * 0.5);
        return true;
    }

    public void Wait(double now, double elapsed, bool away)
    {
        // The spring simulation clamps dt to 50 ms. Wake sooner even at 5 FPS.
        double wake = rate == 0 ? now + 0.045 : Math.Min(next, now + 0.040);
        int ms = (int)Math.Ceiling((wake - elapsed) * 1000);
        if (ms <= 0) return;
        if (rate == 60 || away) System.Threading.Thread.Sleep(ms);
        else Native.MsgWaitForMultipleObjectsEx(0, IntPtr.Zero, (uint)ms, 0x0400, 4); // QS_RAWINPUT, MWMO_INPUTAVAILABLE
    }
}

/// Last two seconds of actual redraws and wall time spent drawing and presenting.
/// The menu reads a single immutable snapshot without blocking the overlay thread.
sealed class FrameStats
{
    public volatile string summary;
    double since;
    int frames;
    long ticks;

    public void Record(long start)
    {
        ticks += Stopwatch.GetTimestamp() - start;
        frames++;
    }

    public void Update(double now)
    {
        double seconds = now - since;
        if (seconds < 2) return;
        double ms = 1000.0 * ticks / Stopwatch.Frequency / Math.Max(1, frames);
        summary = $"{frames / seconds:0.#} FPS   ·   {ms:0.00} ms";
        since = now; ticks = 0; frames = 0;
    }
}

/// One last rendered pose for the overlay. Compare projected points against the last
/// drawn frame (never against an already skipped frame), so small motions accumulate.
sealed class FrameCache
{
    RigFrame last;
    Style style;
    Surface target;
    float zoom, x, y;

    static bool Near(V4 a, V4 b, float d) =>
        Math.Abs(a.x - b.x) <= d && Math.Abs(a.y - b.y) <= d &&
        Math.Abs(a.z - b.z) <= d && Math.Abs(a.w - b.w) <= d;

    bool Same(RigFrame f, float d)
    {
        // Head orientation, blinking, mouth and markings can change independently
        // of the endpoints. The only shader use of time is the dizzy eye effect.
        if (f.prims.Count != last.prims.Count || !Near(f.u.headC, last.u.headC, d) ||
            !Near(f.u.headF, last.u.headF, .001f) || !Near(f.u.headL, last.u.headL, .001f) ||
            !Near(f.u.headU, last.u.headU, .001f) || !Near(f.u.p1, last.u.p1, .001f) ||
            !Near(f.u.p2, last.u.p2, .001f)) return false;
        for (int i = 0; i < f.prims.Count; i++)
        {
            var a = f.prims[i]; var b = last.prims[i];
            if (!Near(a.a, b.a, d) || !Near(a.b, b.b, d) || !Near(a.sh, b.sh, d) ||
                !Near(a.up, b.up, .005f) || !Near(a.info, b.info, 0)) return false;
        }
        return true;
    }

    public void Clear() => last = null;

    public bool Reuse(Surface to, RigFrame f, Style s, float scale, float ox, float oy)
    {
        const float pixels = 0.20f;
        if (last != null && target == to && style == s && scale == zoom &&
            Math.Abs(ox - x) * scale < .02f && Math.Abs(oy - y) * scale < .02f &&
            Same(f, pixels / scale)) return true;
        target = to; last = f; style = s; zoom = scale; x = ox; y = oy;
        return false;
    }
}
