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
		const int NativeScalarAbiRevision = 4;
		NativePin[] nativePins;
		int[] nativeGateByChip;
		int[] nativeRouteSources;
		ScheduledOperation[] nativeSchedule;
		uint[] nativeSeeds;
		NativeMemory[] nativeMemory;
		bool hasAddressedMemory;
		long nativeSteps;
		long nativeBatches;
		readonly string cacheDirectory;
		long cacheHits;
		long cacheMisses;

		internal static readonly Lazy<bool> NativeAvailable = new Lazy<bool>(ProbeNative);

		long NativePayload => nativePins == null ? 0 :
			(nativePins.LongLength + nativeSchedule.LongLength) * 16
			+ (nativeGateByChip.LongLength + nativeSeeds.LongLength + nativeRouteSources.LongLength) * sizeof(int)
			+ (nativeMemory?.LongLength ?? 0) * 2 * sizeof(int);

		[StructLayout(LayoutKind.Sequential)]
		struct NativeMemory
		{
			internal int Start;
			internal int Length;
		}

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
			internal NativeMemory* Memory;
			internal long* KeyboardMask;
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
					|| Marshal.SizeOf<IrPinArrival>() != 16 || Marshal.SizeOf<NativeMemory>() != 8
					|| Marshal.SizeOf<NativeBatch>() != 392
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.Schedule)).ToInt64() != 296
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.FrameSeeds)).ToInt64() != 344
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.ScheduleCount)).ToInt64() != 360
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.Memory)).ToInt64() != 376
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.KeyboardMask)).ToInt64() != 384)
					return false;
				uint expected = ((uint)IrNativeAbi.Revision << 24) | ((uint)NativeScalarAbiRevision << 16) | 392u;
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
			nativeMemory = null;
			hasAddressedMemory = false;
			bool hasMemory = false;
			foreach (IrChip chip in ir.Chips)
			{
				if (chip.Gate < 0) continue;
				IrOpKind op = (IrOpKind)ir.Gates[chip.Gate].Op;
				if (!SupportsNative(chip, op)) return;
				hasMemory |= op is IrOpKind.Key or IrOpKind.Pulse or IrOpKind.Ram8 or IrOpKind.Rom256x16;
				hasAddressedMemory |= op is IrOpKind.Ram8 or IrOpKind.Rom256x16;
			}
			if (hasMemory)
				nativeMemory = Array.ConvertAll(ir.Chips, chip => new NativeMemory { Start = chip.MemoryStart, Length = chip.MemoryLength });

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
			if (op == IrOpKind.Key && chip.MemoryLength < 1) return false;
			if (op == IrOpKind.Pulse && chip.MemoryLength < 3) return false;
			if (op == IrOpKind.Ram8 && chip.MemoryLength != 257) return false;
			if (op == IrOpKind.Rom256x16 && chip.MemoryLength == 0) return false;
			(int inputs, int outputs) shape = op switch
			{
				IrOpKind.Nop => (0, 0),
				IrOpKind.Clock => (0, 1),
				IrOpKind.Key => (0, 1),
				IrOpKind.Pulse => (1, 1),
				IrOpKind.Ram8 => (5, 1),
				IrOpKind.Rom256x16 => (1, 2),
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

				// An address fault can stop the current frame. Draw only its seed so
				// an exception leaves the stock RNG at the same point.
				int batch = hasAddressedMemory ? 1 : Math.Min(count, Math.Min(100 - frame % 100, int.MaxValue - frame));
				RunNative(batch);
				count -= batch;
			}
		}

		unsafe void RunNative(int steps)
		{
			for (int i = 0; i < steps; i++) nativeSeeds[i] = (uint)State.Rng.Next();
			fixed (uint* signals = slots, pending = topology.PendingRootInputs, seeds = nativeSeeds, arena = memory)
			fixed (NativeMemory* chipMemory = nativeMemory)
			fixed (long* keyboardMask = &Keyboard.NativeMask)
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
						Slots = signals, Gates = gates, AuxSlots = targets, StrictPrngParity = 1, MemoryArena = arena,
						L0Dirty = dirty, L1Summary = summary, L0Words = gateActivity.DirtyWords.Length,
						L1Words = gateActivity.SummaryWords.Length, RootInputSlots = root, RootInputShadow = pending,
						GateCount = ir.Gates.Length, SlotCount = slots.Length, RootInputCount = ir.RootInputSlots.Length,
						SimulationFrame = State.SimulationFrame, StepsPerClockTransition = State.StepsPerClockTransition,
						ForcedClockState = State.ForcedClockState, PcgBoolCalls = State.Pcg.RandomBoolCalls, MaxSteps = steps
					},
					Schedule = ops, ScheduleCount = scheduleLength, Pins = pins, GateByChip = gateIds, Ready = readiness,
					Arrivals = received, Pure = pure, FrameSeeds = seeds, RouteSources = sources, ChipCount = ir.Chips.Length,
					EdgeCount = ir.ArrivalTargets.Length, Memory = chipMemory, KeyboardMask = keyboardMask
				};
				int result = dls_scalar_step(&batch);
				if (result != steps && result != -1)
					throw new InvalidOperationException("Native scalar batch rejected its frame bounds.");

				State.TotalSteps += batch.Ir.SimulationFrame - State.SimulationFrame;
				State.SimulationFrame = batch.Ir.SimulationFrame;
				State.CanDynamicReorderThisFrame = false;
				State.Pcg.Reseed(batch.Ir.PcgState);
				State.Pcg.RandomBoolCalls = batch.Ir.PcgBoolCalls;
				State.GateEvaluations += batch.Ir.GateEvaluations;
				nativeBatches++;
				nativeSteps += batch.Ir.RealSteps;
				if (result == -1) throw new IndexOutOfRangeException();
			}
		}
	}
}
