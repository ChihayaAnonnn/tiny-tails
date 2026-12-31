using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

/// A picture in memory that both the GPU copy and GDI+ can write to. Premultiplied, top row first.
sealed class Surface : IDisposable
{
    public readonly int w, h; public readonly IntPtr bits, dc; public readonly Bitmap bmp;
    readonly IntPtr dib, old;
    public Surface(int w, int h)
    {
        this.w = w; this.h = h; dc = Native.CreateCompatibleDC(IntPtr.Zero);
        var bi = new Native.BITMAPINFO { size = 40, w = w, h = -h, planes = 1, bpp = 32 };
        dib = Native.CreateDIBSection(dc, ref bi, 0, out bits, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero) throw new InvalidOperationException("Windows could not make a picture of " + w + " x " + h);
        old = Native.SelectObject(dc, dib); bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits);
    }
    public unsafe void Clear() { var p = (uint*)bits; for (int i = 0; i < w * h; i++) p[i] = 0; }
    public void Dispose() { bmp.Dispose(); Native.SelectObject(dc, old); Native.DeleteObject(dib); Native.DeleteDC(dc); }
}

/// Draws the cat with Direct3D 11, which every Windows 10 and 11 has. Without a graphics card it falls back to the processor.
sealed unsafe partial class Renderer
{
    static Renderer shared; static readonly object gate = new object();
    public static Renderer Shared { get { lock (gate) return shared ?? (shared = new Renderer()); } }
    public bool Software { get; private set; }

    [ThreadStatic] static long readbackBytes;
    public static long ReadbackBytes => readbackBytes;
    volatile int generation;
    // C1 in cat.hlsl has three consecutive arrays. One upload per pet.
    const int MaxPrims = 100;
    static readonly int RigBytes = (sizeof(Prim) + 2 * sizeof(Vector4)) * MaxPrims;
    IntPtr dev, ctx, vs, ps, cbU, cbP, inkPS, yarnPS, blend;
    sealed class Target { public int w, h; public IntPtr tex, rtv, staging; public long used; }
    readonly List<Target> targets = new List<Target>(); long clock;

