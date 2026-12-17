using System;
using DLS.Core.Persistence;
using DLS.Core.Platform;
using DLS.Core.Simulation.IR;
using DLS.Core.Simulation.Reference;
using DLS.Description;

namespace DLS.Core.Simulation.Backends
{
	public sealed class CompactIrManagedBackend : ISimulationBackend
	{
		public SimulationBackendKind Kind => SimulationBackendKind.CompactIrManaged;
		public string Name => "Compact IR (managed, full evaluation)";
		public bool IsAvailable => true;

		public ISimulationInstance CreateInstance(ChipDescription rootChip, CoreChipLibrary library, SimulationOptions options = null)
			=> new CompactIrManagedInstance(rootChip, library, options);
	}

	// Read-only presentation binding. Call on the simulation owner thread, or under its lock.
	public sealed class VisualChipReadback
	{
		internal CompactIrManagedInstance Owner;
		internal CircuitIr Layout;
		internal int[] PinSlots;
		internal int MemoryStart;
		public uint[] States { get; internal set; }
		public int[] LatestSourceIds { get; internal set; }
		public int[] LatestSourceOwnerIds { get; internal set; }
		public uint[] Memory { get; internal set; }
		public bool Refresh() => Owner.RefreshVisualReadback(this);
		public static VisualChipReadback Bind(ISimulationInstance instance, int[] path, int[] inputIds, int[] outputIds, int memoryLength)
		{
			if (!(instance is CompactIrManagedInstance compact))
				throw new NotSupportedException("Visual readback requires a compact IR instance.");
			return compact.BindVisualReadback(path, inputIds, outputIds, memoryLength);
		}
	}

	internal sealed partial class CompactIrManagedInstance : ISimulationInstance
	{
		// Reuses stock graph construction, edit operations and snapshot formatting.
		// The graph is never traversed for execution. Edits and snapshots sync state explicitly.
		readonly ReferenceSimulationInstance topology;
		readonly bool useNative;
		RefSimulator State => topology.EditHost;
		CircuitIr ir;
		uint[] slots;
		IrPinArrival[] arrivals;
		uint[] memory;
		int[] children;
		int[] ready;
		ScheduledOperation[] schedule;
		int scheduleLength;
		IrGateActivity gateActivity;
		RefSimChip[] chipBindings;
		RefSimPin[] pinBindings;
		bool layoutValid;
		bool disposed;

		internal CompactIrManagedInstance(ChipDescription chip, CoreChipLibrary library, SimulationOptions options, bool useNative = false)
		{
			this.useNative = useNative;
			cacheDirectory = useNative ? options?.IrCacheDirectory : null;
			topology = new ReferenceSimulationInstance(chip, library, options);
			Compile();
		}

		public SimulationBackendKind BackendKind => useNative ? SimulationBackendKind.NativeScalar : SimulationBackendKind.CompactIrManaged;
		public int SimulationFrame => State.SimulationFrame;
		public uint PcgState => State.Pcg.State;
		public int RootInputCount => topology.RootInputCount;
		public int RootOutputCount => topology.RootOutputCount;
		public SimAudio Audio => topology.Audio;
		public AtomicKeyboardState Keyboard => topology.Keyboard;

		public void SetStepsPerClockTransition(int steps) => topology.SetStepsPerClockTransition(steps);
		public void SetForcedClockState(int forcedState) => topology.SetForcedClockState(forcedState);
		public void SetRootInput(int inputIndex, uint state) => topology.SetRootInput(inputIndex, state);
		public void SetRootInputByPinId(int pinId, uint state) => topology.SetRootInputByPinId(pinId, state);

		public uint GetRootInput(int inputIndex)
		{
			EnsureLayout();
			return (uint)inputIndex < (uint)RootInputCount ? slots[ir.RootInputSlots[inputIndex]] : 0u;
		}

		public uint GetRootOutput(int outputIndex)
		{
			EnsureLayout();
			return (uint)outputIndex < (uint)RootOutputCount ? slots[ir.RootOutputSlots[outputIndex]] : 0u;
		}

		public uint GetRootOutputByPinId(int pinId)
		{
			EnsureLayout();
			int index = Array.IndexOf(ir.RootOutputPinIds, pinId);
			return index < 0 ? PinState.AllDisconnectedState : slots[ir.RootOutputSlots[index]];
		}

