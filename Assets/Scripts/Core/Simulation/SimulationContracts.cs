using System;
using System.Collections.Generic;
using DLS.Core.Persistence;
using DLS.Core.Platform;
using DLS.Description;

namespace DLS.Core.Simulation
{
	public enum SimulationBackendKind
	{
		Reference,
		CompactIrManaged,
		NativeAvx2,
		BurstX64,
		NativeScalar
	}

	public sealed class SimulationOptions
	{
		public int? Seed { get; set; }
		public int StepsPerClockTransition { get; set; } = 250;
		public int ForcedClockState { get; set; } = -1; // -1 = normal frame/period clock, 0 = forced low, 1 = forced high
		public bool StrictPrngParity { get; set; } = true;
		public bool EnableIdleSkipping { get; set; } = false;
		public bool EnableAudio { get; set; } = false;
		public bool ReuseStateOnCompile { get; set; } = false;
		public string IrCacheDirectory { get; set; }
	}

	public readonly struct BatchStepResult
	{
		public readonly int TotalSteps;
		public readonly int RealSteps;
		public readonly int IdleSkippedSteps;

		public BatchStepResult(int totalSteps, int realSteps, int idleSkippedSteps)
		{
			TotalSteps = totalSteps;
			RealSteps = realSteps;
			IdleSkippedSteps = idleSkippedSteps;
		}
	}

	public struct SimulationMetrics
	{
		public SimulationBackendKind BackendKind;
		public long TotalSteps;
		public long RealSteps;
		public long IdleSkippedSteps;
		public long GateEvaluations;
		public long NativeSteps;
		public long NativeBatches;
		public long NativeScheduleOperationsElided;
		public long IrCacheHits;
		public long IrCacheMisses;
		public long RescheduleCount;
		public double CompileTimeMs;
		public int GateCount;
		public int SlotCount;
		public int ConsumerEdgeCount;
		// Estimated retained backend payload, not OS process working set.
		public long WorkingSetBytes;
		public int MultiDriverMergeCount;
		public int StraddlingMergeCount;
	}

	public enum SimModificationKind
	{
		AddSubChip,
		RemoveSubChip,
		AddConnection,
		RemoveConnection,
		AddPin,
		RemovePin,
		UpdateInternalState
	}

	public struct SimModificationRequest
	{
		public SimModificationKind Kind;
		public int[] TargetChipPath; // empty = root
		public ChipDescription SubChipDesc;
		public int SubChipId;
		public uint[] SubChipInternalData;
		public PinAddress SourcePin;
		public PinAddress TargetPin;
		public int PinId;
		public bool IsInputPin;
		public uint[] NewInternalState;
	}

	public struct PinStateSnapshot
	{
		public string ChipPath;
		public int PinId;
		public bool IsInput;
		public uint State;
		public int LatestSourceId;
		public int LatestSourceParentChipId;
		public int NumInputsReceivedThisFrame;
		public int LastUpdatedFrame;
		public int NumInputConnections;
		public PinTargetSnapshot[] Targets;
	}

	public struct PinTargetSnapshot
	{
		public string ChipPath;
		public int PinId;
		public bool IsInput;
	}

	public struct InternalMemorySnapshot
	{
		public string ChipPath;
		public ChipType ChipType;
		public uint[] Data;
	}

	public struct ScheduleOrderSnapshot
	{
		public string ChipPath;
		public ChipType ChipType;
		public int NumInputsReady;
		public int NumConnectedInputs;
		public int[] SubChipExecutionOrderIds; // execution order (1st to run .. last to run)
	}

	public sealed class SimulationSnapshot
	{
		public SimulationBackendKind BackendKind;
		public int SimulationFrame;
		public uint PcgState;
		public long RngNextCalls;
		public long RngNextBytesCalls;
		public long PcgBoolCalls;
		public bool NeedsOrderPass;
		public bool CanDynamicReorder;
		public int StepsPerClockTransition;
		public int ForcedClockState;
		public ulong KeyMask;
		public uint[] RootInputStates;
		public uint[] RootOutputStates;
		public PinStateSnapshot[] Pins;
		public InternalMemorySnapshot[] Memories;
		public ScheduleOrderSnapshot[] Orders;
		public double[] AudioAmplitudes;
		public double[] AudioRegisteredAmplitudes;
		public bool AudioHasInput;
		public bool AudioIsSmoothing;

		public ulong ComputeObservableDigest()
		{
			const ulong offset = 14695981039346656037UL;
			const ulong prime = 1099511628211UL;
			ulong h = offset;

			void Mix(uint v)
			{
				h ^= v;
				h *= prime;
			}

			Mix((uint)SimulationFrame);
			if (RootOutputStates != null)
				for (int i = 0; i < RootOutputStates.Length; i++) Mix(RootOutputStates[i]);
			if (Pins != null)
				for (int i = 0; i < Pins.Length; i++) Mix(Pins[i].State);
			if (Memories != null)
				for (int i = 0; i < Memories.Length; i++)
				{
					uint[] data = Memories[i].Data;
					if (data != null)
						for (int j = 0; j < data.Length; j++) Mix(data[j]);
				}

			return h;
		}
	}

	public interface ISimulationInstance : IDisposable
	{
		SimulationBackendKind BackendKind { get; }
		int SimulationFrame { get; }
		uint PcgState { get; }
		int RootInputCount { get; }
		int RootOutputCount { get; }
		SimAudio Audio { get; }
		AtomicKeyboardState Keyboard { get; }

		void SetStepsPerClockTransition(int steps);
		void SetForcedClockState(int forcedState);
		void SetRootInput(int inputIndex, uint state);
		void SetRootInputByPinId(int pinId, uint state);
		uint GetRootInput(int inputIndex);
		uint GetRootOutput(int outputIndex);
		uint GetRootOutputByPinId(int pinId);

		void Step(int count = 1);
		BatchStepResult StepBatch(int maxSteps);
		/// <summary>Updates audio fade and timing without advancing the circuit.</summary>
		void UpdateAudioWhilePaused();
		void ApplyModification(in SimModificationRequest modification);

		bool TryReadSubChipInternalState(int subChipId, out uint[] copy);
		bool TryUpdateSubChipInternalState(int subChipId, uint[] data);
		uint GetSubChipOutputState(int subChipId, int outputIndex);

		SimulationSnapshot CaptureSnapshot(bool includeFullPinTree = true, bool includeMemories = true, bool includeScheduleOrder = true);
		SimulationMetrics GetMetrics();
		void Reset(int? newSeed = null);
	}

	public interface ISimulationBackend
	{
		SimulationBackendKind Kind { get; }
		string Name { get; }
		bool IsAvailable { get; }
		ISimulationInstance CreateInstance(ChipDescription rootChip, CoreChipLibrary library, SimulationOptions options = null);
	}
}
