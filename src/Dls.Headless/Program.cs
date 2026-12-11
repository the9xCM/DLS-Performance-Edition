using System;
using System.Globalization;
using DLS.Core.Persistence;
using DLS.Core.Simulation;
using DLS.Core.Simulation.Backends;
using DLS.Core.Simulation.Reference;
using DLS.Description;
using Dls.Diagnostics;

if (args.Length == 0 || args is ["--help"])
{
	Console.WriteLine("Dls.Headless verify-stock <project-directory> <chip-name> <steps> <seed>");
	Console.WriteLine("Dls.Headless verify-ir    <project-directory> <chip-name> <steps> <seed>");
	Console.WriteLine("Dls.Headless verify-native <project-directory> <chip-name> <steps> <seed>");
	Console.WriteLine("Dls.Headless benchmark    <project-directory> <chip-name> <steps> <seed> [steady|switching|dense] [both|reference|ir|native|compare-native]");
	return 0;
}
if (args is not [var command, var path, var name, var stepsText, var seedText, .. var benchmarkArgs]
	|| command is not ("verify-stock" or "verify-ir" or "verify-native" or "benchmark")
	|| (command != "benchmark" && benchmarkArgs.Length != 0) || benchmarkArgs.Length > 2
	|| !int.TryParse(stepsText, out int steps) || !int.TryParse(seedText, out int seed) || steps < 0)
{
	Console.Error.WriteLine("Invalid arguments. Run with --help.");
	return 2;
}

try
{
	var project = ProjectRepository.LoadFromDirectory(path);
	var chip = project.Library.GetChipDescription(name);
	int period = project.Description.Prefs_SimStepsPerClockTick;
	if (command == "benchmark")
	{
		if (steps == 0) throw new ArgumentException("A benchmark needs a positive step count.");
		string pattern = benchmarkArgs.Length == 0 ? "steady" : benchmarkArgs[0];
		if (pattern is not ("steady" or "switching" or "dense"))
			throw new ArgumentException("Unknown benchmark input pattern.");
		string selection = benchmarkArgs.Length == 2 ? benchmarkArgs[1] : "both";
		Benchmark(chip, project.Library, steps, seed, period, pattern, selection);
		return 0;
	}
	ISimulationBackend backend = command switch
	{
		"verify-ir" => new CompactIrManagedBackend(),
		"verify-native" => new NativeScalarBackend(),
		_ => new ReferenceSimulationBackend()
	};
	int snapshots = DifferentialRun.CompareWithStock(chip, project.Library, backend, seed, steps, period);
	Console.WriteLine($"{name}, {backend.Kind}, {snapshots:N0} snapshots match stock (seed {seed}).");
	return 0;
}
catch (Exception error)
{
	Console.Error.WriteLine(error.Message);
	return 1;
}

static void Benchmark(ChipDescription description, CoreChipLibrary library, int steps, int seed, int period,
	string pattern, string selection)
{
	ISimulationBackend[] backends = selection switch
	{
		"both" => new ISimulationBackend[] { new ReferenceSimulationBackend(), new CompactIrManagedBackend() },
		"reference" => new ISimulationBackend[] { new ReferenceSimulationBackend() },
		"ir" => new ISimulationBackend[] { new CompactIrManagedBackend() },
		"native" => new ISimulationBackend[] { new NativeScalarBackend() },
		"compare-native" => new ISimulationBackend[] { new CompactIrManagedBackend(), new NativeScalarBackend() },
		_ => throw new ArgumentException("Unknown benchmark backend.")
	};
	SimulationSnapshot expected = null;
	foreach (ISimulationBackend backend in backends)
	{
		BenchmarkResult result = BenchmarkRun.Measure(description, library, backend, steps, seed, period,
			pattern != "steady", pattern == "dense" ? 1 : 64, Environment.GetEnvironmentVariable("DLS_IR_CACHE_DIRECTORY"));
		if (expected != null) DifferentialRun.AssertMatch(description.Name, expected, result.FinalState);
		expected = result.FinalState;
		Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
			$"{result.Circuit} | {result.Backend} | {result.Stimulus} | logical={result.Steps} real={result.RealSteps} advanced={result.LogicallyAdvancedSteps} skipped={result.SkippedSteps} sps={result.EvaluatedStepsPerSecond:F0} ms={result.ElapsedMs:F2} step_B={result.StepAllocatedBytes} create_ms={result.CreateMs:F2} create_B={result.CreateAllocatedBytes} compile_ms={result.CompileMs:F2} retained_B={result.EstimatedRetainedBytes} process_WS_B={result.ProcessWorkingSetBytes} gates={result.Gates} slots={result.Slots} edges={result.Edges} evaluated_gates={result.EvaluatedGates} random={result.SystemRandomCalls} pcg={result.PcgCalls} swaps={result.ScheduleSwaps} native_frames={result.NativeSteps} fallback_frames={result.FallbackSteps} native_batches={result.NativeBatches} elided_ops={result.NativeScheduleOperationsElided} cache_hits={result.IrCacheHits} cache_misses={result.IrCacheMisses}"));
	}
	if (backends.Length > 1) Console.WriteLine("Final full snapshots match.");
}
