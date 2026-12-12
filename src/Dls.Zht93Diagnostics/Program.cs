// [DEV DIAGNOSTIC] This harness is separate from independent qualification.
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using DLS.Core.Persistence;
using DLS.Core.Simulation;
using DLS.Core.Simulation.Backends;
using DLS.Description;
using Dls.Diagnostics;
using StockSim = DLS.Simulation.Simulator;

const int DisplayId = 858882872;
const int ClockId = 819162053;
const int UserControlId = 95969891;
const string DisplayPath = "root/858882872";

if (args is not [var mode, var folder, var framesText, var seedText, .. var extra] ||
    !int.TryParse(framesText, out int frames) || frames < 1 ||
    !int.TryParse(seedText, out int seed))
{
    Console.Error.WriteLine("Usage: Zht93Gameplay <discover|verify|verify-state|time|waveform> <fixture> <frames> <seed> [stock|native|managed] [warmup]");
    return 2;
}

if (mode == "waveform")
{
    Console.WriteLine("frame,mask_hex");
    ulong previous = ulong.MaxValue;
    for (int frame = 0; frame < frames; frame++)
    {
        ulong mask = GameplayTimeline.MaskAt(frame);
        if (mask == previous) continue;
        Console.WriteLine($"{frame},{mask:X9}");
        previous = mask;
    }
    return 0;
}

var project = ProjectRepository.LoadFromDirectory(folder);
var chip = project.Library.GetChipDescription("ZHT93");
int period = project.Description.Prefs_SimStepsPerClockTick;
if (period <= 0 || chip.InputPins.Length != 0)
    throw new InvalidOperationException("Unexpected ZHT93 clock period or external inputs.");
var native = new NativeScalarBackend();

if (mode == "discover")
{
    using var sim = native.CreateInstance(chip, project.Library, Options(false));
    uint[] previous = new uint[256];
    var board = new GameplayEvidence();
    ulong lastMask = ulong.MaxValue;
    for (int frame = 0; frame < frames; frame++)
    {
        ulong mask = GameplayTimeline.MaskAt(frame);
        if (mask != lastMask)
        {
            sim.Keyboard.SetKeyMask(mask);
            lastMask = mask;
        }
        sim.Step();
        if (frame < 320 ? frame % 16 != 15 : frame % 256 != 255) continue;
        if (!sim.TryReadSubChipInternalState(DisplayId, out uint[] pixels) || pixels.Length != 513)
            throw new InvalidOperationException("RGB state is unavailable.");
        bool changed = !pixels.AsSpan(0, 256).SequenceEqual(previous);
        board.Sample(pixels, sim.SimulationFrame);
        if (changed || frame < 320)
        {
            Console.WriteLine($"[DEV DIAGNOSTIC] frame={sim.SimulationFrame} mask=0x{mask:X9} clock={sim.GetSubChipOutputState(ClockId, 0):X} p2={sim.GetSubChipOutputState(UserControlId, 0):X} p1={sim.GetSubChipOutputState(UserControlId, 1):X} front={board.LastFingerprint:X16} nonzero={board.LastLit}");
            pixels.AsSpan(0, 256).CopyTo(previous);
        }
    }
    Console.WriteLine(JsonSerializer.Serialize(board.Result()));
    return 0;
}

if (mode is "verify" or "verify-state")
{
    using var stock = new StockOracle(chip, project.Library, seed, period);
    using var sim = native.CreateInstance(chip, project.Library, Options(false));
    int compared = 0;
    ulong lastMask = ulong.MaxValue;
    var board = new GameplayEvidence();
    Compare();
    for (int frame = 0; frame < frames; frame++)
    {
        ulong mask = GameplayTimeline.MaskAt(frame);
        bool changedInput = mask != lastMask;
        if (changedInput)
        {
            stock.SetKeyboard(mask);
            sim.Keyboard.SetKeyMask(mask);
            lastMask = mask;
        }
        stock.Step();
        sim.Step();
        if (frame < 300 || changedInput || frame % 509 == 508 || frame == frames - 1)
            Compare();
    }

    if (mode == "verify" && board.DistinctFrames < 3 && frames >= 16384)
        throw new InvalidOperationException("Too few distinct display images to demonstrate active gameplay.");
    Console.WriteLine($"[DEV DIAGNOSTIC] {compared} full stock/native snapshots matched through {frames} ticks (seed {seed}, clock={period}).");
    Console.WriteLine(JsonSerializer.Serialize(board.Result()));
    return 0;

    void Compare()
    {
        SimulationSnapshot a = stock.CaptureSnapshot();
        SimulationSnapshot b = sim.CaptureSnapshot();
        DifferentialRun.AssertMatch(chip.Name, a, b);
        var display = a.Memories.Single(memory => memory.ChipPath == DisplayPath);
        board.Sample(display.Data, a.SimulationFrame, a.AudioRegisteredAmplitudes);
        compared++;
    }
}

