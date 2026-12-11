using System;
using System.Diagnostics;
using DLS.Core.Persistence;
using DLS.Core.Simulation;
using DLS.Description;

namespace Dls.Diagnostics;

public sealed record BenchmarkResult(
	string Circuit, SimulationBackendKind Backend, string Stimulus, int Steps, int RealSteps,
	int LogicallyAdvancedSteps, int SkippedSteps, double ElapsedMs, long StepAllocatedBytes, double CreateMs,
	long CreateAllocatedBytes, double CompileMs, long EstimatedRetainedBytes,
	long ProcessWorkingSetBytes, int Gates, int Slots, int Edges, long EvaluatedGates,
	long SystemRandomCalls, long PcgCalls, long ScheduleSwaps, long NativeSteps, long NativeBatches,
	long NativeScheduleOperationsElided, long IrCacheHits, long IrCacheMisses, SimulationSnapshot FinalState)
{
	public double EvaluatedStepsPerSecond => RealSteps * 1000.0 / ElapsedMs;
	public long FallbackSteps => Backend == SimulationBackendKind.NativeScalar ? RealSteps - NativeSteps : 0;
}

public static class BenchmarkRun
{
	public static BenchmarkResult Measure(ChipDescription chip, CoreChipLibrary library,
		ISimulationBackend backend, int steps, int seed, int clockPeriod, bool switching,
		int inputBatchSize = 64, string irCacheDirectory = null)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(steps);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(inputBatchSize);
		const int warmupSteps = 2048;
		using Process process = Process.GetCurrentProcess();
		var options = new SimulationOptions
		{
			Seed = seed, StepsPerClockTransition = clockPeriod, IrCacheDirectory = irCacheDirectory
		};
		var patterns = new uint[32][];
		var random = new Random(seed);
		for (int pattern = 0; pattern < patterns.Length; pattern++)
		{
			var inputs = new uint[chip.InputPins.Length];
			for (int pin = 0; pin < inputs.Length; pin++)
				inputs[pin] = (uint)random.Next(1 << (int)chip.InputPins[pin].BitCount);
			patterns[pattern] = inputs;
		}

		long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
		long start = Stopwatch.GetTimestamp();
		using ISimulationInstance instance = backend.CreateInstance(chip, library, options);
		double createMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
		long createBytes = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
		int patternIndex = 0;
		ApplyInput(patterns[0]);
		Run(warmupSteps);

		SimulationMetrics warm = instance.GetMetrics();
		SimulationSnapshot warmState = instance.CaptureSnapshot(false, false, false);
		beforeBytes = GC.GetAllocatedBytesForCurrentThread();
		start = Stopwatch.GetTimestamp();
		BatchStepResult result = Run(steps);
		double elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
		long stepBytes = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
		process.Refresh();
		long processWorkingSet = process.WorkingSet64;

		SimulationMetrics final = instance.GetMetrics();
		SimulationSnapshot state = instance.CaptureSnapshot();
		string stimulus = !switching ? "steady" : inputBatchSize == 1 ? "dense" : "switching";
		return new BenchmarkResult(chip.Name, backend.Kind, stimulus,
			result.TotalSteps, result.RealSteps, result.TotalSteps - result.RealSteps - result.IdleSkippedSteps, result.IdleSkippedSteps,
			elapsedMs, stepBytes, createMs,
			createBytes, final.CompileTimeMs, final.WorkingSetBytes, processWorkingSet, final.GateCount,
			final.SlotCount, final.ConsumerEdgeCount, final.GateEvaluations - warm.GateEvaluations,
			state.RngNextCalls - warmState.RngNextCalls, state.PcgBoolCalls - warmState.PcgBoolCalls,
			final.RescheduleCount - warm.RescheduleCount, final.NativeSteps - warm.NativeSteps,
			final.NativeBatches - warm.NativeBatches, final.NativeScheduleOperationsElided - warm.NativeScheduleOperationsElided,
			final.IrCacheHits, final.IrCacheMisses, state);

		void ApplyInput(uint[] inputs)
		{
			for (int pin = 0; pin < inputs.Length; pin++) instance.SetRootInput(pin, inputs[pin]);
		}

		BatchStepResult Run(int count)
		{
			if (!switching) return instance.StepBatch(count);
			int total = 0, real = 0, advanced = 0;
			for (int remaining = count; remaining > 0;)
			{
				ApplyInput(patterns[patternIndex++ & (patterns.Length - 1)]);
				int batchSize = Math.Min(remaining, inputBatchSize);
				BatchStepResult batch = instance.StepBatch(batchSize);
				remaining -= batchSize;
				total += batch.TotalSteps;
				real += batch.RealSteps;
				advanced += batch.IdleSkippedSteps;
			}
			return new BatchStepResult(total, real, advanced);
		}
	}
}