		public void Step(int count = 1)
		{
			EnsureLayout();
			if (nativePins != null)
			{
				StepNativeOrManaged(count);
				return;
			}
			StepManaged(count);
		}

		public void UpdateAudioWhilePaused()
		{
			if (disposed) throw new ObjectDisposedException(nameof(CompactIrManagedInstance));
			State.UpdateInPausedState();
		}

		void StepManaged(int count)
		{
			MaterializeNativeArrivals();
			if (managedScheduleStale) RebuildSchedule();
			for (int i = 0; i < count; i++)
			{
				Audio.InitFrame();
				State.Pcg.Reseed((uint)State.Rng.Next());
				State.CanDynamicReorderThisFrame = State.SimulationFrame % 100 == 0;
				State.SimulationFrame++;
				State.TotalSteps++;
				for (int input = 0; input < ir.RootInputSlots.Length; input++)
					slots[ir.RootInputSlots[input]] = topology.PendingRootInputs[input];

				if (State.NeedsOrderPass || State.CanDynamicReorderThisFrame)
				{
					long previousSwaps = State.RescheduleCount;
					Visit(0, State.NeedsOrderPass);
					if (State.NeedsOrderPass || State.RescheduleCount != previousSwaps) RebuildSchedule();
					State.NeedsOrderPass = false;
				}
				else ExecuteSchedule();
				State.UpdateAudioState();
			}
		}

		void ExecuteSchedule()
		{
			for (int i = 0; i < scheduleLength; i++)
			{
				ScheduledOperation operation = schedule[i];
				switch (operation.Kind)
				{
					case ScheduleKind.Inputs:
						Propagate(operation.Start, operation.Count);
						break;
					case ScheduleKind.Builtin:
						if (gateActivity.Take(operation.Chip)) Evaluate(ir.Chips[operation.Chip]);
						goto case ScheduleKind.Outputs;
					case ScheduleKind.Outputs:
						Propagate(operation.Start, operation.Count);
						ready[operation.Chip] = 0;
						break;
				}
			}
		}

		void RebuildSchedule()
		{
			managedScheduleStale = false;
			scheduleLength = 0;
			AppendSchedule(0);
			UpdateNativeSchedule();
		}

		void AppendSchedule(int chipIndex)
		{
			IrChip chip = ir.Chips[chipIndex];
			if (chip.InputCount != 0)
				schedule[scheduleLength++] = new ScheduledOperation(ScheduleKind.Inputs, chipIndex, chip.InputStart, chip.InputCount);
			for (int i = chip.ChildCount - 1; i >= 0; i--)
			{
				int childIndex = children[chip.ChildStart + i];
				IrChip child = ir.Chips[childIndex];
				if (child.Gate < 0) AppendSchedule(childIndex);
				ScheduleKind kind = child.Gate >= 0 ? ScheduleKind.Builtin : ScheduleKind.Outputs;
				schedule[scheduleLength++] = new ScheduledOperation(kind, childIndex, child.OutputStart, child.OutputCount);
			}
		}

		enum ScheduleKind
		{
			Inputs,
			Builtin,
			Outputs
		}

		readonly struct ScheduledOperation
		{
			internal readonly ScheduleKind Kind;
			internal readonly int Chip;
			internal readonly int Start;
			internal readonly int Count;

			internal ScheduledOperation(ScheduleKind kind, int chip, int start, int count)
			{
				Kind = kind;
				Chip = chip;
				Start = start;
				Count = count;
			}
		}

		public BatchStepResult StepBatch(int maxSteps)
		{
			Step(maxSteps);
			int executed = Math.Max(0, maxSteps);
			return new BatchStepResult(executed, executed, 0);
		}

		void Visit(int chipIndex, bool reorder)
		{
			IrChip chip = ir.Chips[chipIndex];
			Propagate(chip.InputStart, chip.InputCount);

			for (int remaining = chip.ChildCount; remaining > 0; remaining--)
			{
				int end = chip.ChildStart + remaining - 1;
				int next = children[end];
				if (reorder)
				{
					int chosen = ChooseChild(chip.ChildStart, remaining);
					next = children[chosen];
					children[chosen] = children[end];
					children[end] = next;
				}
				else if (State.CanDynamicReorderThisFrame && remaining > 1 && !IsReady(next) && State.Pcg.NextBool())
				{
					int adjacent = children[end - 1];
					if (!ChipTypeHelper.IsBusOriginType(ir.Chips[adjacent].Type))
					{
						children[end - 1] = next;
						children[end] = adjacent;
						next = adjacent;
						State.RescheduleCount++;
					}
				}

				IrChip child = ir.Chips[next];
				if (child.Gate < 0) Visit(next, reorder);
				else if (gateActivity.Take(next)) Evaluate(child);
				Propagate(child.OutputStart, child.OutputCount);
				ready[next] = 0;
			}
		}