    [StructLayout(LayoutKind.Sequential)] struct Tex2D { public int w, h, mips, array, format, sampleCount, sampleQuality, usage, bind, cpu, misc; }
    [StructLayout(LayoutKind.Sequential)] struct Buf { public int size, usage, bind, cpu, misc, stride; }
    [StructLayout(LayoutKind.Sequential)] struct Mapped { public IntPtr data; public int row, depth; }
    [StructLayout(LayoutKind.Sequential)] struct Viewport { public float x, y, w, h, min, max; }

    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int type, IntPtr sw, uint flags, IntPtr levels, uint nLevels, uint sdk, out IntPtr dev, out int level, out IntPtr ctx);
    [DllImport("d3dcompiler_47.dll")] static extern int D3DCompile(byte[] src, IntPtr n, string name, IntPtr defines, IntPtr include, string entry, string target, uint f1, uint f2, out IntPtr code, out IntPtr errors);

    static void* Fn(IntPtr o, int i) => (*(void***)o)[i];
    static void Ok(int hr, string what) { if (hr < 0) throw new InvalidOperationException(what + " failed (0x" + hr.ToString("X8") + ")"); }
    static void Release(ref IntPtr p) { if (p != IntPtr.Zero) { Marshal.Release(p); p = IntPtr.Zero; } }

    Renderer() { Create(); }
    void Create()
    {
        // 1 = graphics card, 5 = WARP, Windows' own software renderer
        int hr = D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, out _, out ctx);
        Software = hr < 0;
        if (hr < 0) Ok(D3D11CreateDevice(IntPtr.Zero, 5, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, out _, out ctx), "Starting Direct3D 11");
        vs = Shader("cat.hlsl", vertex: true);
        ps = Shader("cat.hlsl", vertex: false);
        cbU = Buffer(sizeof(Uniforms)); cbP = Buffer(RigBytes);
    }
    // ID3D11Device::GetDeviceRemovedReason. Check only after a failed operation.
    bool DeviceLost() => dev == 0 || ((delegate* unmanaged[Stdcall]<IntPtr, int>)Fn(dev, 39))(dev) < 0;

    void Reset()        // the graphics driver was updated or crashed: start over
    {
        generation++;
        foreach (var t in targets) Free(t);
        ReleasePowers(); Release(ref inkPS); Release(ref yarnPS); Release(ref blend);
        targets.Clear(); Release(ref cbU); Release(ref cbP); Release(ref vs); Release(ref ps); Release(ref ctx); Release(ref dev); Create();
    }
    static IntPtr Ptr(IntPtr blob) => ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)Fn(blob, 3))(blob);
    static IntPtr Size(IntPtr blob) => ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)Fn(blob, 4))(blob);
    // The embedded shaders never change during this process. Their compiled
    // bytecode survives a device loss, but each D3D shader object must be recreated.
    readonly Dictionary<(string, bool), byte[]> bytecode = new();
    IntPtr Shader(string file, bool vertex)
    {
        if (!bytecode.TryGetValue((file, vertex), out var bytes))
        {
            bytes = Compile(vertex ? "vs" : "fs", vertex ? "vs_4_0" : "ps_4_0", file);
            bytecode.Add((file, vertex), bytes);
        }
        IntPtr shader;
        fixed (byte* data = bytes)
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, byte*, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, vertex ? 12 : 15))
                (dev, data, bytes.Length, IntPtr.Zero, &shader), file + (vertex ? " vertex shader" : " pixel shader"));
        return shader;
    }

    static byte[] Compile(string entry, string target, string file)
    {
        byte[] src; using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream(file)) using (var m = new MemoryStream()) { r.CopyTo(m); src = m.ToArray(); }
        int hr = D3DCompile(src, (IntPtr)src.Length, file, IntPtr.Zero, IntPtr.Zero, entry, target, 1 << 15, 0, out var code, out var err);
        try
        {
            if (hr < 0) throw new InvalidOperationException("Shader: " + (err == IntPtr.Zero ? hr.ToString("X8") : Marshal.PtrToStringAnsi(Ptr(err))));
            return new ReadOnlySpan<byte>((void*)Ptr(code), checked((int)Size(code))).ToArray();
        }
        finally { Release(ref code); Release(ref err); }
    }
    IntPtr Buffer(int size)
    {
        var d = new Buf { size = (size + 15) / 16 * 16, bind = 4 }; IntPtr p;
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, Buf*, IntPtr, IntPtr*, int>)Fn(dev, 3))(dev, &d, IntPtr.Zero, &p), "Buffer"); return p;
    }
    static void Free(Target t) { Release(ref t.rtv); Release(ref t.tex); Release(ref t.staging); }
    Target For(int w, int h)
    {
        // A failed device recreation while drawing effects must not leave
        // the next pet or preview draw dereferencing a partial D3D device.
        if (cbP == IntPtr.Zero) throw new InvalidOperationException("Direct3D device unavailable");
        var t = targets.Find(x => x.w == w && x.h == h);
        if (t == null)
        {
            if (targets.Count >= 6) { targets.Sort((a, b) => a.used.CompareTo(b.used)); Free(targets[0]); targets.RemoveAt(0); }
            t = new Target { w = w, h = h }; IntPtr p;
            var make = (delegate* unmanaged[Stdcall]<IntPtr, Tex2D*, IntPtr, IntPtr*, int>)Fn(dev, 5);
            var d = new Tex2D { w = w, h = h, mips = 1, array = 1, format = 87, sampleCount = 1, bind = 0x20 };       // BGRA, render target
            try
            {
                Ok(make(dev, &d, IntPtr.Zero, &p), "Texture"); t.tex = p;
                d.usage = 3; d.bind = 0; d.cpu = 0x20000;                                                                  // staging, readable
                Ok(make(dev, &d, IntPtr.Zero, &p), "Readback texture"); t.staging = p;
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 9))(dev, t.tex, IntPtr.Zero, &p), "Render target"); t.rtv = p;
            }
            catch { Free(t); throw; }
            targets.Add(t);
        }
        t.used = ++clock; return t;
    }

    /// Fills the surface with one frame. `ox`, `oy` is the canvas point at the bottom left corner.
    public void Draw(RigFrame f, Surface to, float scale, float ox = 0, float oy = 0)
    {
        lock (this)
        {
            if (!Try(f, to, scale, ox, oy)) { Reset(); if (!Try(f, to, scale, ox, oy)) throw new InvalidOperationException("The graphics driver stopped responding"); }
        }
    }
    bool Try(RigFrame f, Surface to, float scale, float ox, float oy)
    {
        Target t; try { t = For(to.w, to.h); } catch (InvalidOperationException) { return false; }
        PaintRig(f, t.rtv, to.w, to.h, scale, ox, oy);
        return Readback(t, to);
    }

    // Each tapered capsule fits inside the bounds of its two end discs.
    // Store the four outward extents (-X, -Y, +X, +Y) to merge them together.
    internal static Rectangle RigBounds(RigFrame f, int w, int h, float scale, float ox = 0, float oy = 0) =>
        PrepareRig(f, w, h, scale, ox, oy, null, out _);

    static Rectangle PrepareRig(RigFrame f, int w, int h, float scale, float ox, float oy, Prim* pr, out V4 shadow)
    {
        static Vector4 Disc(float x, float y, float r) => new(r - x, r - y, r + x, r + y);
        static Vector4 Merge(Vector4 a, Vector4 b, float k)
        {
            // Mirror cat.hlsl's smooth minimum on the outward extents. A plain
            // union would miss the bulges where two soft edges overlap.
            var outer = Vector4.Max(a, b);
            if (k < .01f) return outer;
            var overlap = Vector4.Max(new Vector4(k) - Vector4.Abs(a - b), Vector4.Zero);
            return outer + overlap * overlap * (.25f / k);
        }

        shadow = new V4(1, 1, -1, -1);
        if (f.prims.Count == 0) return Rectangle.Empty;
        var body = new Vector4(float.NegativeInfinity);
        var ground = body;
        bool casts = f.u.p3.x > 0;
        var prims = CollectionsMarshal.AsSpan(f.prims);
        Vector4* boxes = (Vector4*)(pr + MaxPrims);
        for (int i = 0; i < Math.Min(MaxPrims, prims.Length); i++)
        {
            var q = prims[i];
            q.a.x -= ox; q.a.y -= oy; q.b.x -= ox; q.b.y -= oy;
            q.sh.x -= ox; q.sh.y -= oy; q.sh.z -= ox; q.sh.w -= oy;
            var shape = Vector4.Max(Disc(q.a.x, q.a.y, q.a.w), Disc(q.b.x, q.b.y, q.b.w));
            if (pr != null)
            {
                pr[i] = q;
                boxes[i] = shape;
            }
            body = Merge(body, shape, q.up.w);
            if (!casts) continue;
            var footprint = Vector4.Max(Disc(q.sh.x, q.sh.y * 2.1f, q.a.w * .85f),
                Disc(q.sh.z, q.sh.w * 2.1f, q.b.w * .85f));
            if (pr != null) boxes[i + MaxPrims] = footprint;
            ground = Merge(ground, footprint, 6);
        }

        // Match the outline halo, antialiasing width and shadow falloff in cat.hlsl.
        body += new Vector4(Math.Max(0, f.u.p1.y) + Math.Max(3.5f, .65f / scale));
        if (casts)
        {
            ground = (ground + new Vector4(9)) / new Vector4(1, 2.1f, 1, 2.1f);
            shadow = new V4(-ground.X - 1, -ground.Y - 1, ground.Z + 1, ground.W + 1);
            body = Vector4.Max(body, ground);
        }
        // Give subpixel samples one extra pixel and keep complete fwidth quads.
        static int Low(float v, int limit) => Math.Clamp((int)MathF.Floor(v - 1) & ~1, 0, limit);
        static int High(float v, int limit) => Math.Clamp(((int)MathF.Ceiling(v + 1) + 1) & ~1, 0, limit);
        var pixels = body * scale;
        int left = Low(-pixels.X, w), top = Low(h - pixels.W, h);
        int right = High(pixels.Z, w), bottom = High(h + pixels.Y, h);
        return left < right && top < bottom ? Rectangle.FromLTRB(left, top, right, bottom) : Rectangle.Empty;
    }

    void PaintRig(RigFrame f, IntPtr rtv, int w, int h, float scale, float ox, float oy, bool trail = false)
    {
        var u = f.u;
        byte* data = stackalloc byte[RigBytes];
        var bounds = PrepareRig(f, w, h, scale, ox, oy, (Prim*)data, out u.shadow);
        // The particle pass has already cleared and painted the background.
        if (!trail && (bounds.Width != w || bounds.Height != h))
        {
            V4 clear = default;
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, V4*, void>)Fn(ctx, 50))(ctx, rtv, &clear);
        }
        if (bounds.IsEmpty) return;
        u.view.x = scale; u.view.y = h; u.view.z = Math.Min(MaxPrims, f.prims.Count);
        u.headC.x -= ox; u.headC.y -= oy;
        var update = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, IntPtr, void*, uint, uint, void>)Fn(ctx, 48);
        update(ctx, cbU, 0, IntPtr.Zero, &u, 0, 0); update(ctx, cbP, 0, IntPtr.Zero, data, 0, 0);
        IntPtr* cbs = stackalloc IntPtr[2]; cbs[0] = cbU; cbs[1] = cbP;
        BeginQuad(rtv, bounds);
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Fn(ctx, 9))(ctx, ps, IntPtr.Zero, 0);
        ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Fn(ctx, 16))(ctx, 0, 2, cbs);
        ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, void>)Fn(ctx, 13))(ctx, 3, 0);
    }

    void BeginQuad(IntPtr rtv, int w, int h) => BeginQuad(rtv, new Rectangle(0, 0, w, h));

    void BeginQuad(IntPtr rtv, Rectangle bounds)
    {
        var v = new Viewport { x = bounds.X, y = bounds.Y, w = bounds.Width, h = bounds.Height, max = 1 };
        ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)Fn(ctx, 33))(ctx, 1, &rtv, IntPtr.Zero);
        ((delegate* unmanaged[Stdcall]<IntPtr, uint, Viewport*, void>)Fn(ctx, 44))(ctx, 1, &v);
        ((delegate* unmanaged[Stdcall]<IntPtr, int, void>)Fn(ctx, 24))(ctx, 4);
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Fn(ctx, 11))(ctx, vs, IntPtr.Zero, 0);
    }

    void UnbindTarget() =>
        ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)Fn(ctx, 33))(ctx, 0, null, IntPtr.Zero);

    bool Readback(Target t, Surface to)
    {
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, void>)Fn(ctx, 47))(ctx, t.staging, t.tex);
        Mapped m;
        if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, int, uint, Mapped*, int>)Fn(ctx, 14))(ctx, t.staging, 0, 1, 0, &m) < 0) return false;
        readbackBytes += (long)to.w * to.h * 4;
        for (int y = 0; y < to.h; y++) System.Buffer.MemoryCopy((byte*)m.data + y * m.row, (byte*)to.bits + y * to.w * 4, to.w * 4, to.w * 4);
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, void>)Fn(ctx, 15))(ctx, t.staging, 0);
        return true;
    }
}
