using System;
using System.Collections.Generic;
using System.Diagnostics;
using DLS.Core.Persistence;
using DLS.Core.Platform;
using DLS.Description;

namespace DLS.Core.Simulation.Reference
{
	public sealed class ReferenceSimulationBackend : ISimulationBackend
	{
		public SimulationBackendKind Kind => SimulationBackendKind.Reference;
		public string Name => "Reference (Stock DLS 2.1.6 Tree Walker)";
		public bool IsAvailable => true;

		public ISimulationInstance CreateInstance(ChipDescription rootChip, CoreChipLibrary library, SimulationOptions options = null)
		{
			return new ReferenceSimulationInstance(rootChip, library, options ?? new SimulationOptions());
		}
	}

	public sealed class ReferenceSimulationInstance : ISimulationInstance
	{
		readonly ChipDescription _rootDesc;
		readonly CoreChipLibrary _library;
		readonly SimulationOptions _options;
		readonly RefSimulator _simulator;
		RefSimChip _rootChip;
		uint[] _rootInputStates;
		double _compileMs;

		public ReferenceSimulationInstance(ChipDescription rootChip, CoreChipLibrary library, SimulationOptions options)
		{
			_rootDesc = rootChip ?? throw new ArgumentNullException(nameof(rootChip));
			_library = library ?? throw new ArgumentNullException(nameof(library));
			_options = options ?? new SimulationOptions();

			IRandomSource rng = _options.Seed.HasValue ? new SystemRandomSource(_options.Seed.Value) : new SystemRandomSource();
			_simulator = new RefSimulator(rng, new SimAudio(), new AtomicKeyboardState(), _options.EnableAudio)
			{
				StepsPerClockTransition = _options.StepsPerClockTransition,
				ForcedClockState = _options.ForcedClockState
			};

			Stopwatch sw = Stopwatch.StartNew();
			_rootChip = _simulator.BuildSimChip(_rootDesc, _library);
			sw.Stop();
			_compileMs = sw.Elapsed.TotalMilliseconds;

			_rootInputStates = new uint[_rootChip.InputPins.Length];
			for (int i = 0; i < _rootInputStates.Length; i++)
			{
				_rootInputStates[i] = PinState.AllDisconnectedState;
			}
		}

		public SimulationBackendKind BackendKind => SimulationBackendKind.Reference;
		public int SimulationFrame => _simulator.SimulationFrame;
		public uint PcgState => _simulator.Pcg.State;
		public int RootInputCount => _rootChip.InputPins.Length;
		public int RootOutputCount => _rootChip.OutputPins.Length;
		public SimAudio Audio => _simulator.Audio;
		public AtomicKeyboardState Keyboard => _simulator.Keyboard;
		public RefSimChip RootSimChip => _rootChip;
		internal RefSimulator EditHost => _simulator;
		internal uint[] PendingRootInputs => _rootInputStates;

		public void SetStepsPerClockTransition(int steps) => _simulator.StepsPerClockTransition = steps;
		public void SetForcedClockState(int forcedState) => _simulator.ForcedClockState = forcedState;

		public void SetRootInput(int inputIndex, uint state)
		{
			if ((uint)inputIndex >= (uint)_rootInputStates.Length) return;
			_rootInputStates[inputIndex] = state;
		}

		public void SetRootInputByPinId(int pinId, uint state)
		{
			for (int i = 0; i < _rootChip.InputPins.Length; i++)
			{
				if (_rootChip.InputPins[i].ID == pinId)
				{
					_rootInputStates[i] = state;
					return;
				}
			}
		}

		public uint GetRootInput(int inputIndex)
			=> (uint)inputIndex < (uint)_rootChip.InputPins.Length ? _rootChip.InputPins[inputIndex].State : 0u;

		public uint GetRootOutput(int outputIndex)
			=> (uint)outputIndex < (uint)_rootChip.OutputPins.Length ? _rootChip.OutputPins[outputIndex].State : 0u;

