using System;
using System.Runtime.InteropServices;
using DLS.Core.Persistence;
using DLS.Core.Simulation.IR;
using DLS.Description;

namespace DLS.Core.Simulation.Backends
{
	public sealed class NativeScalarBackend : ISimulationBackend
	{
		public SimulationBackendKind Kind => SimulationBackendKind.NativeScalar;
		public string Name => "Compact IR (Windows x64 scalar native)";
		public bool IsAvailable => CompactIrManagedInstance.NativeAvailable.Value;

		public ISimulationInstance CreateInstance(ChipDescription rootChip, CoreChipLibrary library, SimulationOptions options = null)
		{
			if (!IsAvailable)
				throw new PlatformNotSupportedException("Build and load the matching Windows x64 dls_sim_native library.");
			return new CompactIrManagedInstance(rootChip, library, options, useNative: true);
		}
	}

	internal sealed partial class CompactIrManagedInstance
	{
		const int NativeBatchLimit = 99;
		NativePin[] nativePins;
		int[] nativeGateByChip;
		int[] nativeRouteSources;
		ScheduledOperation[] nativeSchedule;
		uint[] nativeSeeds;
		long nativeSteps;
		long nativeBatches;
		readonly string cacheDirectory;
		long cacheHits;
		long cacheMisses;

		internal static readonly Lazy<bool> NativeAvailable = new Lazy<bool>(ProbeNative);

		long NativePayload => nativePins == null ? 0 :
			(nativePins.LongLength + nativeSchedule.LongLength) * 16
			+ (nativeGateByChip.LongLength + nativeSeeds.LongLength + nativeRouteSources.LongLength) * sizeof(int);

		[StructLayout(LayoutKind.Sequential)]
		struct NativePin
		{
			internal int Id;
			internal int ParentId;
			internal int Owner;
			internal int ReadyAfter;
		}

		[StructLayout(LayoutKind.Sequential)]
		unsafe struct NativeBatch
		{
			internal IrNativeContext Ir;
			internal ScheduledOperation* Schedule;
			internal NativePin* Pins;
			internal int* GateByChip;
			internal int* Ready;
			internal IrPinArrival* Arrivals;
			internal bool* Pure;
			internal uint* FrameSeeds;
			internal int* RouteSources;
			internal int ScheduleCount;
			internal int ChipCount;
			internal int EdgeCount;
			internal int Reserved;
		}