if (mode == "time" && extra is [var backend, var warmupText] &&
    int.TryParse(warmupText, out int warmup) && warmup >= 4096)
{
    if (backend == "stock")
    {
        using var stock = new StockTiming(chip, project.Library, seed, period);
        Measure(backend, stock.SetKeyboard, stock.Step, stock.ReadDisplay, stock.GetMetrics);
    }
    else
    {
        ISimulationBackend engine = backend switch
        {
            "native" => native,
            "managed" => new CompactIrManagedBackend(),
            _ => throw new ArgumentException("Timing backend must be stock, native or managed.")
        };
        using var sim = engine.CreateInstance(chip, project.Library, Options(true));
        Measure(backend, sim.Keyboard.SetKeyMask, () => sim.Step(),
            () => sim.TryReadSubChipInternalState(DisplayId, out uint[] pixels) ? pixels :
                throw new InvalidOperationException("RGB state is unavailable."),
            sim.GetMetrics);
    }
    return 0;

    void Measure(string engine, Action<ulong> keyboard, Action step, Func<uint[]> display,
        Func<SimulationMetrics> metrics)
    {
        // Both engines warm the same prefix from the same saved ROM and seed.
        var latency = new long[frames];
        var completion = new long[frames];
        ulong lastMask = ulong.MaxValue;
        for (int index = 0; index < warmup; index++)
        {
            ApplyInput(index);
            step();
        }
        uint[] firstImage = display();
        SimulationMetrics before = metrics();
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int index = 0; index < frames; index++)
        {
            ApplyInput(warmup + index);
            long tickStart = Stopwatch.GetTimestamp();
            step();
            long tickEnd = Stopwatch.GetTimestamp();
            latency[index] = tickEnd - tickStart;
            completion[index] = tickEnd - start;
        }
        long elapsed = Stopwatch.GetTimestamp() - start;
        long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        SimulationMetrics after = metrics();
        uint[] lastImage = display();

        int evaluated = checked((int)(after.RealSteps - before.RealSteps));
        long skipped = after.IdleSkippedSteps - before.IdleSkippedSteps;
        long logical = after.TotalSteps - before.TotalSteps;
        long nativeFrames = after.NativeSteps - before.NativeSteps;
        if (logical != frames || evaluated != frames || skipped != 0 ||
            (engine == "native" && (nativeFrames != evaluated || nativeFrames == 0)))
            throw new InvalidOperationException($"Invalid timed frame accounting for {engine}.");
        long stepTicks = latency.Sum();
        var reorder = latency.Where((_, i) => (i + warmup) % 100 == 0).ToArray();
        var ordinary = latency.Where((_, i) => (i + warmup) % 100 != 0).ToArray();
        Array.Sort(reorder);
        Array.Sort(ordinary);
        Array.Sort(latency);
        var board = new GameplayEvidence();
        board.Sample(firstImage, warmup);
        board.Sample(lastImage, warmup + frames);
        Console.WriteLine("[DEV DIAGNOSTIC] " + JsonSerializer.Serialize(new
        {
            Engine = engine,
            Seed = seed,
            ClockStepsPerTransition = period,
            WarmupFrames = warmup,
            WallMs = elapsed * 1000.0 / Stopwatch.Frequency,
            TicksPerSecond = evaluated * (double)Stopwatch.Frequency / elapsed,
            StepTicksPerSecond = evaluated * (double)Stopwatch.Frequency / stepTicks,
            Floor100ms = WindowFloor(completion, elapsed, Stopwatch.Frequency / 10),
            Floor250ms = WindowFloor(completion, elapsed, Stopwatch.Frequency / 4),
            P50Us = Quantile(latency, .5),
            P99Us = Quantile(latency, .99),
            P999Us = Quantile(latency, .999),
            ReorderP50Us = reorder.Length == 0 ? (double?)null : Quantile(reorder, .5),
            ReorderP99Us = reorder.Length == 0 ? (double?)null : Quantile(reorder, .99),
            OrdinaryP99Us = ordinary.Length == 0 ? (double?)null : Quantile(ordinary, .99),
            MaxUs = Quantile(latency, 1),
            Logical = logical,
            Evaluated = evaluated,
            LogicallyAdvanced = logical - skipped - evaluated,
            Skipped = skipped,
            Native = nativeFrames,
            Fallback = engine == "native" ? evaluated - nativeFrames : 0,
            NativeCalls = after.NativeBatches - before.NativeBatches,
            ActualGateEvaluations = after.GateEvaluations - before.GateEvaluations,
            AllocatedBytes = allocatedBytes,
            FirstLastDisplay = board.Result()
        }));

        void ApplyInput(int frame)
        {
            ulong mask = GameplayTimeline.MaskAt(frame);
            if (mask == lastMask) return;
            keyboard(mask);
            lastMask = mask;
        }
    }
}