		public uint GetRootOutputByPinId(int pinId)
		{
			for (int i = 0; i < _rootChip.OutputPins.Length; i++)
			{
				if (_rootChip.OutputPins[i].ID == pinId) return _rootChip.OutputPins[i].State;
			}
			return PinState.AllDisconnectedState;
		}

		public void Step(int count = 1)
		{
			for (int i = 0; i < count; i++)
			{
				_simulator.ApplyModifications();
				_simulator.RunSimulationStep(_rootChip, _rootInputStates);
			}
		}

		public void UpdateAudioWhilePaused() => _simulator.UpdateInPausedState();

		public BatchStepResult StepBatch(int maxSteps)
		{
			Step(maxSteps);
			int executed = Math.Max(0, maxSteps);
			return new BatchStepResult(executed, executed, 0);
		}

		public void ApplyModification(in SimModificationRequest mod)
		{
			RefSimChip target = ResolveChipByPath(mod.TargetChipPath);
			if (target == null) return;

			RefSimulator.SimModifyCommand cmd = new RefSimulator.SimModifyCommand { ModifyTarget = target };
			switch (mod.Kind)
			{
				case SimModificationKind.AddSubChip:
					cmd.Type = RefSimulator.SimModifyCommand.ModificationType.AddSubChip;
					cmd.ChipDesc = mod.SubChipDesc;
					cmd.Library = _library;
					cmd.SubChipId = mod.SubChipId;
					cmd.SubChipInternalData = mod.SubChipInternalData;
					break;
				case SimModificationKind.RemoveSubChip:
					cmd.Type = RefSimulator.SimModifyCommand.ModificationType.RemoveSubChip;
					cmd.RemoveSubChipId = mod.SubChipId;
					break;
				case SimModificationKind.AddConnection:
					cmd.Type = RefSimulator.SimModifyCommand.ModificationType.AddConnection;
					cmd.SourcePinAddress = mod.SourcePin;
					cmd.TargetPinAddress = mod.TargetPin;
					break;
				case SimModificationKind.RemoveConnection:
					cmd.Type = RefSimulator.SimModifyCommand.ModificationType.RemoveConnection;
					cmd.SourcePinAddress = mod.SourcePin;
					cmd.TargetPinAddress = mod.TargetPin;
					break;
				case SimModificationKind.AddPin:
					cmd.Type = RefSimulator.SimModifyCommand.ModificationType.AddPin;
					cmd.AddPinId = mod.PinId;
					cmd.PinIsInput = mod.IsInputPin;
					break;
				case SimModificationKind.RemovePin:
					cmd.Type = RefSimulator.SimModifyCommand.ModificationType.RemovePin;
					cmd.RemovePinId = mod.PinId;
					break;
				case SimModificationKind.UpdateInternalState:
					cmd.Type = RefSimulator.SimModifyCommand.ModificationType.UpdateInternalState;
					cmd.NewInternalState = mod.NewInternalState;
					break;
			}

			RefSimPin[] previousInputs = _rootChip.InputPins;
			_simulator.EnqueueModification(cmd);
			_simulator.ApplyModifications();
			if (!ReferenceEquals(previousInputs, _rootChip.InputPins))
			{
				var inputs = new uint[_rootChip.InputPins.Length];
				for (int i = 0; i < inputs.Length; i++)
				{
					int previousIndex = Array.IndexOf(previousInputs, _rootChip.InputPins[i]);
					inputs[i] = previousIndex < 0 ? PinState.AllDisconnectedState : _rootInputStates[previousIndex];
				}
				_rootInputStates = inputs;
			}
		}

		RefSimChip ResolveChipByPath(int[] path)
		{
			RefSimChip cur = _rootChip;
			if (path == null) return cur;
			for (int i = 0; i < path.Length; i++)
			{
				(bool ok, RefSimChip next) = cur.TryGetSubChipFromID(path[i]);
				if (!ok) return null;
				cur = next;
			}
			return cur;
		}

