using System;
using System.Diagnostics;
using System.IO;

// Opt-in desktop timings in microseconds. CPU columns include waits. The last
// pair reports a completed pet draw and identifies its row by start_us.
sealed class FrameTrace : IDisposable
{
    StreamWriter file;
    long start, pet, ready, locked, painted, bytes, effects, step, simulation;
    int rows;
    string path;
    PetFrame petFrame;
    internal long ReadbackBytes => Renderer.ReadbackBytes - bytes;
    internal Renderer.GpuTimer Gpu { get; private set; }

    public static FrameTrace Open()
    {
        var trace = new FrameTrace();
        try
        {
            trace.file = new StreamWriter(Path.Combine(Store.Folder, "frames.csv"), false);
            trace.file.WriteLine("start_us,path,pet_us,prepare_us,lock_us,draw_us,submit_us,readback_bytes,simulation_us,pet_window_us,pet_frame,pet_gpu_start_us,pet_gpu_us");
            trace.Gpu = new Renderer.GpuTimer();
            return trace;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            trace.Dispose();
            return null;
        }
    }

    public static void Failure(Exception e)
    {
        try { File.AppendAllText(Path.Combine(Store.Folder, "errors.txt"), $"{DateTime.Now} DirectComposition failed, desktop effects disabled. {e}\n"); }
        catch (Exception io) when (io is IOException or UnauthorizedAccessException) { }
    }

    // Multiple simulation ticks may precede one frame at low refresh rates.
    public void StartStep() => step = Stopwatch.GetTimestamp();
    public void FinishStep() => simulation += Stopwatch.GetTimestamp() - step;
    public void Begin(long started)
    {
        start = started;
        bytes = Renderer.ReadbackBytes;
        if (Gpu != null) Gpu.FrameStartUs = Us(start);
    }
    public void PetDrawn(PetFrame frame)
    {
        petFrame = frame;
        pet = ready = locked = painted = Stopwatch.GetTimestamp();
        path = "none";
    }
    public void Prepared()
    {
        path = "dcomp";
        ready = locked = painted = Stopwatch.GetTimestamp();
    }
    public void Locked() => locked = painted = Stopwatch.GetTimestamp();
    public void Painted() => painted = Stopwatch.GetTimestamp();
    public void Failed() => path = "failed";
    public void FinishEffects() => effects = Stopwatch.GetTimestamp();
    public void Dropped() => path = "dropped";

    static long Us(long ticks) => (long)(ticks * (1e6 / Stopwatch.Frequency));
    public void End()
    {
        if (file == null) return;
        long end = Stopwatch.GetTimestamp();
        if (path == "none") ready = locked = painted = effects;
        try
        {
            string gpu = Gpu.Result is { } sample ? FormattableString.Invariant($"{sample.StartUs},{sample.DurationUs:F3}") : ",";
            file.WriteLine($"{Us(start)},{path},{Us(pet-start)},{Us(ready-pet)},{Us(locked-ready)},{Us(painted-locked)},{Us(effects-painted)},{ReadbackBytes},{Us(simulation)},{Us(end-effects)},{petFrame},{gpu}");
            simulation = 0;
            if (++rows == 60000) Dispose(); // Bound the diagnostic file if left running.
        }
        catch (IOException) { Dispose(); }
    }

    public void Dispose()
    {
        Gpu?.Dispose();
        Gpu = null;
        try { file?.Dispose(); } catch (IOException) { }
        file = null;
    }
}
