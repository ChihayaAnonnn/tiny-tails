using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;

sealed unsafe partial class Renderer
{
    // Each HWND owns one visual and swap chain on its own thread. All of them
    // serialize access to the same D3D11 immediate context, including Present.
    internal sealed class Composition : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct SwapDesc
        {
            public int width, height, format, stereo, samples, quality, usage, buffers, scaling, effect, alpha, flags;
        }

        [DllImport("dcomp.dll")]
        static extern int DCompositionCreateDevice(IntPtr dxgi, in Guid iid, out IntPtr device);

        readonly Renderer renderer;
        IntPtr device, target, visual, opacity, chain, rtv;
        IntPtr inkTexture, inkView, yarnParams;
        int generation, width, height;
        float lastAlpha = -1;
        internal readonly record struct Layout(Matrix3x2 Transform, float ClipTop, float ClipBottom);
        Layout? lastLayout;
        bool layoutDirty;

        public void Hide()
        {
            if (device != 0) SetOpacity(0);
        }

        // Studio owns the host HWND. Only its preview rectangle is composited.
        void Arrange(Layout layout)
        {
            if (lastLayout == layout) return;
            var m = layout.Transform;
            var clip = new V4(0, layout.ClipTop, width, layout.ClipBottom);
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, Matrix3x2*, int>)Fn(visual, 8))(visual, &m), "SetTransform");
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, V4*, int>)Fn(visual, 14))(visual, &clip), "SetClip");
            lastLayout = layout;
            layoutDirty = true;
        }

        public Composition(Renderer renderer) => this.renderer = renderer;

        void Create(IntPtr hwnd, int w, int h)
        {
            if (renderer.cbP == IntPtr.Zero) throw new InvalidOperationException("Direct3D device unavailable");

            IntPtr dxgi = 0, adapter = 0, factory = 0, texture = 0, p;
            try
            {
                var dxgiId = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
                var factoryId = new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0");
                var textureId = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
                var deviceId = new Guid("c37ea93a-e7aa-450d-b16f-9746cb0407f3");
                var dev = renderer.dev;
                Ok(Marshal.QueryInterface(dev, in dxgiId, out dxgi), "IDXGIDevice");
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Fn(dxgi, 7))(dxgi, &adapter), "GetAdapter");
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)Fn(adapter, 6))(adapter, &factoryId, &factory), "GetParent IDXGIFactory2");

                var desc = new SwapDesc {
                    width = w, height = h, format = 87, samples = 1, usage = 0x20, buffers = 2,
                    scaling = 0, effect = 3, alpha = 1 // BGRA8, STRETCH, FLIP_SEQUENTIAL, PREMULTIPLIED
                };
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, SwapDesc*, IntPtr, IntPtr*, int>)Fn(factory, 24))
                    (factory, dev, &desc, 0, &p), "CreateSwapChainForComposition");
                chain = p;
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, uint, Guid*, IntPtr*, int>)Fn(chain, 9))(chain, 0, &textureId, &texture), "GetBuffer");
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 9))(dev, texture, 0, &p), "Swap chain RTV");
                rtv = p;

                Ok(DCompositionCreateDevice(dxgi, in deviceId, out device), "DCompositionCreateDevice");
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int, IntPtr*, int>)Fn(device, 6))(device, hwnd, 1, &p), "CreateTargetForHwnd");
                target = p;
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Fn(device, 7))(device, &p), "CreateVisual");
                visual = p;
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Fn(device, 23))(device, &p), "CreateEffectGroup");
                opacity = p;
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Fn(visual, 10))(visual, opacity), "SetEffect");
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Fn(visual, 15))(visual, chain), "SetContent");
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Fn(target, 3))(target, visual), "SetRoot");
                width = w; height = h; generation = renderer.generation;
            }
            catch { Dispose(); throw; }
            finally { Release(ref texture); Release(ref factory); Release(ref adapter); Release(ref dxgi); }
        }

        public bool Present(IntPtr hwnd, int w, int h, List<Spark> sparks, V4 view, float alpha, FrameTrace trace = null)
        {
            lock (renderer)
            {
                trace?.Locked();
                EnsureTarget(hwnd, w, h);
                renderer.PaintSparks(sparks, rtv, w, h, view);
                trace?.Painted();
                return Flip(alpha);
            }
        }

        bool EnsureTarget(IntPtr hwnd, int w, int h)
        {
            if (chain != 0 && width == w && height == h && generation == renderer.generation) return false;
            Dispose();
            Create(hwnd, w, h);
            return true;
        }

        public PetFrame PresentPet(IntPtr hwnd, int w, int h, RigFrame rig, float scale,
            float ox, float oy, Surface ink, float alpha, bool reuse, List<Spark> sparks, Layout? layout,
            GpuTimer timer = null)
        {
            lock (renderer)
            {
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        bool created = EnsureTarget(hwnd, w, h);
                        if (layout.HasValue) Arrange(layout.Value);
                        timer?.Poll(renderer);
                        if (!created && reuse)
                        {
                            SetOpacity(alpha);
                            return PetFrame.Reused;
                        }
                        timer?.Begin(renderer);
                        try
                        {
                            bool trail = sparks is { Count: > 0 };
                            if (trail)
                            {
                                renderer.PaintSparks(sparks, rtv, w, h, new V4(0, 0, Rig.CanvasW, Rig.CanvasH));
                                renderer.SetBlend(true);
                            }
                            if (rig != null) renderer.PaintRig(rig, rtv, w, h, scale, ox, oy, trail);
                            if (ink != null)
                            {
                                if (renderer.inkPS == 0) renderer.inkPS = renderer.Shader("ink.hlsl", vertex: false);
                                Upload(ink);
                                // Toys, captions and bone guides can extend beyond the pet viewport.
                                renderer.BeginQuad(rtv, width, height);
                                renderer.SetBlend(rig != null || trail);
                                DrawTexture(renderer.inkPS);
                            }
                        }
                        finally
                        {
                            timer?.End(renderer);
                            if (ink != null || sparks is { Count: > 0 }) renderer.SetBlend(false);
                            renderer.UnbindTarget();
                        }
                        return Flip(alpha) ? PetFrame.Presented : PetFrame.Dropped;
                    }
                    catch (InvalidOperationException) when (attempt == 0 && renderer.DeviceLost())
                    {
                        Dispose();
                        renderer.Reset();
                    }
                }
            }
        }

        public bool NeedsRedraw => generation != renderer.generation;

        public bool PresentYarn(IntPtr hwnd, Surface atlas, float spin, bool changed)
        {
            lock (renderer)
            {
                int size = atlas.h;
                if (EnsureTarget(hwnd, size, size) || changed || inkView == 0) Upload(atlas);
                if (renderer.yarnPS == 0) renderer.yarnPS = renderer.Shader("yarn.hlsl", vertex: false);
                if (yarnParams == 0) yarnParams = renderer.Buffer(sizeof(V4));
                var ctx = renderer.ctx;
                var cb = yarnParams;
                var data = new V4(MathF.Cos(spin), MathF.Sin(spin), 1f / size, 0);
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, IntPtr, void*, uint, uint, void>)Fn(ctx, 48))
                    (ctx, cb, 0, 0, &data, 0, 0);
                ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Fn(ctx, 16))(ctx, 0, 1, &cb);
                renderer.BeginQuad(rtv, size, size);
                try { DrawTexture(renderer.yarnPS); }
                finally { renderer.UnbindTarget(); }
                return Flip(1);
            }
        }

        // Premultiplied CPU artwork is uploaded without mapping the back buffer.
        void Upload(Surface ink)
        {
            var dev = renderer.dev;
            var ctx = renderer.ctx;
            if (inkView == 0)
            {
                var d = new Tex2D { w = ink.w, h = ink.h, mips = 1, array = 1, format = 87, sampleCount = 1, bind = 8 };
                IntPtr p;
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, Tex2D*, IntPtr, IntPtr*, int>)Fn(dev, 5))(dev, &d, 0, &p), "Ink texture");
                inkTexture = p;
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 7))(dev, inkTexture, 0, &p), "Ink shader view");
                inkView = p;
            }
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, IntPtr, IntPtr, uint, uint, void>)Fn(ctx, 48))
                (ctx, inkTexture, 0, 0, ink.bits, (uint)ink.w * 4, 0);
        }

        void DrawTexture(IntPtr shader)
        {
            var ctx = renderer.ctx;
            var resource = (delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Fn(ctx, 8);
            var view = inkView;
            resource(ctx, 0, 1, &view);
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Fn(ctx, 9))(ctx, shader, 0, 0);
            ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, void>)Fn(ctx, 13))(ctx, 3, 0);
            view = 0;
            resource(ctx, 0, 1, &view);
        }

        bool Flip(float alpha)
        {
            // DXGI_PRESENT_DO_NOT_WAIT. Never queue stale frames behind the cursor.
            int hr = ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, int>)Fn(chain, 8))(chain, 0, 8);
            if (hr == unchecked((int)0x887A000A)) return false;
            Ok(hr, "Composition Present");
            SetOpacity(alpha);
            return true;
        }

        void SetOpacity(float alpha)
        {
            if (alpha == lastAlpha && !layoutDirty) return;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, float, int>)Fn(opacity, 4))(opacity, alpha), "SetOpacity");
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, int>)Fn(device, 3))(device), "Composition Commit");
            lastAlpha = alpha; layoutDirty = false;
        }

        public void Dispose()
        {
            Release(ref inkView); Release(ref inkTexture); Release(ref yarnParams);
            Release(ref rtv); Release(ref target); Release(ref visual); Release(ref opacity);
            Release(ref device); Release(ref chain);
            lastAlpha = -1; lastLayout = null; layoutDirty = false;
        }
    }
}
