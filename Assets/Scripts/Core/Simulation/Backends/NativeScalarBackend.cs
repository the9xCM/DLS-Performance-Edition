using System;
using System.Runtime.CompilerServices;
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
		const int NativeScalarAbiRevision = 14;
		const int EagerReadyPlan = 1;
		const int MinimumWorklistOperations = 512;
		NativePin[] nativePins;
		int[] nativeDirtyOwners;
		int[] nativeGateByChip;
		int[] nativeRouteSources;
		ScheduledOperation[] nativeSchedule;
		uint[] nativeSeeds;
		uint[] nativeBuzzerNotes;
		NativeMemory[] nativeMemory;
		NativeChip[] nativeChips;
		int[] nativeReadyFinal;
		int[] nativeReadyCounts;
		byte[] nativeReadyEvents;
		int nativeReadyPlan;
		int nativeReadyCurrent;
		int[] nativeReplaySources;
		int nativePendingArrivals;
		int nativePendingFrame;
		ulong[] nativeGroupWatch;
		NativeGroup[] nativeGroups;
		ulong nativeGroupDirty;
		int nativeGroupCount;
		int nativeGroupSampleFrames;
		int nativeGroupSampleElided;
		long nativeGroupedOperationsAvoided;
		int[] nativeWatchOffsets;
		int[] nativeWatchOperations;
		ulong[] nativeScheduleDirty;
		ulong[] nativeScheduleRequired;
		int nativeSparseState;
		int nativeSparsePolicy;
		int nativeSparseSamples;
		int nativeSparseRetry;
		int nativeSparseLastGates;
		int nativeSparseRejectedGates;
		NativeContextLease nativeContext;
		bool managedScheduleStale;
		[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
		delegate int OrderChoice(int count);
		OrderChoice orderChoice;
		IntPtr orderChoicePointer;
		bool hasAddressedMemory;
		long nativeSteps;
		long nativeBatches;
		readonly string cacheDirectory;
		long cacheHits;
		long cacheMisses;

		internal static readonly Lazy<bool> NativeAvailable = new Lazy<bool>(ProbeNative);
		static bool supportsOrderedWorklist;
		static bool retainedEvaluatorAvailable;
		static bool supportsSessionCommands, supportsSignedFrames;

		long NativePayload => nativePins == null ? 0 :
			(nativePins.LongLength + nativeSchedule.LongLength) * 16
			+ (nativeGateByChip.LongLength + nativeSeeds.LongLength + nativeRouteSources.LongLength) * sizeof(int)
			+ (nativeBuzzerNotes?.LongLength ?? 0) * sizeof(uint)
			+ (nativeMemory?.LongLength ?? 0) * 2 * sizeof(int)
			+ nativeChips.LongLength * 12 * sizeof(int)
			+ (nativeReadyFinal.LongLength + nativeReadyCounts.LongLength + nativeReplaySources.LongLength + nativeDirtyOwners.LongLength) * sizeof(int)
			+ nativeReadyEvents.LongLength + (nativeGroupWatch.LongLength + nativeGroups.LongLength) * sizeof(ulong)
			+ ((nativeWatchOffsets?.LongLength ?? 0) + (nativeWatchOperations?.LongLength ?? 0)) * sizeof(int)
			+ ((nativeScheduleDirty?.LongLength ?? 0) + (nativeScheduleRequired?.LongLength ?? 0)) * sizeof(ulong);

		[StructLayout(LayoutKind.Sequential)]
		struct NativeChip
		{
			internal int InputStart, InputCount, OutputStart, OutputCount;
			internal int ChildStart, ChildCount, ConnectedInputs, IsBus;
			internal int InputSlot, InputSlots, OutputSlot, OutputSlots;
		}

		[StructLayout(LayoutKind.Sequential)]
		struct NativeGroup
		{
			internal int Start, End;
		}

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
			internal int ReorderAll;
			internal NativeMemory* Memory;
			internal long* KeyboardMask;
			internal NativeChip* Chips;
			internal int* Children;
			internal IntPtr Choose;
			internal long Swaps;
			internal uint* BuzzerNotes;
			internal int BuzzerNoteCount;
			internal int* ReadyFinal;
			internal int* ReadyCounts;
			internal byte* ReadyEvents;
			internal int ReadyPlan;
			internal int ReadyCurrent;
			internal int* ReplaySources;
			internal int PendingArrivals;
			internal int PendingFrame;
			internal ulong* GroupWatch;
			internal NativeGroup* Groups;
			internal ulong GroupDirty;
			internal int GroupCount;
			internal int GroupSampleFrames;
			internal long GroupedOperationsAvoided;
			internal int GroupSampleElided;
			internal int* DirtyOwners;
		}

		[StructLayout(LayoutKind.Sequential)]
		unsafe struct NativeWorklistBatch
		{
			internal NativeBatch Dense;
			internal int* WatchOffsets;
			internal int* WatchOperations;
			internal ulong* ScheduleDirty;
			internal ulong* ScheduleRequired;
			internal int SparseState;
			internal int SparsePolicy;
			internal int SparseSamples;
			internal int SparseRetry;
			internal int SparseLastGates;
			internal int SparseRejectedGates;
		}

		[DllImport("dls_sim_native", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
		static extern uint dls_scalar_contract();

		[DllImport("dls_sim_native", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
		static extern unsafe int dls_scalar_step(NativeBatch* batch);

		[DllImport("dls_sim_native", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
		static extern unsafe int dls_scalar_reorder(NativeBatch* batch);

		[DllImport("dls_sim_native", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
		static extern int dls_scalar_has_retained_evaluator();

		[DllImport("dls_sim_dense", EntryPoint = "dls_scalar_contract", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
		static extern uint DenseContract();

		[DllImport("dls_sim_dense", EntryPoint = "dls_scalar_step", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
		static extern unsafe int DenseStep(NativeBatch* batch);

		[DllImport("dls_sim_dense", EntryPoint = "dls_scalar_reorder", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
		static extern unsafe int DenseReorder(NativeBatch* batch);

		static bool ProbeNative()
		{
			if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
				|| RuntimeInformation.ProcessArchitecture != Architecture.X64) return false;
			try
			{
				IrNativeAbi.ValidateManagedX64Layout();
				if (Marshal.SizeOf<ScheduledOperation>() != 16 || Marshal.SizeOf<NativePin>() != 16
					|| Marshal.SizeOf<IrPinArrival>() != 16 || Marshal.SizeOf<NativeMemory>() != 8
					|| Marshal.SizeOf<NativeChip>() != 48 || Marshal.SizeOf<NativeGroup>() != 8 || Marshal.SizeOf<NativeBatch>() != 544
					|| Marshal.SizeOf<NativeWorklistBatch>() != 600
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.Schedule)).ToInt64() != 296
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.FrameSeeds)).ToInt64() != 344
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.ScheduleCount)).ToInt64() != 360
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.Memory)).ToInt64() != 376
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.KeyboardMask)).ToInt64() != 384
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.Chips)).ToInt64() != 392
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.Children)).ToInt64() != 400
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.Choose)).ToInt64() != 408
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.Swaps)).ToInt64() != 416
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.BuzzerNotes)).ToInt64() != 424
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.BuzzerNoteCount)).ToInt64() != 432
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.ReadyFinal)).ToInt64() != 440
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.ReadyPlan)).ToInt64() != 464
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.ReplaySources)).ToInt64() != 472
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.PendingFrame)).ToInt64() != 484
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.GroupWatch)).ToInt64() != 488
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.GroupedOperationsAvoided)).ToInt64() != 520
					|| Marshal.OffsetOf<NativeBatch>(nameof(NativeBatch.DirtyOwners)).ToInt64() != 536
					|| Marshal.OffsetOf<NativeWorklistBatch>(nameof(NativeWorklistBatch.Dense)).ToInt64() != 0
					|| Marshal.OffsetOf<NativeWorklistBatch>(nameof(NativeWorklistBatch.WatchOffsets)).ToInt64() != 544
					|| Marshal.OffsetOf<NativeWorklistBatch>(nameof(NativeWorklistBatch.SparseState)).ToInt64() != 576)
					return false;
				uint contract = dls_scalar_contract();
				uint irRevision = (uint)IrNativeAbi.Revision << 24;
				supportsOrderedWorklist = contract == (irRevision | ((uint)NativeScalarAbiRevision << 16) | 600u);
				uint retainedContract = irRevision | (13u << 16) | 544u;
				if (supportsOrderedWorklist) retainedEvaluatorAvailable = ProbeRetainedEvaluator(retainedContract);
				if (supportsOrderedWorklist) supportsSessionCommands = ProbeSessionCommands();
				return supportsOrderedWorklist || contract == retainedContract;
			}
			catch (DllNotFoundException) { return false; }
			catch (EntryPointNotFoundException) { return false; }
			catch (BadImageFormatException) { return false; }
		}

		static bool ProbeRetainedEvaluator(uint contract)
		{
			try { return dls_scalar_has_retained_evaluator() != 0 && DenseContract() == contract; }
			catch (DllNotFoundException) { return false; }
			catch (EntryPointNotFoundException) { return false; }
			catch (BadImageFormatException) { return false; }
		}

		void PrepareNative()
		{
			nativeContext?.Dispose();
			nativeContext = null;
			nativePins = null;
			nativeDirtyOwners = null;
			nativeGateByChip = null;
			nativeSeeds = null;
			nativeBuzzerNotes = null;
			nativeRouteSources = null;
			nativeSchedule = null;
			nativeMemory = null;
			nativeChips = null;
			nativeReadyFinal = null;
			nativeReadyCounts = null;
			nativeReadyEvents = null;
			nativeReadyPlan = 0;
			nativeReadyCurrent = 0;
			nativeReplaySources = null;
			nativePendingArrivals = 0;
			nativePendingFrame = 0;
			nativeGroupWatch = null;
			nativeGroups = null;
			nativeGroupDirty = ulong.MaxValue;
			nativeGroupCount = 0;
			nativeGroupSampleFrames = nativeGroupSampleElided = 0;
			nativeWatchOffsets = null;
			nativeWatchOperations = null;
			nativeScheduleDirty = null;
			nativeScheduleRequired = null;
			nativeSparseState = 0;
			nativeSparsePolicy = nativeSparseSamples = nativeSparseRetry = nativeSparseRejectedGates = 0;
			nativeSparseLastGates = -1;
			managedScheduleStale = false;
			hasAddressedMemory = false;
			bool hasMemory = false;
			int buzzerCount = 0;
			foreach (IrChip chip in ir.Chips)
			{
				if (chip.Gate < 0) continue;
				IrOpKind op = (IrOpKind)ir.Gates[chip.Gate].Op;
				if (!SupportsNative(chip, op)) return;
				if (op == IrOpKind.Buzzer) buzzerCount++;
				bool addressed = op is IrOpKind.Ram8 or IrOpKind.Rom256x16 or IrOpKind.DisplayRgb or IrOpKind.DisplayDot;
				hasMemory |= addressed || op is IrOpKind.Key or IrOpKind.Pulse;
				hasAddressedMemory |= addressed;
			}
			if (hasMemory)
				nativeMemory = Array.ConvertAll(ir.Chips, chip => new NativeMemory { Start = chip.MemoryStart, Length = chip.MemoryLength });

			nativeSeeds = new uint[NativeBatchLimit];
			if (buzzerCount != 0) nativeBuzzerNotes = new uint[buzzerCount];
			nativeSchedule = new ScheduledOperation[schedule.Length];
			nativeChips = Array.ConvertAll(ir.Chips, BuildNativeChip);
			nativeReadyFinal = new int[ir.Chips.Length];
			nativeReadyCounts = new int[ir.Pins.Length];
			nativeReadyEvents = new byte[ir.ArrivalTargets.Length];
			nativeReplaySources = new int[ir.ArrivalTargets.Length];
			nativeGroups = new NativeGroup[64];
			nativeGroupWatch = new ulong[ir.Pins.Length];
			long watchCapacity = 2 * ir.ArrivalTargets.LongLength + ir.Pins.LongLength;
			if (supportsOrderedWorklist && watchCapacity < int.MaxValue)
				nativeSparsePolicy = Environment.GetEnvironmentVariable("DLS_DEV_ORDERED_WORKLIST") switch
				{
					"0" => 0,
					"1" => 1,
					_ => 2
				};
			if (nativeSparsePolicy == 2)
			{
				// Each non-root chip has an ending operation. Compound chips
				// with input routes also have a separate input operation.
				int operations = ir.Chips.Length - 1;
				for (int i = 0; i < ir.Chips.Length && operations < MinimumWorklistOperations; i++)
					if (ir.Chips[i].Gate < 0 && nativeChips[i].InputCount != 0) operations++;
				if (operations < MinimumWorklistOperations) nativeSparsePolicy = 0;
			}
			if (nativeSparsePolicy != 0)
			{
				int scheduleWords = (int)((nativeSchedule.LongLength + 63) / 64);
				nativeWatchOffsets = new int[ir.Pins.Length + 1];
				nativeWatchOperations = new int[(int)watchCapacity];
				nativeScheduleDirty = new ulong[scheduleWords];
				nativeScheduleRequired = new ulong[scheduleWords];
			}
			nativeDirtyOwners = Array.ConvertAll(ir.Pins, pin => gateActivity.PureGates[pin.Owner] ? pin.Owner : -1);
			if (orderChoice == null)
			{
				orderChoice = count => State.Rng.Next(0, count);
				orderChoicePointer = Marshal.GetFunctionPointerForDelegate(orderChoice);
			}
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

		NativeChip BuildNativeChip(IrChip chip)
		{
			var input = NativeArrivalRange(chip.InputStart, chip.InputCount);
			var output = NativeArrivalRange(chip.OutputStart, chip.OutputCount);
			return new NativeChip
			{
				InputStart = input.Start, InputCount = input.Count, OutputStart = output.Start, OutputCount = output.Count,
				ChildStart = chip.ChildStart, ChildCount = chip.ChildCount, ConnectedInputs = chip.ConnectedInputs,
				IsBus = ChipTypeHelper.IsBusOriginType(chip.Type) ? 1 : 0,
				InputSlot = chip.InputStart, InputSlots = chip.InputCount,
				OutputSlot = chip.OutputStart, OutputSlots = chip.OutputCount
			};
		}

		(int Start, int Count) NativeArrivalRange(int firstPin, int pinCount)
		{
			if (pinCount == 0) return (0, 0);
			int start = ir.SlotMeta[firstPin].ConsStart;
			IrSlotMeta last = ir.SlotMeta[firstPin + pinCount - 1];
			return (start, last.ConsStart + last.ConsCount - start);
		}

		void UpdateNativeSchedule()
		{
			if (nativeSchedule == null) return;
			nativeReadyPlan = 0;
			nativeReadyCurrent = 0;
			nativeSparseState = 0;
			nativeSparseSamples = nativeSparseRetry = nativeSparseRejectedGates = 0;
			nativeSparseLastGates = -1;
			nativeGroupCount = 0;
			nativeGroupSampleFrames = nativeGroupSampleElided = 0;
			if (nativeContext != null) ResetBoundSchedule();
			for (int i = 0; i < scheduleLength; i++)
			{
				ScheduledOperation op = schedule[i];
				if (op.Count == 0)
				{
					nativeSchedule[i] = op;
					continue;
				}

				var range = NativeArrivalRange(op.Start, op.Count);
				nativeSchedule[i] = new ScheduledOperation(op.Kind, op.Chip, range.Start, range.Count);
			}
		}

		// Observers and managed execution must see the actual arrival state for
		// the last completed frame. Ordinary native replay defers derived records.
		unsafe void MaterializeNativeArrivals()
		{
			if (nativeContext == null) MaterializeNativeArrivals(ref nativePendingArrivals, nativePendingFrame);
			else
			{
				var lease = nativeContext;
				ref NativeBatch bound = ref lease.Batch->Dense;
				if (useSessionCommands)
				{
					if (bound.PendingArrivals != 0) dls_scalar_materialize_session(&lease.Batch->Dense);
				}
				else MaterializeNativeArrivals(ref bound.PendingArrivals, bound.PendingFrame);
				GC.KeepAlive(lease);
			}
		}

		void MaterializeNativeArrivals(ref int pending, int pendingFrame)
		{
			if (pending == 0) return;
			for (int target = 0; target < nativeReadyCounts.Length; target++)
			{
				int origin = nativeReadyCounts[target];
				if (origin >= 0) continue;
				NativePin source = nativePins[~origin];
				arrivals[target] = new IrPinArrival
				{
					LastFrame = pendingFrame, Count = 1, LatestSource = source.Id, LatestOwner = source.ParentId
				};
			}
			pending = 0;
		}

		static bool SupportsNative(IrChip chip, IrOpKind op)
		{
			if (op == IrOpKind.Key && chip.MemoryLength < 1) return false;
			if (op == IrOpKind.Pulse && chip.MemoryLength < 3) return false;
			if (op == IrOpKind.Ram8 && chip.MemoryLength != 257) return false;
			if (op == IrOpKind.Rom256x16 && chip.MemoryLength == 0) return false;
			if ((op is IrOpKind.DisplayRgb or IrOpKind.DisplayDot) && chip.MemoryLength != 513) return false;
			(int inputs, int outputs) shape = op switch
			{
				IrOpKind.Nop => (0, 0),
				IrOpKind.Clock => (0, 1),
				IrOpKind.Key => (0, 1),
				IrOpKind.Pulse => (1, 1),
				IrOpKind.Ram8 => (5, 1),
				IrOpKind.Rom256x16 => (1, 2),
				IrOpKind.Buzzer => (2, 0),
				IrOpKind.DisplayRgb => (8, 3),
				IrOpKind.DisplayDot => (6, 1),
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

		// Keep the signed rollover tick isolated. Stock CLOCK uses signed
		// division and reorder uses the pre-step frame, including negative values.
		static int NativeSpan(int frame) => frame <= int.MaxValue - NativeBatchLimit
			? NativeBatchLimit : frame == int.MaxValue ? 1 : int.MaxValue - frame;

		void StepNativeOrManaged(int count)
		{
			bool hasBuzzer = nativeBuzzerNotes != null;
			while (count > 0)
			{
				int frame = State.SimulationFrame;
				if ((frame < 0 || frame == int.MaxValue) && !supportsSignedFrames)
				{
					StepManaged(1);
					count--;
					continue;
				}
				bool audioFrame = hasBuzzer || Audio.HasInput || Audio.IsSmoothing;
				if (count > 1 && !audioFrame && !hasAddressedMemory && CanBatchAcrossReorder(frame))
				{
					int span = Math.Min(count, NativeSpan(frame));
					RunNative(span, false, reorder: frame % 100 == 0);
					count -= span;
					continue;
				}
				if (State.NeedsOrderPass || frame % 100 == 0)
				{
					RunNative(1, audioFrame, reorder: true);
					count--;
					continue;
				}

				// Memory and pitch faults must leave future frame seeds untouched.
				// Audible state must be updated after each successful frame.
				int batch = 1;
				if (!hasAddressedMemory && !audioFrame && count > 1)
				{
					int phase = frame % 100;
					int untilReorder = phase < 0 ? -phase : 100 - phase;
					batch = Math.Min(count, Math.Min(untilReorder, NativeSpan(frame)));
				}
				RunNative(batch, audioFrame);
				count -= batch;
			}
		}

		void RunNative(int steps, bool audioFrame, bool reorder = false)
		{
			if (nativeContext == null) RunTransientNative(steps, audioFrame, reorder);
			else RunBoundNative(steps, audioFrame, reorder, nativeContext);
		}

		unsafe void RunTransientNative(int steps, bool audioFrame, bool reorder)
		{
			if (audioFrame) Audio.InitFrame();
			for (int i = 0; i < steps; i++) nativeSeeds[i] = (uint)State.Rng.Next();
			fixed (uint* signals = slots, pending = topology.PendingRootInputs, seeds = nativeSeeds, arena = memory)
			fixed (uint* notes = nativeBuzzerNotes)
			fixed (NativeMemory* chipMemory = nativeMemory)
			fixed (NativeChip* chips = nativeChips)
			fixed (long* keyboardMask = &Keyboard.NativeMask)
			fixed (int* root = ir.RootInputSlots, targets = ir.ArrivalTargets, gateIds = nativeGateByChip, readiness = ready)
			fixed (int* sources = nativeRouteSources, childIndices = children)
			fixed (int* readyFinal = nativeReadyFinal, readyCounts = nativeReadyCounts, replaySources = nativeReplaySources)
			fixed (byte* readyEvents = nativeReadyEvents)
			fixed (NativeGroup* groups = nativeGroups)
			fixed (ulong* groupWatch = nativeGroupWatch)
			fixed (IrGateHot* gates = ir.Gates)
			fixed (ScheduledOperation* ops = nativeSchedule)
			fixed (NativePin* pins = nativePins)
			fixed (int* dirtyOwners = nativeDirtyOwners)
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
					EdgeCount = ir.ArrivalTargets.Length, Memory = chipMemory, KeyboardMask = keyboardMask,
					Chips = chips, Children = childIndices, Choose = orderChoicePointer, ReorderAll = State.NeedsOrderPass ? 1 : 0,
					BuzzerNotes = notes, ReadyFinal = readyFinal, ReadyCounts = readyCounts, ReadyEvents = readyEvents,
					ReadyPlan = unchecked((int)State.TotalSteps) == State.SimulationFrame ? nativeReadyPlan : EagerReadyPlan,
					ReadyCurrent = nativeReadyCurrent, ReplaySources = replaySources,
					PendingArrivals = nativePendingArrivals, PendingFrame = nativePendingFrame,
					GroupWatch = groupWatch, Groups = groups, GroupDirty = nativeGroupDirty, GroupCount = nativeGroupCount,
					GroupSampleFrames = nativeGroupSampleFrames, GroupSampleElided = nativeGroupSampleElided, DirtyOwners = dirtyOwners
				};
				int result;
				if (!supportsOrderedWorklist)
					result = reorder ? dls_scalar_reorder(&batch) : dls_scalar_step(&batch);
				// The legacy compact plugin accepts only nonnegative, nonwrapping frames.
				else if (retainedEvaluatorAvailable && nativeWatchOffsets == null &&
					unchecked((uint)State.SimulationFrame) < int.MaxValue)
					result = reorder ? DenseReorder(&batch) : DenseStep(&batch);
				else
					result = RunOrderedWorklistBatch(ref batch, reorder);
				nativeReadyPlan = batch.ReadyPlan;
				nativeReadyCurrent = batch.ReadyCurrent;
				nativePendingArrivals = batch.PendingArrivals;
				nativePendingFrame = batch.PendingFrame;
				nativeGroupDirty = batch.GroupDirty;
				nativeGroupCount = batch.GroupCount;
				nativeGroupSampleFrames = batch.GroupSampleFrames;
				nativeGroupSampleElided = batch.GroupSampleElided;
				PublishNativeResult(ref batch, notes, result, steps, audioFrame, reorder);
			}
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		unsafe void PublishNativeResult(ref NativeBatch batch, uint* notes, int result, int steps, bool audioFrame, bool reorder)
		{
			if (reorder) GC.KeepAlive(orderChoice);
			if (result != steps && result != -1)
				throw new InvalidOperationException("Native scalar batch rejected its frame bounds.");

			nativeGroupedOperationsAvoided += batch.GroupedOperationsAvoided;
			State.CanDynamicReorderThisFrame = unchecked(batch.Ir.SimulationFrame - 1) % 100 == 0;
			State.TotalSteps += unchecked(batch.Ir.SimulationFrame - State.SimulationFrame);
			State.SimulationFrame = batch.Ir.SimulationFrame;
			if (reorder)
			{
				managedScheduleStale |= State.NeedsOrderPass || batch.Swaps != 0;
				scheduleLength = batch.ScheduleCount;
				State.RescheduleCount += batch.Swaps;
				if (result != -1) State.NeedsOrderPass = false;
			}
			State.Pcg.Reseed(batch.Ir.PcgState);
			State.Pcg.RandomBoolCalls = batch.Ir.PcgBoolCalls;
			State.GateEvaluations += batch.Ir.GateEvaluations;
			nativeBatches++;
			nativeSteps += batch.Ir.RealSteps;
			if (nativeBuzzerNotes != null)
			{
				// Replay even the partial list on a fault. RegisterNote applies the stock
				// has-input side effect before throwing on an out-of-range pitch.
				for (int i = 0; i < batch.BuzzerNoteCount; i++)
				{
					uint note = notes[i];
					Audio.RegisterNote((ushort)note, note >> 16);
				}
			}
			if (result == -1) throw new IndexOutOfRangeException();
			// With no active audio, only the final timestamp of a successful batch is observable.
			if (audioFrame || State.EnableAudioTiming) State.UpdateAudioState();
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		unsafe int RunOrderedWorklistBatch(ref NativeBatch dense, bool reorder)
		{
			fixed (int* watchOffsets = nativeWatchOffsets, watchOperations = nativeWatchOperations)
			fixed (ulong* scheduleDirty = nativeScheduleDirty, scheduleRequired = nativeScheduleRequired)
			{
				var worklist = new NativeWorklistBatch
				{
					Dense = dense,
					WatchOffsets = watchOffsets, WatchOperations = watchOperations,
					ScheduleDirty = scheduleDirty, ScheduleRequired = scheduleRequired,
					SparseState = nativeSparseState, SparsePolicy = nativeSparsePolicy,
					SparseSamples = nativeSparseSamples, SparseRetry = nativeSparseRetry,
					SparseLastGates = nativeSparseLastGates, SparseRejectedGates = nativeSparseRejectedGates
				};
				int result = reorder ? dls_scalar_reorder(&worklist.Dense) : dls_scalar_step(&worklist.Dense);
				dense = worklist.Dense;
				nativeSparseState = worklist.SparseState;
				nativeSparseSamples = worklist.SparseSamples;
				nativeSparseRetry = worklist.SparseRetry;
				nativeSparseLastGates = worklist.SparseLastGates;
				nativeSparseRejectedGates = worklist.SparseRejectedGates;
				return result;
			}
		}
	}
}
