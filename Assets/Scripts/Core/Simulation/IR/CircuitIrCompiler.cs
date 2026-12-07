using System;
using System.Collections.Generic;
using System.Diagnostics;
using DLS.Core.Persistence;
using DLS.Core.Simulation.Reference;
using DLS.Description;

namespace DLS.Core.Simulation.IR
{
	/// <summary>Compiles slots, ordered wire arrivals, and per-chip schedule spans.</summary>
	public static class CircuitIrCompiler
	{
		public static CircuitIr Compile(ChipDescription root, CoreChipLibrary library, SimulationOptions options = null)
		{
			using var topology = new ReferenceSimulationInstance(root, library, options);
			return Compile(topology.RootSimChip, out _, out _);
		}

		internal static CircuitIr Compile(RefSimChip root, out RefSimChip[] chipBindings, out RefSimPin[] pinBindings)
		{
			var clock = Stopwatch.StartNew();
			var counts = new TopologyCounts();
			CountTopology(root, ref counts);
			// The live tree gives exact capacities for a fresh circuit. A live edit can
			// leave arrival edges to detached pins or chips, so these buffers can grow.
			var chipIds = new Dictionary<RefSimChip, int>(counts.Chips);
			var pinIds = new Dictionary<RefSimPin, int>(counts.Pins);
			var sourceChips = new List<RefSimChip>(counts.Chips);
			var sourcePins = new List<RefSimPin>(counts.Pins);
			var chips = new List<IrChip>(counts.Chips);
			var children = new List<int>(counts.Chips - 1);
			var gates = new List<IrGateHot>(counts.Gates);
			var memory = new List<uint>(counts.MemoryWords);
			var slots = new List<uint>(counts.Pins);
			var pins = new List<IrPin>(counts.Pins);
			var targets = new List<int>(counts.Arrivals);
			var spans = new List<IrSlotMeta>(counts.Pins);

			AddChip(root);
			for (int i = 0; i < sourcePins.Count; i++)
			{
				RefSimPin source = sourcePins[i];
				var span = new IrSlotMeta { ConsStart = targets.Count, ConsCount = source.ConnectedTargetPins.Length };
				foreach (RefSimPin target in source.ConnectedTargetPins)
				{
					// A stock edit may leave a live wire targeting a removed pin.
					int owner = AddChip(target.parentChip);
					targets.Add(AddPin(target, owner));
				}
				spans.Add(span);
			}

			chipBindings = sourceChips.ToArray();
			pinBindings = sourcePins.ToArray();
			return new CircuitIr
			{
				Chips = chips.ToArray(),
				InitialChildren = children.ToArray(),
				Gates = gates.ToArray(),
				InitialSlots = slots.ToArray(),
				Pins = pins.ToArray(),
				SlotMeta = spans.ToArray(),
				ArrivalTargets = targets.ToArray(),
				InitialMemoryArena = memory.ToArray(),
				RootInputSlots = Range(chips[0].InputStart, chips[0].InputCount),
				RootOutputSlots = Range(chips[0].OutputStart, chips[0].OutputCount),
				RootInputPinIds = Array.ConvertAll(root.InputPins, pin => pin.ID),
				RootOutputPinIds = Array.ConvertAll(root.OutputPins, pin => pin.ID),
				HasBuzzer = gates.Exists(gate => gate.Op == (byte)IrOpKind.Buzzer),
				HasArrivalMerges = pins.Exists(pin => pin.SourceCount > 1),
				ConstantDisconnectedSlot = -1,
				CompileTimeMs = clock.Elapsed.TotalMilliseconds
			};

			int AddChip(RefSimChip chip)
			{
				if (chipIds.TryGetValue(chip, out int index)) return index;
				index = chips.Count;
				chipIds.Add(chip, index);
				sourceChips.Add(chip);
				chips.Add(default);

				int inStart = pins.Count;
				foreach (RefSimPin pin in chip.InputPins) AddPin(pin, index);
				int outStart = pins.Count;
				foreach (RefSimPin pin in chip.OutputPins) AddPin(pin, index);
				int memoryStart = memory.Count;
				memory.AddRange(chip.InternalState);
				int gate = -1;
				if (chip.IsBuiltin)
				{
					gate = gates.Count;
					gates.Add(new IrGateHot
					{
						Op = (byte)MapOp(chip.ChipType),
						In0 = inStart,
						Out0 = outStart
					});
				}
				int childStart = children.Count;
				for (int i = 0; i < chip.SubChips.Length; i++) children.Add(-1);
				for (int i = 0; i < chip.SubChips.Length; i++)
				{
					int child = AddChip(chip.SubChips[i]);
					children[childStart + i] = child;
				}

				chips[index] = new IrChip
				{
					Id = chip.ID, Type = chip.ChipType, Gate = gate,
					InputStart = inStart, InputCount = chip.InputPins.Length,
					OutputStart = outStart, OutputCount = chip.OutputPins.Length,
					ChildStart = childStart, ChildCount = chip.SubChips.Length,
					ConnectedInputs = chip.numConnectedInputs, InitialReady = chip.numInputsReady,
					MemoryStart = memoryStart, MemoryLength = chip.InternalState.Length
				};
				return index;
			}

			int AddPin(RefSimPin pin, int owner)
			{
				if (pinIds.TryGetValue(pin, out int index)) return index;
				index = pins.Count;
				pinIds.Add(pin, index);
				sourcePins.Add(pin);
				slots.Add(pin.State);
				pins.Add(new IrPin
				{
					Id = pin.ID, Owner = owner, Input = pin.isInput ? 1 : 0, SourceCount = pin.numInputConnections,
					InitialArrival = new IrPinArrival
					{
						LastFrame = pin.lastUpdatedFrameIndex, Count = pin.numInputsReceivedThisFrame,
						LatestSource = pin.latestSourceID, LatestOwner = pin.latestSourceParentChipID
					}
				});
				return index;
			}
		}