		int ChooseChild(int start, int count)
		{
			bool hasNonBus = false;
			for (int i = 0; i < count; i++)
			{
				int candidate = children[start + i];
				if (IsReady(candidate)) return start + i;
				hasNonBus |= !ChipTypeHelper.IsBusOriginType(ir.Chips[candidate].Type);
			}
			int selected = State.Rng.Next(0, count);
			if (hasNonBus)
			{
				while (ChipTypeHelper.IsBusOriginType(ir.Chips[children[start + selected]].Type))
					selected = (selected + 1) % count;
			}
			return start + selected;
		}

		bool IsReady(int chip) => ready[chip] == ir.Chips[chip].ConnectedInputs;

		void Propagate(int start, int count)
		{
			for (int source = start; source < start + count; source++)
			{
				IrSlotMeta span = ir.SlotMeta[source];
				for (int i = span.ConsStart; i < span.ConsStart + span.ConsCount; i++)
					Receive(source, ir.ArrivalTargets[i]);
			}
		}

		void Receive(int source, int target)
		{
			ref IrPinArrival arrival = ref arrivals[target];
			if (arrival.LastFrame != SimulationFrame)
			{
				arrival.LastFrame = SimulationFrame;
				arrival.Count = 0;
			}

			uint received = slots[source];
			uint previous = slots[target];
			if (arrival.Count > 0)
			{
				uint or = received | previous;
				uint and = received & previous;
				ushort bits = (ushort)(State.Pcg.NextBool() ? or : and);
				ushort mask = (ushort)(or >> 16);
				received = ((uint)bits & ~((uint)mask)) | ((ushort)or & (uint)mask) | (and & 0xffff0000u);
			}
			if (arrival.Count == 0 || received != previous)
			{
				arrival.LatestSource = ir.Pins[source].Id;
				arrival.LatestOwner = ir.Chips[ir.Pins[source].Owner].Id;
			}
			slots[target] = received;
			arrival.Count++;
			IrPin pin = ir.Pins[target];
			// An arrival can target an output pin as well as an input pin.
			if (received != previous) gateActivity.Mark(pin.Owner);
			if (pin.Input != 0 && arrival.Count == pin.SourceCount) ready[pin.Owner]++;
		}

		void Compile()
		{
			var program = CircuitIrCompiler.Compile(topology.RootSimChip, out var newChips, out var newPins);
			var newArrivals = Array.ConvertAll(program.Pins, pin => pin.InitialArrival);
			var newReady = Array.ConvertAll(program.Chips, chip => chip.InitialReady);
			var newMemory = (uint[])program.InitialMemoryArena.Clone();
			var newChildren = (int[])program.InitialChildren.Clone();
			var newSchedule = new ScheduledOperation[checked(program.Chips.Length * 2)];
			var newActivity = new IrGateActivity(program);
			var newSlots = (uint[])program.InitialSlots.Clone();
			slots = newSlots;
			ir = program;
			arrivals = newArrivals;
			ready = newReady;
			memory = newMemory;
			children = newChildren;
			schedule = newSchedule;
			gateActivity = newActivity;
			scheduleLength = 0;
			chipBindings = newChips;
			pinBindings = newPins;
			if (useNative) PrepareNative();
			// A memory-only edit can rebuild the layout without requesting a stock order pass.
			if (!State.NeedsOrderPass) RebuildSchedule();
			if (nativeWatchOffsets != null && Environment.GetEnvironmentVariable("DLS_DEV_PERSISTENT_CONTEXT") != "0")
				BindNativeContext();
			layoutValid = true;
		}

		void EnsureLayout()
		{
			if (disposed) throw new ObjectDisposedException(nameof(CompactIrManagedInstance));
			if (!layoutValid) Compile();
		}