		[DllImport("dls_sim_native", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
		static extern uint dls_scalar_contract();

		[DllImport("dls_sim_native", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
		static extern unsafe int dls_scalar_step(NativeBatch* batch);

		static bool ProbeNative()
		{
			if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
				|| RuntimeInformation.ProcessArchitecture != Architecture.X64) return false;
			try
			{
				IrNativeAbi.ValidateManagedX64Layout();
				if (Marshal.SizeOf<ScheduledOperation>() != 16 || Marshal.SizeOf<NativePin>() != 16
					|| Marshal.SizeOf<IrPinArrival>() != 16 || Marshal.SizeOf<NativeBatch>() != 376
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.Schedule)).ToInt64() != 296
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.FrameSeeds)).ToInt64() != 344
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.ScheduleCount)).ToInt64() != 360)
					return false;
				uint expected = ((uint)IrNativeAbi.Revision << 24) | (2u << 16) | 376u;
				return dls_scalar_contract() == expected;
			}
			catch (DllNotFoundException) { return false; }
			catch (EntryPointNotFoundException) { return false; }
			catch (BadImageFormatException) { return false; }
		}

		void PrepareNative()
		{
			nativePins = null;
			nativeGateByChip = null;
			nativeSeeds = null;
			nativeRouteSources = null;
			nativeSchedule = null;
			foreach (IrChip chip in ir.Chips)
				if (chip.Gate >= 0 && !SupportsNative(chip, (IrOpKind)ir.Gates[chip.Gate].Op)) return;

			nativeSeeds = new uint[NativeBatchLimit];
			nativeSchedule = new ScheduledOperation[schedule.Length];
			string entry = CacheEntryPath();
			if (entry != null && TryReadNativeArtifact(entry))
			{
				cacheHits++;
				return;
			}
			if (entry != null) cacheMisses++;

			nativePins = Array.ConvertAll(ir.Pins, BuildNativePin);
			nativeGateByChip = Array.ConvertAll(ir.Chips, chip => chip.Gate);
			nativeRouteSources = new int[ir.ArrivalTargets.Length];
			for (int source = 0; source < ir.SlotMeta.Length; source++)
			{
				IrSlotMeta span = ir.SlotMeta[source];
				nativeRouteSources.AsSpan(span.ConsStart, span.ConsCount).Fill(source);
			}
			if (entry != null) WriteNativeArtifact(entry);
		}

		NativePin BuildNativePin(IrPin pin)
		{
			return new NativePin
			{
				Id = pin.Id, ParentId = ir.Chips[pin.Owner].Id, Owner = pin.Owner,
				ReadyAfter = pin.Input == 0 ? 0 : pin.SourceCount
			};
		}

		void UpdateNativeSchedule()
		{
			if (nativeSchedule == null) return;
			for (int i = 0; i < scheduleLength; i++)
			{
				ScheduledOperation op = schedule[i];
				if (op.Count == 0)
				{
					nativeSchedule[i] = op;
					continue;
				}

				int start = ir.SlotMeta[op.Start].ConsStart;
				IrSlotMeta last = ir.SlotMeta[op.Start + op.Count - 1];
				nativeSchedule[i] = new ScheduledOperation(op.Kind, op.Chip, start, last.ConsStart + last.ConsCount - start);
			}
		}

		static bool SupportsNative(IrChip chip, IrOpKind op)
		{
			(int inputs, int outputs) shape = op switch
			{
				IrOpKind.Nop => (0, 0),
				IrOpKind.Clock => (0, 1),
				IrOpKind.Nand or IrOpKind.TriStateBuffer or IrOpKind.Merge4To8 => (2, 1),
				IrOpKind.BusCopy => (1, 1),
				IrOpKind.Split4To1 => (1, 4),
				IrOpKind.Split8To4 => (1, 2),
				IrOpKind.Split8To1 => (1, 8),
				IrOpKind.Merge1To4 => (4, 1),
				IrOpKind.Merge1To8 => (8, 1),
				_ => (-1, -1)
			};
			return shape.inputs >= 0 && chip.InputCount >= shape.inputs && chip.OutputCount >= shape.outputs;
		}

		void StepNativeOrManaged(int count)
		{
			if (State.EnableAudioTiming || Audio.HasInput || Audio.IsSmoothing)
			{
				StepManaged(count);
				return;
			}

			while (count > 0)
			{
				int frame = State.SimulationFrame;
				if (State.NeedsOrderPass || frame < 0 || frame == int.MaxValue || frame % 100 == 0)
				{
					StepManaged(1);
					count--;
					continue;
				}

				int batch = Math.Min(count, Math.Min(100 - frame % 100, int.MaxValue - frame));
				RunNative(batch);
				count -= batch;
			}
		}

		unsafe void RunNative(int steps)
		{
			for (int i = 0; i < steps; i++) nativeSeeds[i] = (uint)State.Rng.Next();
			fixed (uint* signals = slots, pending = topology.PendingRootInputs, seeds = nativeSeeds)
			fixed (int* root = ir.RootInputSlots, targets = ir.ArrivalTargets, gateIds = nativeGateByChip, readiness = ready)
			fixed (int* sources = nativeRouteSources)
			fixed (IrGateHot* gates = ir.Gates)
			fixed (ScheduledOperation* ops = nativeSchedule)
			fixed (NativePin* pins = nativePins)
			fixed (IrPinArrival* received = arrivals)
			fixed (bool* pure = gateActivity.PureGates)
			fixed (ulong* dirty = gateActivity.DirtyWords, summary = gateActivity.SummaryWords)
			{
				var batch = new NativeBatch
				{
					Ir = new IrNativeContext
					{
						Slots = signals, Gates = gates, AuxSlots = targets, StrictPrngParity = 1,
						L0Dirty = dirty, L1Summary = summary, L0Words = gateActivity.DirtyWords.Length,
						L1Words = gateActivity.SummaryWords.Length, RootInputSlots = root, RootInputShadow = pending,
						GateCount = ir.Gates.Length, SlotCount = slots.Length, RootInputCount = ir.RootInputSlots.Length,
						SimulationFrame = State.SimulationFrame, StepsPerClockTransition = State.StepsPerClockTransition,
						ForcedClockState = State.ForcedClockState, PcgBoolCalls = State.Pcg.RandomBoolCalls, MaxSteps = steps
					},
					Schedule = ops, ScheduleCount = scheduleLength, Pins = pins, GateByChip = gateIds, Ready = readiness,
					Arrivals = received, Pure = pure, FrameSeeds = seeds, RouteSources = sources, ChipCount = ir.Chips.Length,
					EdgeCount = ir.ArrivalTargets.Length
				};
				if (dls_scalar_step(&batch) != steps)
					throw new InvalidOperationException("Native scalar batch rejected its frame bounds.");

				State.SimulationFrame = batch.Ir.SimulationFrame;
				State.CanDynamicReorderThisFrame = false;
				State.Pcg.Reseed(batch.Ir.PcgState);
				State.Pcg.RandomBoolCalls = batch.Ir.PcgBoolCalls;
				State.TotalSteps += steps;
				State.GateEvaluations += batch.Ir.GateEvaluations;
			}
			nativeSteps += steps;
			nativeBatches++;
		}
	}
}
