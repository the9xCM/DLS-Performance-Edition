using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DLS.Core.Simulation.IR;

namespace DLS.Core.Simulation.Backends
{
	internal sealed partial class CompactIrManagedInstance
	{
		const int FixedOrderReadyPlan = 3;
		bool useSessionCommands;
		[StructLayout(LayoutKind.Sequential)]
		unsafe struct NativeCommand
		{
			internal int Steps, Frame, ClockPeriod, ForcedClock;
			internal long PcgCalls;
			internal int ReorderAll, Eager;
			internal long* KeyboardMask;
		}

		[DllImport("dls_sim_native", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
		static extern uint dls_scalar_session_contract();

		[DllImport("dls_sim_native", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
		static extern unsafe int dls_scalar_run_session(NativeBatch* batch, NativeCommand* command);

		[DllImport("dls_sim_native", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
		static extern unsafe void dls_scalar_materialize_session(NativeBatch* batch);

		// Keep the qualified general evaluator for layouts where there is no
		// keyboard sampling to amortize the extra sparse selection work.
		[DllImport("dls_sim_keyed", EntryPoint = "dls_scalar_contract", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
		static extern uint KeyedContract();

		[DllImport("dls_sim_keyed", EntryPoint = "dls_scalar_session_contract", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
		static extern uint KeyedSessionContract();

		[DllImport("dls_sim_keyed", EntryPoint = "dls_scalar_run_session", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
		static extern unsafe int RunKeyedSession(NativeBatch* batch, NativeCommand* command);

		static bool ProbeKeyedEvaluator()
		{
			try
			{
				return KeyedContract() == ((uint)IrNativeAbi.Revision << 24 | (uint)NativeScalarAbiRevision << 16 | 600u)
					&& KeyedSessionContract() == (2u << 16 | 40u);
			}
			catch (DllNotFoundException) { return false; }
			catch (EntryPointNotFoundException) { return false; }
			catch (BadImageFormatException) { return false; }
		}

		static unsafe bool ProbeSessionCommands()
		{
			try
			{
				if (sizeof(NativeCommand) != 40) return false;
				uint contract = dls_scalar_session_contract();
				supportsSignedFrames = contract == (2u << 16 | 40u);
				return supportsSignedFrames || contract == (1u << 16 | 40u);
			}
			catch (EntryPointNotFoundException) { return false; }
		}

		// The IR arrays are shared with the editor and renderer. Keep one copy
		// of their data and bind their addresses for the lifetime of this layout.
		sealed unsafe class NativeContextLease : SafeHandle
		{
			readonly List<GCHandle> pins = new List<GCHandle>(28);

			internal bool UseKeyedEvaluator;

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
				if (nativeWatchOffsets != null && supportsSignedFrames)
				{
					foreach (var gate in ir.Gates)
					{
						if (gate.Op != (byte)IrOpKind.Key) continue;
						lease.UseKeyedEvaluator = ProbeKeyedEvaluator();
						break;
					}
				}
				nativeContext = lease;
				useSessionCommands = supportsSessionCommands && Environment.GetEnvironmentVariable("DLS_DEV_NATIVE_SESSION") != "0";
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
			int result;
			fixed (long* keyboardMask = &Keyboard.NativeMask)
			{
				NativeBatch* pointer = &lease.Batch->Dense;
				if (useSessionCommands)
				{
					var command = new NativeCommand
					{
						Steps = steps, Frame = State.SimulationFrame, ClockPeriod = State.StepsPerClockTransition,
						ForcedClock = State.ForcedClockState, PcgCalls = State.Pcg.RandomBoolCalls,
						ReorderAll = State.NeedsOrderPass ? 1 : 0, Eager = unchecked((int)State.TotalSteps) != State.SimulationFrame ? 1 : 0,
						KeyboardMask = keyboardMask
					};
					result = lease.UseKeyedEvaluator ? RunKeyedSession(pointer, &command) : dls_scalar_run_session(pointer, &command);
				}
				else result = RunBoundLegacy(pointer, keyboardMask, steps, reorder);
			}
			PublishNativeResult(ref batch, batch.BuzzerNotes, result, steps, audioFrame, reorder);
			GC.KeepAlive(lease);
		}

		unsafe bool CanBatchAcrossReorder(int frame)
		{
			if (!useSessionCommands || nativeContext == null || State.NeedsOrderPass || unchecked((int)State.TotalSteps) != frame) return false;
			var lease = nativeContext;
			ref NativeBatch bound = ref lease.Batch->Dense;
			bool fixedOrder = bound.ReadyPlan == FixedOrderReadyPlan && bound.ReadyCurrent != 0;
			GC.KeepAlive(lease);
			return fixedOrder;
		}

		unsafe int RunBoundLegacy(NativeBatch* pointer, long* keyboardMask, int steps, bool reorder)
		{
			ref NativeBatch batch = ref *pointer;
			batch.Ir.SimulationFrame = State.SimulationFrame;
			batch.Ir.StepsPerClockTransition = State.StepsPerClockTransition;
			batch.Ir.ForcedClockState = State.ForcedClockState;
			batch.Ir.PcgBoolCalls = State.Pcg.RandomBoolCalls;
			batch.Ir.MaxSteps = steps;
			batch.Ir.StepsDone = batch.Ir.RealSteps = 0;
			batch.Ir.GateEvaluations = batch.Swaps = batch.GroupedOperationsAvoided = 0;
			batch.BuzzerNoteCount = 0;
			batch.ReorderAll = State.NeedsOrderPass ? 1 : 0;
			if (unchecked((int)State.TotalSteps) != State.SimulationFrame) batch.ReadyPlan = EagerReadyPlan;
			batch.KeyboardMask = keyboardMask;
			int result = reorder ? dls_scalar_reorder(pointer) : dls_scalar_step(pointer);
			batch.KeyboardMask = null;
			return result;
		}
	}
}