		void SyncGraph()
		{
			EnsureLayout();
			MaterializeNativeArrivals();
			for (int i = 0; i < ir.Chips.Length; i++)
			{
				IrChip layout = ir.Chips[i];
				RefSimChip chip = chipBindings[i];
				chip.numInputsReady = ready[i];
				for (int j = 0; j < layout.ChildCount; j++)
					chip.SubChips[j] = chipBindings[children[layout.ChildStart + j]];
				Array.Copy(memory, layout.MemoryStart, chip.InternalState, 0, layout.MemoryLength);
			}
			for (int i = 0; i < pinBindings.Length; i++)
			{
				RefSimPin pin = pinBindings[i];
				IrPinArrival arrival = arrivals[i];
				pin.State = slots[i];
				pin.lastUpdatedFrameIndex = arrival.LastFrame;
				pin.numInputsReceivedThisFrame = arrival.Count;
				pin.latestSourceID = arrival.LatestSource;
				pin.latestSourceParentChipID = arrival.LatestOwner;
			}
		}

		public void ApplyModification(in SimModificationRequest modification)
		{
			SyncGraph();
			layoutValid = false;
			topology.ApplyModification(modification);
			Compile();
		}

		int FindRootChild(int id)
		{
			IrChip root = ir.Chips[0];
			for (int i = 0; i < root.ChildCount; i++)
			{
				int index = children[root.ChildStart + i];
				if (ir.Chips[index].Id == id) return index;
			}
			return -1;
		}

		public bool TryReadSubChipInternalState(int subChipId, out uint[] copy)
		{
			EnsureLayout();
			int index = FindRootChild(subChipId);
			if (index < 0)
			{
				copy = null;
				return false;
			}
			IrChip chip = ir.Chips[index];
			copy = memory.AsSpan(chip.MemoryStart, chip.MemoryLength).ToArray();
			return true;
		}

		public bool TryUpdateSubChipInternalState(int subChipId, uint[] data)
		{
			EnsureLayout();
			int index = FindRootChild(subChipId);
			if (index < 0 || data == null) return false;
			IrChip chip = ir.Chips[index];
			if (data.Length < chip.MemoryLength)
				throw new ArgumentException("Source array is shorter than the chip's internal state.", nameof(data));
			Array.Copy(data, 0, memory, chip.MemoryStart, chip.MemoryLength);
			return true;
		}

		public uint GetSubChipOutputState(int subChipId, int outputIndex)
		{
			EnsureLayout();
			int index = FindRootChild(subChipId);
			if (index < 0) return PinState.AllDisconnectedState;
			IrChip chip = ir.Chips[index];
			return (uint)outputIndex < (uint)chip.OutputCount ? slots[chip.OutputStart + outputIndex] : PinState.AllDisconnectedState;
		}

		internal VisualChipReadback BindVisualReadback(int[] path, int[] inputIds, int[] outputIds, int memoryLength)
		{
			EnsureLayout();
			int index = 0;
			foreach (int id in path)
			{
				IrChip parent = ir.Chips[index];
				int found = -1;
				for (int i = 0; i < parent.ChildCount; i++)
				{
					int child = children[parent.ChildStart + i];
					if (ir.Chips[child].Id == id) { found = child; break; }
				}
				if (found < 0) throw new InvalidOperationException("Visual chip path not found: " + string.Join("/", path));
				index = found;
			}
			IrChip chip = ir.Chips[index];
			if (inputIds.Length != chip.InputCount || outputIds.Length != chip.OutputCount || memoryLength != chip.MemoryLength)
				throw new InvalidOperationException("Visual chip shape differs from IR: " + string.Join("/", path));
			int count = inputIds.Length + outputIds.Length;
			var binding = new VisualChipReadback
			{
				Owner = this, Layout = ir, PinSlots = new int[count], MemoryStart = chip.MemoryStart,
				States = new uint[count], LatestSourceIds = new int[count], LatestSourceOwnerIds = new int[count], Memory = new uint[memoryLength]
			};
			void BindPins(int[] ids, int start, int dest)
			{
				for (int i = 0; i < ids.Length; i++)
				{
					int found = -1;
					for (int j = 0; j < ids.Length; j++)
						if (ir.Pins[start + j].Id == ids[i]) { found = start + j; break; }
					if (found < 0) throw new InvalidOperationException("Visual pin ID not found: " + ids[i]);
					binding.PinSlots[dest + i] = found;
				}
			}
			BindPins(inputIds, chip.InputStart, 0);
			BindPins(outputIds, chip.OutputStart, inputIds.Length);
			return binding;
		}

