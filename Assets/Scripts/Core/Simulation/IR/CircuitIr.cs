using System;
using System.Runtime.InteropServices;
using DLS.Description;

namespace DLS.Core.Simulation.IR
{
	public sealed class IrPinMapping
	{
		public string ChipPath;
		public int ChipId;
		public int PinId;
		public bool IsInput;
		public int SlotIndex;
		public int InitialLatestSourceId;
		public int InitialLatestSourceParentChipId;
		public bool IsMultiDriver;
		public int MergeRecordIndex; // >= 0 for MergeGroup
		public int ArrivalMergeStateIndex; // >= 0 for ArrivalMerge
	}

	public sealed class IrMemoryMapping
	{
		public string ChipPath;
		public int SubChipId;
		public ChipType ChipType;
		public int ArenaOffset;
		public int Length;
		public int GatePos;
		public bool IsPulse;
	}

	public sealed class IrOrderMapping
	{
		public string ChipPath;
		public int[] SubChipExecutionOrderIds;
	}

	public sealed class IrMergeDriverMeta
	{
		public int[] SourcePinIds;
		public int[] SourceParentChipIds;
	}

	/// <summary>
	/// Complete compiled circuit representation ready for managed, native AVX2, or Burst execution.
	/// </summary>
	public sealed class CircuitIr
	{
		internal IrChip[] Chips = Array.Empty<IrChip>();
		internal int[] InitialChildren = Array.Empty<int>();
		internal IrPin[] Pins = Array.Empty<IrPin>();
		internal int[] ArrivalTargets = Array.Empty<int>();
		public IrGateHot[] Gates = Array.Empty<IrGateHot>();
		public uint[] InitialSlots = Array.Empty<uint>();
		public IrSlotMeta[] SlotMeta = Array.Empty<IrSlotMeta>();
		public IrConsumerEdge[] ConsumerEdges = Array.Empty<IrConsumerEdge>();
		public int[] AuxSlots = Array.Empty<int>();
		public uint[] InitialMemoryArena = Array.Empty<uint>();
		public uint[] InitialPulseState = Array.Empty<uint>();

		public IrRamRecord[] Rams = Array.Empty<IrRamRecord>();
		public IrRomRecord[] Roms = Array.Empty<IrRomRecord>();
		public IrDisplayRecord[] Displays = Array.Empty<IrDisplayRecord>();
		public IrMergeRecord[] Merges = Array.Empty<IrMergeRecord>();
		public IrMergeDriverMeta[] MergeDriversMeta = Array.Empty<IrMergeDriverMeta>();
		public IrArrivalRecord[] Arrivals = Array.Empty<IrArrivalRecord>();
		public IrArrivalMergeState[] InitialArrivalStates = Array.Empty<IrArrivalMergeState>();

		public int[] ClockGatePositions = Array.Empty<int>();
		public int[] KeyGatePositions = Array.Empty<int>();
		public int[] RomGatePositions = Array.Empty<int>();
		public int[] RamGatePositions = Array.Empty<int>();

		public int[] RootInputSlots = Array.Empty<int>();
		public int[] RootInputPinIds = Array.Empty<int>();
		public int[] RootOutputSlots = Array.Empty<int>();
		public int[] RootOutputPinIds = Array.Empty<int>();

		public IrRegion[] Regions = Array.Empty<IrRegion>();
		public IrPinMapping[] PinMappings = Array.Empty<IrPinMapping>();
		public IrMemoryMapping[] MemoryMappings = Array.Empty<IrMemoryMapping>();
		public IrOrderMapping[] OrderMappings = Array.Empty<IrOrderMapping>();

		public int ConstantDisconnectedSlot;
		public bool HasBuzzer;
		public bool HasAnyFeedbackCuts;
		public bool HasArrivalMerges;
		public double CompileTimeMs;

		public long WorkingSetBytes
		{
			get
			{
				long total = Bytes(Chips) + Bytes(InitialChildren) + Bytes(Pins) + Bytes(ArrivalTargets)
					+ Bytes(Gates) + Bytes(InitialSlots) + Bytes(SlotMeta) + Bytes(ConsumerEdges)
					+ Bytes(AuxSlots) + Bytes(InitialMemoryArena) + Bytes(InitialPulseState)
					+ Bytes(Rams) + Bytes(Roms) + Bytes(Displays) + Bytes(Merges)
					+ Bytes(Arrivals) + Bytes(InitialArrivalStates) + Bytes(Regions)
					+ Bytes(ClockGatePositions) + Bytes(KeyGatePositions) + Bytes(RomGatePositions)
					+ Bytes(RamGatePositions) + Bytes(RootInputSlots) + Bytes(RootInputPinIds)
					+ Bytes(RootOutputSlots) + Bytes(RootOutputPinIds);
				total += (long)(MergeDriversMeta.Length + (long)PinMappings.Length
					+ MemoryMappings.Length + OrderMappings.Length) * IntPtr.Size;
				foreach (IrMergeDriverMeta driver in MergeDriversMeta)
					total += 2L * IntPtr.Size + Bytes(driver.SourcePinIds) + Bytes(driver.SourceParentChipIds);
				foreach (IrPinMapping pin in PinMappings)
					total += IntPtr.Size + 7L * sizeof(int) + 2 + 2L * pin.ChipPath.Length;
				foreach (IrMemoryMapping memory in MemoryMappings)
					total += IntPtr.Size + 5L * sizeof(int) + 1 + 2L * memory.ChipPath.Length;
				foreach (IrOrderMapping order in OrderMappings)
					total += 2L * IntPtr.Size + 2L * order.ChipPath.Length + Bytes(order.SubChipExecutionOrderIds);
				return total;
			}
		}

		static long Bytes<T>(T[] array) where T : struct => (long)array.Length * Marshal.SizeOf<T>();
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct IrChip
	{
		public int Id;
		public ChipType Type;
		public int InputStart;
		public int InputCount;
		public int OutputStart;
		public int OutputCount;
		public int ChildStart;
		public int ChildCount;
		public int InitialReady;
		public int ConnectedInputs;
		public int Gate;
		public int MemoryStart;
		public int MemoryLength;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct IrPin
	{
		public int Id;
		public int Owner;
		public int Input;
		public int SourceCount;
		public IrPinArrival InitialArrival;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct IrPinArrival
	{
		public int LastFrame;
		public int Count;
		public int LatestSource;
		public int LatestOwner;
	}
}
