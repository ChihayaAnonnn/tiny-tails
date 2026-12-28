using System;
using System.Collections.Generic;

// Both the bitmap path and DirectComposition share the same instanced particle pass.
sealed unsafe partial class Renderer
{
    const int Batch = 256; // matches the constant buffer in powers.hlsl, not a particle limit
    IntPtr sparkVS, sparkPS, sparkView, instances;
    readonly Spark[] batch = new Spark[Batch];

    void ReleasePowers()
    {
        Release(ref sparkVS); Release(ref sparkPS); Release(ref sparkView);
        Release(ref instances);
    }

    void CreatePowers()
    {
        try
        {
            sparkVS = Shader("powers.hlsl", vertex: true);
            sparkPS = Shader("powers.hlsl", vertex: false);
            sparkView = Buffer(sizeof(V4));
            instances = Buffer(sizeof(Spark) * Batch);
            EnsureBlend();
        }
        catch { ReleasePowers(); throw; }
    }

    void EnsureBlend()
    {
        if (blend != IntPtr.Zero) return;
        IntPtr p;
        // D3D11_BLEND_DESC: one render target, ONE + INV_SRC_ALPHA for both RGB and alpha.
        int* desc = stackalloc int[2 + 8 * 8];
        new Span<int>(desc, 66).Clear();
        desc[2] = 1;
        desc[3] = desc[6] = 2;
        desc[4] = desc[7] = 6;
        desc[5] = desc[8] = 1;
        desc[9] = 15;
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, int*, IntPtr*, int>)Fn(dev, 20))(dev, desc, &p), "Premultiplied alpha blending");
        blend = p;
    }

    void SetBlend(bool enabled)
    {
        if (enabled) EnsureBlend();
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, float*, uint, void>)Fn(ctx, 35))
            (ctx, enabled ? blend : IntPtr.Zero, null, uint.MaxValue);
    }

    public void DrawPowersBitmap(List<Spark> sparks, Surface to, V4 view)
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
        Target t;
        try { t = For(to.w, to.h); } catch (InvalidOperationException) { return false; }
        PaintSparks(sparks, t.rtv, to.w, to.h, view);
        return Readback(t, to);
    }

    void PaintSparks(List<Spark> sparks, IntPtr rtv, int width, int height, V4 view)
    {
        if (sparkVS == IntPtr.Zero) CreatePowers();
        var update = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, IntPtr, void*, uint, uint, void>)Fn(ctx, 48);
        var clear = new V4();
        var port = new Viewport { w = width, h = height, max = 1 };
        ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)Fn(ctx, 33))(ctx, 1, &rtv, IntPtr.Zero);
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, V4*, void>)Fn(ctx, 50))(ctx, rtv, &clear);
        ((delegate* unmanaged[Stdcall]<IntPtr, uint, Viewport*, void>)Fn(ctx, 44))(ctx, 1, &port);
        ((delegate* unmanaged[Stdcall]<IntPtr, int, void>)Fn(ctx, 24))(ctx, 5); // triangle strip
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Fn(ctx, 11))(ctx, sparkVS, IntPtr.Zero, 0);
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Fn(ctx, 9))(ctx, sparkPS, IntPtr.Zero, 0);
        update(ctx, sparkView, 0, IntPtr.Zero, &view, 0, 0);
        IntPtr* buffers = stackalloc IntPtr[2] { sparkView, instances };
        ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Fn(ctx, 7))(ctx, 0, 2, buffers);
        SetBlend(true);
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
        finally
        {
            SetBlend(false);
            // Do not let the shared context retain a swap-chain buffer after its window closes.
            UnbindTarget();
        }
    }
}