		public bool TryReadSubChipInternalState(int subChipId, out uint[] copy)
		{
			(bool ok, RefSimChip sub) = _rootChip.TryGetSubChipFromID(subChipId);
			if (!ok || sub.InternalState == null)
			{
				copy = null;
				return false;
			}
			copy = (uint[])sub.InternalState.Clone();
			return true;
		}

		public bool TryUpdateSubChipInternalState(int subChipId, uint[] data)
		{
			(bool ok, RefSimChip sub) = _rootChip.TryGetSubChipFromID(subChipId);
			if (!ok || data == null) return false;
			sub.UpdateInternalState(data);
			return true;
		}

		public uint GetSubChipOutputState(int subChipId, int outputIndex)
		{
			(bool ok, RefSimChip sub) = _rootChip.TryGetSubChipFromID(subChipId);
			if (!ok || (uint)outputIndex >= (uint)sub.OutputPins.Length) return PinState.AllDisconnectedState;
			return sub.OutputPins[outputIndex].State;
		}

		public SimulationSnapshot CaptureSnapshot(bool includeFullPinTree = true, bool includeMemories = true, bool includeScheduleOrder = true)
		{
			List<PinStateSnapshot> pins = includeFullPinTree ? new List<PinStateSnapshot>(256) : null;
			List<InternalMemorySnapshot> memories = includeMemories ? new List<InternalMemorySnapshot>(32) : null;
			List<ScheduleOrderSnapshot> orders = includeScheduleOrder ? new List<ScheduleOrderSnapshot>(32) : null;
			var paths = new Dictionary<RefSimChip, string>();
			IndexPaths(_rootChip, "root");

			Walk(_rootChip, "root");

			void IndexPaths(RefSimChip chip, string path)
			{
				paths.Add(chip, path);
				foreach (RefSimChip child in chip.OriginalSubChipsOrder)
					IndexPaths(child, path + "/" + child.ID);
			}

			PinTargetSnapshot[] CaptureTargets(RefSimPin source)
			{
				var targets = new PinTargetSnapshot[source.ConnectedTargetPins.Length];
				for (int i = 0; i < targets.Length; i++)
				{
					RefSimPin target = source.ConnectedTargetPins[i];
					targets[i] = new PinTargetSnapshot
					{
						ChipPath = paths.TryGetValue(target.parentChip, out string path) ? path : "removed/" + target.parentChip.ID,
						PinId = target.ID,
						IsInput = target.isInput
					};
				}
				return targets;
			}

			void Walk(RefSimChip chip, string path)
			{
				if (pins != null)
				{
					for (int i = 0; i < chip.InputPins.Length; i++)
					{
						RefSimPin p = chip.InputPins[i];
						pins.Add(new PinStateSnapshot
						{
							ChipPath = path,
							PinId = p.ID,
							IsInput = true,
							State = p.State,
							LatestSourceId = p.latestSourceID,
							LatestSourceParentChipId = p.latestSourceParentChipID,
							NumInputsReceivedThisFrame = p.numInputsReceivedThisFrame,
							LastUpdatedFrame = p.lastUpdatedFrameIndex,
							NumInputConnections = p.numInputConnections,
							Targets = CaptureTargets(p)
						});
					}
					for (int i = 0; i < chip.OutputPins.Length; i++)
					{
						RefSimPin p = chip.OutputPins[i];
						pins.Add(new PinStateSnapshot
						{
							ChipPath = path,
							PinId = p.ID,
							IsInput = false,
							State = p.State,
							LatestSourceId = p.latestSourceID,
							LatestSourceParentChipId = p.latestSourceParentChipID,
							NumInputsReceivedThisFrame = p.numInputsReceivedThisFrame,
							LastUpdatedFrame = p.lastUpdatedFrameIndex,
							NumInputConnections = p.numInputConnections,
							Targets = CaptureTargets(p)
						});
					}
				}

				if (memories != null && chip.InternalState != null && chip.InternalState.Length > 0)
				{
					memories.Add(new InternalMemorySnapshot
					{
						ChipPath = path,
						ChipType = chip.ChipType,
						Data = (uint[])chip.InternalState.Clone()
					});
				}

				if (orders != null)
				{
					int[] execOrder = new int[chip.SubChips.Length];
					for (int i = 0; i < chip.SubChips.Length; i++)
					{
						execOrder[i] = chip.SubChips[chip.SubChips.Length - 1 - i].ID;
					}
					orders.Add(new ScheduleOrderSnapshot
					{
						ChipPath = path,
						ChipType = chip.ChipType,
						NumConnectedInputs = chip.numConnectedInputs,
						NumInputsReady = chip.numInputsReady,
						SubChipExecutionOrderIds = execOrder
					});
				}

				for (int i = 0; i < chip.OriginalSubChipsOrder.Length; i++)
				{
					RefSimChip sub = chip.OriginalSubChipsOrder[i];
					Walk(sub, path + "/" + sub.ID);
				}
			}

			uint[] rootOut = new uint[_rootChip.OutputPins.Length];
			for (int i = 0; i < rootOut.Length; i++) rootOut[i] = _rootChip.OutputPins[i].State;

			return new SimulationSnapshot
			{
				BackendKind = SimulationBackendKind.Reference,
				SimulationFrame = _simulator.SimulationFrame,
				PcgState = _simulator.Pcg.State,
				RngNextCalls = _simulator.Rng.NextCallCount,
				RngNextBytesCalls = _simulator.Rng.NextBytesCallCount,
				PcgBoolCalls = _simulator.Pcg.RandomBoolCalls,
				NeedsOrderPass = _simulator.NeedsOrderPass,
				CanDynamicReorder = _simulator.CanDynamicReorderThisFrame,
				StepsPerClockTransition = _simulator.StepsPerClockTransition,
				ForcedClockState = _simulator.ForcedClockState,
				KeyMask = Keyboard.GetKeyMask(),
				RootInputStates = (uint[])_rootInputStates.Clone(),
				RootOutputStates = rootOut,
				Pins = pins?.ToArray(),
				Memories = memories?.ToArray(),
				Orders = orders?.ToArray(),
				AudioAmplitudes = (double[])_simulator.Audio.targetAmplitudesPerFreq.Clone(),
				AudioRegisteredAmplitudes = _simulator.Audio.CopyRegisteredAmplitudes(),
				AudioHasInput = _simulator.Audio.HasInput,
				AudioIsSmoothing = _simulator.Audio.IsSmoothing
			};
		}

