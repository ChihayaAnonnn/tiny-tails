using System;
using System.Runtime.InteropServices;

sealed unsafe partial class Renderer
{
    // Owned by one desktop trace. Poll, Begin and End run under the renderer
    // lock, so Studio can never submit work between the pet's two timestamps.
    internal sealed class GpuTimer : IDisposable
    {
        struct Slot
        {
            public IntPtr clock, start, end;
            public long frame;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ClockData { public ulong frequency; public int disjoint; }

        readonly Slot[] slots = new Slot[6];
        int generation = -1, head, count;
        bool disabled;
        ref Slot Next => ref slots[(head + count) % slots.Length];

        public long FrameStartUs;
        public (long StartUs, double DurationUs)? Result { get; private set; }

        static bool Create(IntPtr dev, int type, out IntPtr query)
        {
            int* desc = stackalloc int[2] { type, 0 };
            IntPtr p = 0;
            int hr = ((delegate* unmanaged[Stdcall]<IntPtr, int*, IntPtr*, int>)Fn(dev, 24))(dev, desc, &p);
            query = p;
            return hr >= 0 && p != 0;
        }

        bool Read<T>(IntPtr ctx, IntPtr query, out T value) where T : unmanaged
        {
            const uint DoNotFlush = 1;
            T data = default;
            int hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, void*, uint, uint, int>)Fn(ctx, 29))
                (ctx, query, &data, (uint)sizeof(T), DoNotFlush);
            value = data;
            if (hr < 0) disabled = true;
            return hr == 0; // S_FALSE means the driver is still working.
        }

        // At most one completed sample per CSV row. A busy GPU can fill the
        // ring, in which case we skip new measurements until a slot is free.
        public void Poll(Renderer r)
        {
            Result = null;
            if (generation != r.generation)
            {
                Dispose();
                generation = r.generation;
                disabled = r.Software;
            }
            if (disabled || count == 0) return;
            ref var q = ref slots[head];
            if (!Read(r.ctx, q.clock, out ClockData clock)) return;
            if (clock.disjoint == 0 && clock.frequency != 0)
            {
                if (!Read(r.ctx, q.start, out ulong start) || !Read(r.ctx, q.end, out ulong end)) return;
                if (end >= start) Result = (q.frame, (end - start) * 1e6 / clock.frequency);
            }
            head = (head + 1) % slots.Length;
            count--;
        }

        static void Stamp(IntPtr ctx, IntPtr query) =>
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, void>)Fn(ctx, 28))(ctx, query);

        public void Begin(Renderer r)
        {
            if (disabled || count == slots.Length) return;
            ref var q = ref Next;
            const int Timestamp = 2, Disjoint = 3;
            if (q.clock == 0 && (!Create(r.dev, Disjoint, out q.clock) ||
                !Create(r.dev, Timestamp, out q.start) || !Create(r.dev, Timestamp, out q.end)))
            {
                disabled = true;
                return;
            }
            q.frame = FrameStartUs;
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, void>)Fn(r.ctx, 27))(r.ctx, q.clock);
            Stamp(r.ctx, q.start);
        }

        public void End(Renderer r)
        {
            if (disabled || count == slots.Length) return;
            ref var q = ref Next;
            Stamp(r.ctx, q.end);
            Stamp(r.ctx, q.clock);
            count++;
        }

        public void Dispose()
        {
            foreach (ref var q in slots.AsSpan())
            {
                Release(ref q.clock);
                Release(ref q.start);
                Release(ref q.end);
            }
            head = count = 0;
        }
    }
}