throw new ArgumentException("Unsupported mode or arguments.");

SimulationOptions Options(bool liveAudio) => new()
{
    Seed = seed,
    StepsPerClockTransition = period,
    EnableAudio = liveAudio,
    EnableIdleSkipping = false
};

static double Quantile(long[] latency, double probability) =>
    latency[(int)Math.Ceiling(latency.Length * probability) - 1] * 1_000_000.0 / Stopwatch.Frequency;

static double? WindowFloor(long[] completion, long elapsed, long windowTicks)
{
    int windows = (int)(elapsed / windowTicks);
    if (windows == 0) return null;
    int min = int.MaxValue;
    int completed = 0;
    for (int window = 0; window < windows; window++)
    {
        long end = (window + 1L) * windowTicks;
        int prior = completed;
        while (completed < completion.Length && completion[completed] < end) completed++;
        min = Math.Min(min, completed - prior);
    }
    return min * (double)Stopwatch.Frequency / windowTicks;
}

internal sealed class GameplayEvidence
{
    private readonly HashSet<ulong> displayStates = new();
    private int samples;
    private int audioSamples;
    private int firstLitFrame = -1;
    private int maxLit;
    internal int DistinctFrames => displayStates.Count;
    internal ulong LastFingerprint { get; private set; }
    internal int LastLit { get; private set; }

    internal void Sample(uint[] pixels, int frame, double[] audio = null)
    {
        LastLit = 0;
        LastFingerprint = 14695981039346656037UL;
        foreach (uint pixel in pixels.AsSpan(0, 256))
        {
            LastFingerprint = (LastFingerprint ^ pixel) * 1099511628211UL;
            if (pixel != 0) LastLit++;
        }
        displayStates.Add(LastFingerprint);
        if (LastLit > 0 && firstLitFrame < 0) firstLitFrame = frame;
        maxLit = Math.Max(maxLit, LastLit);
        if (audio != null && Array.Exists(audio, amplitude => amplitude > 0)) audioSamples++;
        samples++;
    }

    internal object Result() => new
    {
        DisplaySamples = samples,
        DistinctFrontBuffers = displayStates.Count,
        FirstLitSampleFrame = firstLitFrame,
        MaxLitPixels = maxLit,
        NonzeroRegisteredAudioSamples = audioSamples,
        FinalFrontBufferFingerprint = LastFingerprint.ToString("X16")
    };
}

internal sealed class StockTiming : IDisposable
{
    private readonly StockOracle oracle;
    private readonly DLS.Simulation.SimChip root;
    private readonly DLS.Game.DevPinInstance[] inputs;
    private readonly DLS.Simulation.SimAudio audio;
    private readonly uint[] display;
    private readonly int gates;

    internal StockTiming(ChipDescription chip, CoreChipLibrary library, int seed, int period)
    {
        // Reuse the seeded oracle host, but bypass its reflection and replay
        // of PCG draws while timing the untouched stock simulator.
        oracle = new StockOracle(chip, library, seed, period);
        root = ReadOracleField<DLS.Simulation.SimChip>("root");
        inputs = ReadOracleField<DLS.Game.DevPinInstance[]>("inputs");
        audio = ReadOracleField<DLS.Simulation.SimAudio>("audio");
        display = root.GetSubChipFromID(858882872).InternalState;
        gates = CountBuiltins(root);
        var clock = (Stopwatch)typeof(StockSim).GetField("stopwatch", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        clock.Restart();
    }

    internal void Step()
    {
        StockSim.ApplyModifications();
        StockSim.RunSimulationStep(root, inputs, audio);
    }

    internal void SetKeyboard(ulong mask) => oracle.SetKeyboard(mask);

    internal uint[] ReadDisplay() => (uint[])display.Clone();

    // Each completed stock frame evaluates all builtin descendants once.
    internal SimulationMetrics GetMetrics() => new()
    {
        RealSteps = StockSim.simulationFrame,
        TotalSteps = StockSim.simulationFrame,
        GateEvaluations = (long)StockSim.simulationFrame * gates
    };

    public void Dispose() => oracle.Dispose();

    private T ReadOracleField<T>(string name) =>
        (T)typeof(StockOracle).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(oracle);

    private static int CountBuiltins(DLS.Simulation.SimChip chip) =>
        chip.IsBuiltin ? 1 : chip.SubChips.Sum(CountBuiltins);
}
