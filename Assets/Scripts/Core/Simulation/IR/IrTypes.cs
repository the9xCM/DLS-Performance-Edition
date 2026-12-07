using System.Runtime.InteropServices;

namespace DLS.Core.Simulation.IR
{
	public enum IrOpKind : byte
	{
		Nop = 0,
		Nand = 1,
		NandNot = 2,
		Clock = 3,
		TriStateBuffer = 4,
		Key = 5,
		Pulse = 6,
		Split4To1 = 7,
		Split8To4 = 8,
		Split8To1 = 9,
		Merge1To4 = 10,
		Merge1To8 = 11,
		Merge4To8 = 12,
		Buzzer = 13,
		BusCopy = 14,
		Ram8 = 15,
		Rom256x16 = 16,
		DisplayRgb = 17,
		DisplayDot = 18,
		MergeGroup = 19,
		ArrivalMerge = 20
	}

	public static class IrGateFlags
	{
		public const byte None = 0;
		public const byte ReArmOnEval = 1 << 0;
		public const byte HasConflict = 1 << 1;
	}

	public static class IrSlotFlags
	{
		public const ushort None = 0;
		public const ushort RootInput = 1 << 0;
		public const ushort ConstantDisconnected = 1 << 1;
		public const ushort MultiDriverTarget = 1 << 2;
	}

	/// <summary>
	/// 16-byte cache-aligned hot gate descriptor (4 gates per 64B cache line).
	/// Draft binary layout for eventual native and Burst kernels.
	/// </summary>
	[StructLayout(LayoutKind.Sequential, Size = 16)]
	public struct IrGateHot
	{
		public byte Op;      // IrOpKind
		public byte Flags;   // IrGateFlags
		public ushort Aux16; // Key ASCII char, NandNot Out1 offset, or auxiliary small index
		public int In0;      // First input slot in the baseline managed evaluator
		public int In1;      // Reserved for later opcode-specific operands
		public int Out0;     // First output slot in the baseline managed evaluator
	}

	/// <summary>
	/// Per-slot consumer span. A slot can have more than 65,535 targets.
	/// </summary>
	[StructLayout(LayoutKind.Sequential, Size = 12)]
	public struct IrSlotMeta
	{
		public int ConsStart;
		public int ConsCount;
		public ushort Flags;
	}

	/// <summary>
	/// 12-byte coalesced consumer edge with inline NAND controlling-value filter metadata.
	/// </summary>
	[StructLayout(LayoutKind.Sequential, Size = 12)]
	public struct IrConsumerEdge
	{
		public int ConsumerGatePos; // Schedule bit index in L0Dirty
		public int OtherNandSlot;   // >= 0 for 2-input distinct-input NAND; -1 otherwise
		public int NandOutSlot;     // NAND output slot when OtherNandSlot >= 0; -1 otherwise
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct IrRamRecord
	{
		public int AddrSlot;
		public int DataSlot;
		public int WriteSlot;
		public int ResetSlot;
		public int ClockSlot;
		public int OutSlot;
		public int MemOffset; // 257 uints: [0..255] memory, [256] prevClock
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct IrRomRecord
	{
		public int AddrSlot;
		public int Out0Slot; // OUT B (high byte)
		public int Out1Slot; // OUT A (low byte)
		public int MemOffset; // 256 uints
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct IrDisplayRecord
	{
		public int InStart;   // Index into AuxSlots (8 inputs for DisplayRGB, 6 for DisplayDot)
		public int Out0Slot;
		public int Out1Slot;
		public int Out2Slot;
		public int MemOffset; // 513 uints: [0..255] front, [256..511] back, [512] prevClock
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct IrMergeRecord
	{
		public int DriverStart; // Index into AuxSlots (each entry is driver slot)
		public int DriverCount;
		public int TargetSlot;
		public int PinRecordIndex; // Index into ColdPinMetadata for winner tracking
		public int WinnerDriverIndex;
		public int IsConflicting;
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct IrArrivalRecord
	{
		public int SourceSlot;
		public int MergeStateIndex;
		public int SourcePinId;
		public int SourceParentChipId;
		public int TargetSlot;
		public int TargetPinRecordIndex;
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct IrArrivalMergeState
	{
		public int LastFrame;
		public int ArrivalsThisFrame;
		public uint State;
		public int LatestSourceId;
		public int LatestSourceParentChipId;
	}

	/// <summary>
	/// Hierarchical region metadata for future SCC analysis, cache partitioning, and native codegen.
	/// </summary>
	[StructLayout(LayoutKind.Sequential)]
	public struct IrRegion
	{
		public int ChipNodeIndex;
		public int GateStart;
		public int GateCount;
		public int SlotMin;
		public int SlotMax;
		public byte HasFeedbackCuts;
		public byte IsAcyclicCone;
	}

	/// <summary>
	/// Unmanaged execution context shared between C#, Native Zen 3 DLL, and Unity Burst kernels.
	/// </summary>
	[StructLayout(LayoutKind.Sequential)]
	public unsafe struct IrNativeContext
	{
		public uint* Slots;
		public IrGateHot* Gates;
		public IrSlotMeta* SlotMeta;
		public IrConsumerEdge* Edges;
		public ulong* L0Dirty;
		public ulong* L1Summary;
		public ulong* L2Summary;
		public int* AuxSlots;
		public uint* MemoryArena;
		public uint* PulseState;
		public IrRamRecord* Rams;
		public IrRomRecord* Roms;
		public IrDisplayRecord* Displays;
		public IrMergeRecord* Merges;
		public IrArrivalRecord* Arrivals;
		public IrArrivalMergeState* ArrivalStates;
		public int* ClockGatePositions;
		public int* KeyGatePositions;
		public int* RootInputSlots;
		public uint* RootInputShadow;

		public int GateCount;
		public int SlotCount;
		public int L0Words;
		public int L1Words;
		public int L2Words;
		public int ClockGateCount;
		public int KeyGateCount;
		public int RootInputCount;
		public int HasBuzzer;

		// Dynamic execution state
		public int SimulationFrame;
		public int StepsPerClockTransition;
		public int ForcedClockState;
		public int LastClockLevel;
		public ulong KeyMask;
		public ulong LastKeyMask;
		public uint PcgState;
		public long PcgBoolCalls;
		public int StrictPrngParity;
		public int HasDynamicUnreadyCuts;
		public int HasArrivalMerges;

		// Batch / Idle control
		public int MaxSteps;
		public int StepsDone;
		public int RealSteps;
		public int IdleSkippedSteps;
		public long GateEvaluations;
		public int HandbackGatePos;
		public int HandbackReason; // 0=Done, 1=Buzzer, 2=DynamicReorderCheck, 3=MergeWinnerUpdate
	}
}
