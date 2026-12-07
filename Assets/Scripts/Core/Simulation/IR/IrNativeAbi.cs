using System;
using System.Runtime.InteropServices;

namespace DLS.Core.Simulation.IR
{
	/// <summary>Validates the managed side of the proposed Windows x64 native ABI.</summary>
	public static class IrNativeAbi
	{
		public const int Revision = 2;

		public static void ValidateManagedX64Layout()
		{
			if (IntPtr.Size != 8 || !BitConverter.IsLittleEndian
				|| RuntimeInformation.ProcessArchitecture != Architecture.X64)
				throw new PlatformNotSupportedException("The IR native ABI requires little-endian x64.");

			Layout<IrGateHot>(16, ("Op", 0), ("Flags", 1), ("Aux16", 2), ("In0", 4), ("In1", 8), ("Out0", 12));
			Layout<IrSlotMeta>(12, ("ConsStart", 0), ("ConsCount", 4), ("Flags", 8));
			Layout<IrConsumerEdge>(12, ("ConsumerGatePos", 0), ("OtherNandSlot", 4), ("NandOutSlot", 8));
			Layout<IrRamRecord>(28, ("AddrSlot", 0), ("DataSlot", 4), ("WriteSlot", 8), ("ResetSlot", 12),
				("ClockSlot", 16), ("OutSlot", 20), ("MemOffset", 24));
			Layout<IrRomRecord>(16, ("AddrSlot", 0), ("Out0Slot", 4), ("Out1Slot", 8), ("MemOffset", 12));
			Layout<IrDisplayRecord>(20, ("InStart", 0), ("Out0Slot", 4), ("Out1Slot", 8), ("Out2Slot", 12), ("MemOffset", 16));
			Layout<IrMergeRecord>(24, ("DriverStart", 0), ("DriverCount", 4), ("TargetSlot", 8),
				("PinRecordIndex", 12), ("WinnerDriverIndex", 16), ("IsConflicting", 20));
			Layout<IrArrivalRecord>(24, ("SourceSlot", 0), ("MergeStateIndex", 4), ("SourcePinId", 8),
				("SourceParentChipId", 12), ("TargetSlot", 16), ("TargetPinRecordIndex", 20));
			Layout<IrArrivalMergeState>(20, ("LastFrame", 0), ("ArrivalsThisFrame", 4), ("State", 8),
				("LatestSourceId", 12), ("LatestSourceParentChipId", 16));
			Layout<IrRegion>(24, ("ChipNodeIndex", 0), ("GateStart", 4), ("GateCount", 8), ("SlotMin", 12),
				("SlotMax", 16), ("HasFeedbackCuts", 20), ("IsAcyclicCone", 21));
			Layout<IrNativeContext>(296,
				("Slots", 0), ("Gates", 8), ("SlotMeta", 16), ("Edges", 24), ("L0Dirty", 32), ("L1Summary", 40),
				("L2Summary", 48), ("AuxSlots", 56), ("MemoryArena", 64), ("PulseState", 72), ("Rams", 80),
				("Roms", 88), ("Displays", 96), ("Merges", 104), ("Arrivals", 112), ("ArrivalStates", 120),
				("ClockGatePositions", 128), ("KeyGatePositions", 136), ("RootInputSlots", 144), ("RootInputShadow", 152),
				("GateCount", 160), ("SlotCount", 164), ("L0Words", 168), ("L1Words", 172), ("L2Words", 176),
				("ClockGateCount", 180), ("KeyGateCount", 184), ("RootInputCount", 188), ("HasBuzzer", 192),
				("SimulationFrame", 196), ("StepsPerClockTransition", 200), ("ForcedClockState", 204),
				("LastClockLevel", 208), ("KeyMask", 216), ("LastKeyMask", 224), ("PcgState", 232),
				("PcgBoolCalls", 240), ("StrictPrngParity", 248), ("HasDynamicUnreadyCuts", 252), ("HasArrivalMerges", 256),
				("MaxSteps", 260), ("StepsDone", 264), ("RealSteps", 268), ("IdleSkippedSteps", 272),
				("GateEvaluations", 280), ("HandbackGatePos", 288), ("HandbackReason", 292));
		}

		static void Layout<T>(int expectedSize, params (string name, int offset)[] fields) where T : struct
		{
			int size = Marshal.SizeOf<T>();
			if (size != expectedSize)
				throw new InvalidOperationException($"{typeof(T).Name}: ABI size {size}, expected {expectedSize}.");
			foreach (var (name, expectedOffset) in fields)
			{
				long offset = Marshal.OffsetOf<T>(name).ToInt64();
				if (offset != expectedOffset)
					throw new InvalidOperationException($"{typeof(T).Name}.{name}: ABI offset {offset}, expected {expectedOffset}.");
			}
		}
	}
}