		internal bool RefreshVisualReadback(VisualChipReadback binding)
		{
			if (disposed || !layoutValid || !ReferenceEquals(binding.Layout, ir)) return false;
			for (int i = 0; i < binding.PinSlots.Length; i++)
			{
				int slot = binding.PinSlots[i];
				binding.States[i] = slots[slot];
				int encodedSource = nativePendingArrivals != 0 ? nativeReadyCounts[slot] : 0;
				if (encodedSource < 0)
				{
					NativePin source = nativePins[~encodedSource];
					binding.LatestSourceIds[i] = source.Id;
					binding.LatestSourceOwnerIds[i] = source.ParentId;
				}
				else
				{
					binding.LatestSourceIds[i] = arrivals[slot].LatestSource;
					binding.LatestSourceOwnerIds[i] = arrivals[slot].LatestOwner;
				}
			}
			Array.Copy(memory, binding.MemoryStart, binding.Memory, 0, binding.Memory.Length);
			return true;
		}

		public SimulationSnapshot CaptureSnapshot(bool includeFullPinTree = true, bool includeMemories = true, bool includeScheduleOrder = true)
		{
			SyncGraph();
			var snapshot = topology.CaptureSnapshot(includeFullPinTree, includeMemories, includeScheduleOrder);
			snapshot.BackendKind = BackendKind;
			return snapshot;
		}

		public SimulationMetrics GetMetrics()
		{
			EnsureLayout();
			int multiDriver = 0;
			foreach (IrPin pin in ir.Pins)
				if (pin.SourceCount > 1) multiDriver++;
			long mutablePayload = slots.LongLength * sizeof(uint) + (long)arrivals.Length * 16
				+ ((long)memory.Length + children.Length + ready.Length) * sizeof(int)
				+ schedule.LongLength * 4 * sizeof(int) + gateActivity.PayloadBytes;
			// Payload of the retained edit graph and its binding arrays, including orphan pins.
			long graphReferences = chipBindings.LongLength + pinBindings.LongLength + ir.ArrivalTargets.LongLength;
			foreach (RefSimChip chip in chipBindings)
				graphReferences += 5L + chip.InputPins.Length + chip.OutputPins.Length
					+ chip.SubChips.Length + chip.OriginalSubChipsOrder.Length;
			graphReferences += 2L * pinBindings.LongLength;
			long graphPayload = graphReferences * IntPtr.Size
				+ chipBindings.LongLength * (4 * sizeof(int) + sizeof(bool))
				+ pinBindings.LongLength * (7 * sizeof(int) + sizeof(bool))
				+ (memory.LongLength + topology.PendingRootInputs.LongLength) * sizeof(uint);
			long audioPayload = SimAudio.FreqCount * (2L * sizeof(float) + 2L * sizeof(double));
			return new SimulationMetrics
			{
				BackendKind = BackendKind, TotalSteps = State.TotalSteps, RealSteps = State.TotalSteps,
				GateEvaluations = State.GateEvaluations, RescheduleCount = State.RescheduleCount,
				NativeSteps = nativeSteps, NativeBatches = nativeBatches,
				NativeScheduleOperationsElided = nativeGroupedOperationsAvoided,
				IrCacheHits = cacheHits, IrCacheMisses = cacheMisses,
				CompileTimeMs = ir.CompileTimeMs, GateCount = ir.Gates.Length, SlotCount = ir.Pins.Length,
				ConsumerEdgeCount = ir.ArrivalTargets.Length, MultiDriverMergeCount = multiDriver,
				WorkingSetBytes = ir.WorkingSetBytes + mutablePayload + graphPayload + audioPayload + NativePayload
			};
		}

		public void Reset(int? newSeed = null)
		{
			EnsureLayout();
			topology.Reset(newSeed);
			nativeSteps = 0;
			nativeBatches = 0;
			nativeGroupedOperationsAvoided = 0;
			cacheHits = 0;
			cacheMisses = 0;
			layoutValid = false;
			Compile();
		}

		public void Dispose()
		{
			if (disposed) return;
			disposed = true;
			nativeContext?.Dispose();
			topology.Dispose();
		}
	}
}