		public SimulationMetrics GetMetrics()
		{
			int gates = 0, pins = 0;
			void Count(RefSimChip c)
			{
				pins += c.InputPins.Length + c.OutputPins.Length;
				if (c.IsBuiltin) gates++;
				for (int i = 0; i < c.SubChips.Length; i++) Count(c.SubChips[i]);
			}
			Count(_rootChip);

			return new SimulationMetrics
			{
				BackendKind = SimulationBackendKind.Reference,
				TotalSteps = _simulator.TotalSteps,
				RealSteps = _simulator.TotalSteps,
				IdleSkippedSteps = 0,
				GateEvaluations = _simulator.GateEvaluations,
				RescheduleCount = _simulator.RescheduleCount,
				CompileTimeMs = _compileMs,
				GateCount = gates,
				SlotCount = pins
			};
		}

		public void Reset(int? newSeed = null)
		{
			IRandomSource nextRng = newSeed.HasValue
				? new SystemRandomSource(newSeed.Value)
				: (_options.Seed.HasValue ? new SystemRandomSource(_options.Seed.Value) : new SystemRandomSource());
			_simulator.Reset(nextRng);
			Stopwatch sw = Stopwatch.StartNew();
			_rootChip = _simulator.BuildSimChip(_rootDesc, _library);
			sw.Stop();
			_compileMs = sw.Elapsed.TotalMilliseconds;
			_rootInputStates = new uint[_rootChip.InputPins.Length];
			for (int i = 0; i < _rootInputStates.Length; i++)
				_rootInputStates[i] = PinState.AllDisconnectedState;
		}

		public void Dispose() { }
	}
}
