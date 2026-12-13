using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DLS.Core.Simulation.IR;

namespace DLS.Core.Simulation.Backends
{
	internal sealed partial class CompactIrManagedInstance
	{
		// The IR arrays are shared with the editor and renderer. Keep one copy
		// of their data and bind their addresses for the lifetime of this layout.
		sealed unsafe class NativeContextLease : SafeHandle
		{
			readonly List<GCHandle> pins = new List<GCHandle>(28);

			internal NativeContextLease() : base(IntPtr.Zero, true)
			{
				SetHandle(Marshal.AllocHGlobal(sizeof(NativeWorklistBatch)));
			}

			public override bool IsInvalid => handle == IntPtr.Zero;
			internal NativeWorklistBatch* Batch => (NativeWorklistBatch*)handle;

			internal void* Pin(Array array)
			{
				if (array == null || array.Length == 0) return null;
				GCHandle pin = GCHandle.Alloc(array, GCHandleType.Pinned);
				try { pins.Add(pin); }
				catch { pin.Free(); throw; }
				return (void*)pin.AddrOfPinnedObject();
			}

			protected override bool ReleaseHandle()
			{
				foreach (GCHandle pin in pins) pin.Free();
				Marshal.FreeHGlobal(handle);
				return true;
			}
		}

		unsafe void BindNativeContext()
		{
			var lease = new NativeContextLease();
			try
			{
				*lease.Batch = new NativeWorklistBatch
				{
					Dense = new NativeBatch
					{
						Ir = new IrNativeContext
						{
							Slots = (uint*)lease.Pin(slots), Gates = (IrGateHot*)lease.Pin(ir.Gates),
							AuxSlots = (int*)lease.Pin(ir.ArrivalTargets), StrictPrngParity = 1,
							MemoryArena = (uint*)lease.Pin(memory), L0Dirty = (ulong*)lease.Pin(gateActivity.DirtyWords),
							L1Summary = (ulong*)lease.Pin(gateActivity.SummaryWords),
							L0Words = gateActivity.DirtyWords.Length, L1Words = gateActivity.SummaryWords.Length,
							RootInputSlots = (int*)lease.Pin(ir.RootInputSlots),
							RootInputShadow = (uint*)lease.Pin(topology.PendingRootInputs),
							GateCount = ir.Gates.Length, SlotCount = slots.Length,
							RootInputCount = ir.RootInputSlots.Length
						},
						Schedule = (ScheduledOperation*)lease.Pin(nativeSchedule), ScheduleCount = scheduleLength,
						Pins = (NativePin*)lease.Pin(nativePins), GateByChip = (int*)lease.Pin(nativeGateByChip),
						Ready = (int*)lease.Pin(ready), Arrivals = (IrPinArrival*)lease.Pin(arrivals),
						Pure = (bool*)lease.Pin(gateActivity.PureGates), FrameSeeds = (uint*)lease.Pin(nativeSeeds),
						RouteSources = (int*)lease.Pin(nativeRouteSources), ChipCount = ir.Chips.Length,
						EdgeCount = ir.ArrivalTargets.Length, Memory = (NativeMemory*)lease.Pin(nativeMemory),
						Chips = (NativeChip*)lease.Pin(nativeChips), Children = (int*)lease.Pin(children),
						Choose = orderChoicePointer, BuzzerNotes = (uint*)lease.Pin(nativeBuzzerNotes),
						ReadyFinal = (int*)lease.Pin(nativeReadyFinal), ReadyCounts = (int*)lease.Pin(nativeReadyCounts),
						ReadyEvents = (byte*)lease.Pin(nativeReadyEvents), ReplaySources = (int*)lease.Pin(nativeReplaySources),
						GroupWatch = (ulong*)lease.Pin(nativeGroupWatch), Groups = (NativeGroup*)lease.Pin(nativeGroups),
						GroupDirty = ulong.MaxValue, DirtyOwners = (int*)lease.Pin(nativeDirtyOwners)
					},
					WatchOffsets = (int*)lease.Pin(nativeWatchOffsets),
					WatchOperations = (int*)lease.Pin(nativeWatchOperations),
					ScheduleDirty = (ulong*)lease.Pin(nativeScheduleDirty),
					ScheduleRequired = (ulong*)lease.Pin(nativeScheduleRequired),
					SparsePolicy = nativeSparsePolicy, SparseLastGates = -1
				};
				nativeContext = lease;
			}
			catch
			{
				lease.Dispose();
				throw;
			}
		}

		unsafe void ResetBoundSchedule()
		{
			var lease = nativeContext;
			NativeWorklistBatch* worklist = lease.Batch;
			worklist->Dense.ScheduleCount = scheduleLength;
			worklist->Dense.ReadyPlan = worklist->Dense.ReadyCurrent = 0;
			worklist->Dense.GroupCount = 0;
			worklist->Dense.GroupSampleFrames = worklist->Dense.GroupSampleElided = 0;
			worklist->SparseState = worklist->SparseSamples = worklist->SparseRetry = worklist->SparseRejectedGates = 0;
			worklist->SparseLastGates = -1;
			GC.KeepAlive(lease);
		}

		unsafe void RunBoundNative(int steps, bool audioFrame, bool reorder, NativeContextLease lease)
		{
			if (audioFrame) Audio.InitFrame();
			ref NativeBatch batch = ref lease.Batch->Dense;
			for (int i = 0; i < steps; i++) batch.FrameSeeds[i] = (uint)State.Rng.Next();
			batch.Ir.SimulationFrame = State.SimulationFrame;
			batch.Ir.StepsPerClockTransition = State.StepsPerClockTransition;
			batch.Ir.ForcedClockState = State.ForcedClockState;
			batch.Ir.PcgBoolCalls = State.Pcg.RandomBoolCalls;
			batch.Ir.MaxSteps = steps;
			batch.Ir.StepsDone = batch.Ir.RealSteps = 0;
			batch.Ir.GateEvaluations = batch.Swaps = batch.GroupedOperationsAvoided = 0;
			batch.BuzzerNoteCount = 0;
			batch.ReorderAll = State.NeedsOrderPass ? 1 : 0;
			if (State.TotalSteps != State.SimulationFrame) batch.ReadyPlan = EagerReadyPlan;
			int result;
			fixed (long* keyboardMask = &Keyboard.NativeMask)
			{
				batch.KeyboardMask = keyboardMask;
				NativeBatch* pointer = &lease.Batch->Dense;
				result = reorder ? dls_scalar_reorder(pointer) : dls_scalar_step(pointer);
				batch.KeyboardMask = null;
			}
			PublishNativeResult(ref batch, batch.BuzzerNotes, result, steps, audioFrame, reorder);
			GC.KeepAlive(lease);
		}
	}
}
