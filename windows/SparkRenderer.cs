using System;
using System.Collections.Generic;

// Reuse the app's D3D11 device, render targets and BGRA readback path.
sealed unsafe partial class Renderer
{
    const int Batch = 256; // matches the constant buffer in powers.hlsl, not a particle limit
    IntPtr sparkVS, sparkPS, sparkView, instances, blend;
    readonly Spark[] batch = new Spark[Batch];

    void ReleasePowers()
    {
        Release(ref sparkVS); Release(ref sparkPS); Release(ref sparkView);
        Release(ref instances); Release(ref blend);
    }

    void CreatePowers()
    {
        IntPtr a = IntPtr.Zero, b = IntPtr.Zero, p;
        try
        {
            a = Compile("vs", "vs_4_0", "powers.hlsl");
            b = Compile("fs", "ps_4_0", "powers.hlsl");
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 12))(dev, Ptr(a), Size(a), IntPtr.Zero, &p), "Power vertex shader");
            sparkVS = p;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 15))(dev, Ptr(b), Size(b), IntPtr.Zero, &p), "Power pixel shader");
            sparkPS = p;
            sparkView = Buffer(sizeof(V4));
            instances = Buffer(sizeof(Spark) * Batch);
            // D3D11_BLEND_DESC: one render target, ONE + INV_SRC_ALPHA for both RGB and alpha.
            int* desc = stackalloc int[2 + 8 * 8];
            new Span<int>(desc, 66).Clear();
            desc[2] = 1;
            desc[3] = desc[6] = 2;
            desc[4] = desc[7] = 6;
            desc[5] = desc[8] = 1;
            desc[9] = 15;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, int*, IntPtr*, int>)Fn(dev, 20))(dev, desc, &p), "Power alpha blending");
            blend = p;
        }
        catch { ReleasePowers(); throw; }
        finally { Release(ref a); Release(ref b); }
    }

    public void DrawPowers(List<Spark> sparks, Surface to, V4 view)
    {
        lock (this)
        {
            if (TryPowers(sparks, to, view)) return;
            Reset();
            if (!TryPowers(sparks, to, view)) throw new InvalidOperationException("Could not draw powers");
        }
    }

    bool TryPowers(List<Spark> sparks, Surface to, V4 view)
    {
        if (sparkVS == IntPtr.Zero) CreatePowers();
        Target t;
        try { t = For(to.w, to.h); } catch (InvalidOperationException) { return false; }
        var update = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, IntPtr, void*, uint, uint, void>)Fn(ctx, 48);
        var setBlend = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, float*, uint, void>)Fn(ctx, 35);
        var clear = new V4();
        var port = new Viewport { w = to.w, h = to.h, max = 1 };
        var rtv = t.rtv;
        ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)Fn(ctx, 33))(ctx, 1, &rtv, IntPtr.Zero);
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, V4*, void>)Fn(ctx, 50))(ctx, rtv, &clear);
        ((delegate* unmanaged[Stdcall]<IntPtr, uint, Viewport*, void>)Fn(ctx, 44))(ctx, 1, &port);
        ((delegate* unmanaged[Stdcall]<IntPtr, int, void>)Fn(ctx, 24))(ctx, 5); // triangle strip
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Fn(ctx, 11))(ctx, sparkVS, IntPtr.Zero, 0);
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Fn(ctx, 9))(ctx, sparkPS, IntPtr.Zero, 0);
        update(ctx, sparkView, 0, IntPtr.Zero, &view, 0, 0);
        IntPtr* buffers = stackalloc IntPtr[2] { sparkView, instances };
        ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Fn(ctx, 7))(ctx, 0, 2, buffers);
        setBlend(ctx, blend, null, uint.MaxValue);
        try
        {
            for (int i = 0; i < sparks.Count; i += Batch)
            {
                int count = Math.Min(Batch, sparks.Count - i);
                sparks.CopyTo(i, batch, 0, count);
                fixed (Spark* data = batch) update(ctx, instances, 0, IntPtr.Zero, data, 0, 0);
                ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, uint, uint, void>)Fn(ctx, 21))(ctx, 4, (uint)count, 0, 0);
            }
        }
        finally { setBlend(ctx, IntPtr.Zero, null, uint.MaxValue); }
        return Readback(t, to);
    }
}