		struct TopologyCounts
		{
			internal int Chips;
			internal int Pins;
			internal int Gates;
			internal int MemoryWords;
			internal int Arrivals;
		}

		static void CountTopology(RefSimChip chip, ref TopologyCounts counts)
		{
			checked
			{
				counts.Chips++;
				if (chip.IsBuiltin) counts.Gates++;
				counts.Pins += chip.InputPins.Length + chip.OutputPins.Length;
				counts.MemoryWords += chip.InternalState.Length;
				foreach (RefSimPin pin in chip.InputPins) counts.Arrivals += pin.ConnectedTargetPins.Length;
				foreach (RefSimPin pin in chip.OutputPins) counts.Arrivals += pin.ConnectedTargetPins.Length;
				foreach (RefSimChip child in chip.SubChips) CountTopology(child, ref counts);
			}
		}

		static int[] Range(int start, int count)
		{
			var values = new int[count];
			for (int i = 0; i < count; i++) values[i] = start + i;
			return values;
		}

		static IrOpKind MapOp(ChipType type) => type switch
		{
			ChipType.Nand => IrOpKind.Nand,
			ChipType.Clock => IrOpKind.Clock,
			ChipType.Pulse => IrOpKind.Pulse,
			ChipType.TriStateBuffer => IrOpKind.TriStateBuffer,
			ChipType.Key => IrOpKind.Key,
			ChipType.Split_4To1Bit => IrOpKind.Split4To1,
			ChipType.Split_8To4Bit => IrOpKind.Split8To4,
			ChipType.Split_8To1Bit => IrOpKind.Split8To1,
			ChipType.Merge_1To4Bit => IrOpKind.Merge1To4,
			ChipType.Merge_1To8Bit => IrOpKind.Merge1To8,
			ChipType.Merge_4To8Bit => IrOpKind.Merge4To8,
			ChipType.Buzzer => IrOpKind.Buzzer,
			ChipType.Bus_1Bit or ChipType.Bus_4Bit or ChipType.Bus_8Bit => IrOpKind.BusCopy,
			ChipType.dev_Ram_8Bit => IrOpKind.Ram8,
			ChipType.Rom_256x16 => IrOpKind.Rom256x16,
			ChipType.DisplayRGB => IrOpKind.DisplayRgb,
			ChipType.DisplayDot => IrOpKind.DisplayDot,
			_ => IrOpKind.Nop
		};
	}
}
