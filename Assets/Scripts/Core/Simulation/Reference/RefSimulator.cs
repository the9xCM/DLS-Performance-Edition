using System;
using System.Collections.Generic;
using System.Diagnostics;
using DLS.Core.Persistence;
using DLS.Core.Platform;
using DLS.Description;

namespace DLS.Core.Simulation.Reference
{
	/// <summary>
	/// Instance-isolated exact reference simulator matching stock DLS 2.1.6 Simulator.cs semantics 1:1.
	/// </summary>
	public sealed class RefSimulator
	{
		readonly Stopwatch _stopwatch = Stopwatch.StartNew();
		readonly Queue<SimModifyCommand> _modificationQueue = new Queue<SimModifyCommand>();

		public IRandomSource Rng { get; private set; }
		public Pcg32State Pcg;
		public SimAudio Audio { get; }
		public AtomicKeyboardState Keyboard { get; }

		public int StepsPerClockTransition;
		public int ForcedClockState = -1;
		public int SimulationFrame;
		public bool NeedsOrderPass = true;
		public bool CanDynamicReorderThisFrame;
		public bool EnableAudioTiming;

		public long TotalSteps;
		public long GateEvaluations;
		public long RescheduleCount;

		RefSimChip _prevRootSimChip;
		double _elapsedSecondsOld;

		public RefSimulator(IRandomSource rng, SimAudio audio, AtomicKeyboardState keyboard, bool enableAudioTiming = false)
		{
			Rng = rng ?? new SystemRandomSource();
			Audio = audio ?? new SimAudio();
			Keyboard = keyboard ?? new AtomicKeyboardState();
			EnableAudioTiming = enableAudioTiming;
		}

		public void Reset(IRandomSource newRng = null)
		{
			if (newRng != null) Rng = newRng;
			SimulationFrame = 0;
			Pcg = default;
			NeedsOrderPass = true;
			CanDynamicReorderThisFrame = false;
			_prevRootSimChip = null;
			TotalSteps = 0;
			GateEvaluations = 0;
			RescheduleCount = 0;
			_modificationQueue.Clear();
			_stopwatch.Restart();
			_elapsedSecondsOld = 0;
			Audio.Reset();
		}

		public RefSimChip BuildSimChip(ChipDescription chipDesc, CoreChipLibrary library, int subChipId = -1, uint[] internalState = null)
		{
			SubChipDescription[] subDescs = chipDesc.SubChips ?? Array.Empty<SubChipDescription>();
			RefSimChip[] subchips = subDescs.Length == 0 ? Array.Empty<RefSimChip>() : new RefSimChip[subDescs.Length];

			for (int i = 0; i < subDescs.Length; i++)
			{
				SubChipDescription subchipDesc = subDescs[i];
				ChipDescription subchipFullDesc = library.GetChipDescription(subchipDesc.Name);
				subchips[i] = BuildSimChip(subchipFullDesc, library, subchipDesc.ID, subchipDesc.InternalData);
			}

			RefSimChip simChip = new RefSimChip(chipDesc, subChipId, internalState, subchips, Rng);
			WireDescription[] wires = chipDesc.Wires ?? Array.Empty<WireDescription>();
			for (int i = 0; i < wires.Length; i++)
			{
				simChip.AddConnection(wires[i].SourcePinAddress, wires[i].TargetPinAddress);
			}

			return simChip;
		}

		public void RunSimulationStep(RefSimChip rootSimChip, uint[] rootInputStates)
		{
			Audio.InitFrame();

			if (!ReferenceEquals(rootSimChip, _prevRootSimChip))
			{
				NeedsOrderPass = true;
				_prevRootSimChip = rootSimChip;
			}

			Pcg.Reseed((uint)Rng.Next());
			CanDynamicReorderThisFrame = SimulationFrame % 100 == 0;
			SimulationFrame++;
			TotalSteps++;

			if (rootInputStates != null)
			{
				int count = Math.Min(rootInputStates.Length, rootSimChip.InputPins.Length);
				for (int i = 0; i < count; i++)
				{
					PinState.Set(ref rootSimChip.InputPins[i].State, rootInputStates[i]);
				}
			}

			if (NeedsOrderPass)
			{
				StepChipReorder(rootSimChip);
				NeedsOrderPass = false;
			}
			else
			{
				StepChip(rootSimChip);
			}

			UpdateAudioState();
		}

		public void UpdateInPausedState()
		{
			Audio.InitFrame();
			UpdateAudioState();
		}

		internal void UpdateAudioState()
		{
			if (!EnableAudioTiming)
			{
				Audio.NotifyAllNotesRegistered(0.0);
				return;
			}

			double elapsedSeconds = _stopwatch.Elapsed.TotalSeconds;
			double dt = SimulationFrame <= 1 ? 0.0 : elapsedSeconds - _elapsedSecondsOld;
			_elapsedSecondsOld = _stopwatch.Elapsed.TotalSeconds;
			Audio.NotifyAllNotesRegistered(dt);
		}

		void StepChip(RefSimChip chip)
		{
			chip.Sim_PropagateInputs(SimulationFrame, ref Pcg);

			for (int i = chip.SubChips.Length - 1; i >= 0; i--)
			{
				RefSimChip nextSubChip = chip.SubChips[i];

				if (CanDynamicReorderThisFrame && i > 0 && !nextSubChip.Sim_IsReady() && Pcg.NextBool())
				{
					RefSimChip potentialSwapChip = chip.SubChips[i - 1];
					if (!ChipTypeHelper.IsBusOriginType(potentialSwapChip.ChipType))
					{
						nextSubChip = potentialSwapChip;
						(chip.SubChips[i], chip.SubChips[i - 1]) = (chip.SubChips[i - 1], chip.SubChips[i]);
						RescheduleCount++;
					}
				}

				if (nextSubChip.IsBuiltin) ProcessBuiltinChip(nextSubChip);
				else StepChip(nextSubChip);

				nextSubChip.Sim_PropagateOutputs(SimulationFrame, ref Pcg);
			}
		}

		void StepChipReorder(RefSimChip chip)
		{
			chip.Sim_PropagateInputs(SimulationFrame, ref Pcg);

			RefSimChip[] subChips = chip.SubChips;
			int numRemaining = subChips.Length;

			while (numRemaining > 0)
			{
				int nextSubChipIndex = ChooseNextSubChip(subChips, numRemaining);
				RefSimChip nextSubChip = subChips[nextSubChipIndex];

				(subChips[nextSubChipIndex], subChips[numRemaining - 1]) = (subChips[numRemaining - 1], subChips[nextSubChipIndex]);
				numRemaining--;

				if (nextSubChip.ChipType == ChipType.Custom) StepChipReorder(nextSubChip);
				else ProcessBuiltinChip(nextSubChip);

				nextSubChip.Sim_PropagateOutputs(SimulationFrame, ref Pcg);
			}
		}

		int ChooseNextSubChip(RefSimChip[] subChips, int num)
		{
			bool noSubChipsReady = true;
			bool isNonBusChipRemaining = false;
			int nextSubChipIndex = -1;

			for (int i = 0; i < num; i++)
			{
				RefSimChip subChip = subChips[i];
				if (subChip.Sim_IsReady())
				{
					noSubChipsReady = false;
					nextSubChipIndex = i;
					break;
				}

				isNonBusChipRemaining |= !ChipTypeHelper.IsBusOriginType(subChip.ChipType);
			}

			if (noSubChipsReady)
			{
				nextSubChipIndex = Rng.Next(0, num);

				if (isNonBusChipRemaining)
				{
					for (int i = 0; i < num; i++)
					{
						if (!ChipTypeHelper.IsBusOriginType(subChips[nextSubChipIndex].ChipType)) break;
						nextSubChipIndex = (nextSubChipIndex + 1) % num;
					}
				}
			}

			return nextSubChipIndex;
		}

		void ProcessBuiltinChip(RefSimChip chip)
		{
			GateEvaluations++;
			switch (chip.ChipType)
			{
				case ChipType.Nand:
				{
					uint nandOp = 1u ^ (chip.InputPins[0].State & chip.InputPins[1].State);
					chip.OutputPins[0].State = (ushort)(nandOp & 1u);
					break;
				}
				case ChipType.Clock:
				{
					bool high = ForcedClockState >= 0
						? ForcedClockState == 1
						: StepsPerClockTransition != 0 && ((SimulationFrame / StepsPerClockTransition) & 1) == 0;
					PinState.Set(ref chip.OutputPins[0].State, high ? PinState.LogicHigh : PinState.LogicLow);
					break;
				}
				case ChipType.Pulse:
				{
					const int pulseDurationIndex = 0;
					const int pulseTicksRemainingIndex = 1;
					const int pulseInputOldIndex = 2;

					uint inputState = chip.InputPins[0].State;
					bool pulseInputHigh = PinState.FirstBitHigh(inputState);
					uint pulseTicksRemaining = chip.InternalState[pulseTicksRemainingIndex];

					if (pulseTicksRemaining == 0)
					{
						bool isRisingEdge = pulseInputHigh && chip.InternalState[pulseInputOldIndex] == 0;
						if (isRisingEdge)
						{
							pulseTicksRemaining = chip.InternalState[pulseDurationIndex];
							chip.InternalState[pulseTicksRemainingIndex] = pulseTicksRemaining;
						}
					}

					uint outputState = PinState.LogicLow;
					if (pulseTicksRemaining > 0)
					{
						chip.InternalState[pulseTicksRemainingIndex]--;
						outputState = PinState.LogicHigh;
					}
					else if (PinState.GetTristateFlags(inputState) != 0)
					{
						PinState.SetAllDisconnected(ref outputState);
					}

					chip.OutputPins[0].State = outputState;
					chip.InternalState[pulseInputOldIndex] = pulseInputHigh ? 1u : 0u;
					break;
				}
				case ChipType.Split_4To1Bit:
				{
					uint inState4Bit = chip.InputPins[0].State;
					chip.OutputPins[0].State = (inState4Bit >> 3) & PinState.SingleBitMask;
					chip.OutputPins[1].State = (inState4Bit >> 2) & PinState.SingleBitMask;
					chip.OutputPins[2].State = (inState4Bit >> 1) & PinState.SingleBitMask;
					chip.OutputPins[3].State = (inState4Bit >> 0) & PinState.SingleBitMask;
					break;
				}
				case ChipType.Merge_1To4Bit:
				{
					uint stateA = chip.InputPins[3].State & PinState.SingleBitMask;
					uint stateB = chip.InputPins[2].State & PinState.SingleBitMask;
					uint stateC = chip.InputPins[1].State & PinState.SingleBitMask;
					uint stateD = chip.InputPins[0].State & PinState.SingleBitMask;
					chip.OutputPins[0].State = stateA | (stateB << 1) | (stateC << 2) | (stateD << 3);
					break;
				}
				case ChipType.Merge_1To8Bit:
				{
					uint stateA = chip.InputPins[7].State & PinState.SingleBitMask;
					uint stateB = chip.InputPins[6].State & PinState.SingleBitMask;
					uint stateC = chip.InputPins[5].State & PinState.SingleBitMask;
					uint stateD = chip.InputPins[4].State & PinState.SingleBitMask;
					uint stateE = chip.InputPins[3].State & PinState.SingleBitMask;
					uint stateF = chip.InputPins[2].State & PinState.SingleBitMask;
					uint stateG = chip.InputPins[1].State & PinState.SingleBitMask;
					uint stateH = chip.InputPins[0].State & PinState.SingleBitMask;
					chip.OutputPins[0].State = stateA | (stateB << 1) | (stateC << 2) | (stateD << 3) |
					                          (stateE << 4) | (stateF << 5) | (stateG << 6) | (stateH << 7);
					break;
				}
				case ChipType.Merge_4To8Bit:
				{
					RefSimPin in4A = chip.InputPins[0];
					RefSimPin in4B = chip.InputPins[1];
					RefSimPin out8 = chip.OutputPins[0];
					PinState.Set8BitFrom4BitSources(ref out8.State, in4B.State, in4A.State);
					break;
				}
				case ChipType.Split_8To4Bit:
				{
					RefSimPin in8 = chip.InputPins[0];
					RefSimPin out4A = chip.OutputPins[0];
					RefSimPin out4B = chip.OutputPins[1];
					PinState.Set4BitFrom8BitSource(ref out4A.State, in8.State, false);
					PinState.Set4BitFrom8BitSource(ref out4B.State, in8.State, true);
					break;
				}
				case ChipType.Split_8To1Bit:
				{
					uint in8 = chip.InputPins[0].State;
					chip.OutputPins[0].State = (in8 >> 7) & PinState.SingleBitMask;
					chip.OutputPins[1].State = (in8 >> 6) & PinState.SingleBitMask;
					chip.OutputPins[2].State = (in8 >> 5) & PinState.SingleBitMask;
					chip.OutputPins[3].State = (in8 >> 4) & PinState.SingleBitMask;
					chip.OutputPins[4].State = (in8 >> 3) & PinState.SingleBitMask;
					chip.OutputPins[5].State = (in8 >> 2) & PinState.SingleBitMask;
					chip.OutputPins[6].State = (in8 >> 1) & PinState.SingleBitMask;
					chip.OutputPins[7].State = (in8 >> 0) & PinState.SingleBitMask;
					break;
				}
				case ChipType.TriStateBuffer:
				{
					RefSimPin dataPin = chip.InputPins[0];
					RefSimPin enablePin = chip.InputPins[1];
					RefSimPin outputPin = chip.OutputPins[0];

					if (PinState.FirstBitHigh(enablePin.State)) outputPin.State = dataPin.State;
					else PinState.SetAllDisconnected(ref outputPin.State);
					break;
				}
				case ChipType.Key:
				{
					char key = (char)chip.InternalState[0];
					bool isHeld = key is >= 'A' and <= 'Z' or >= '0' and <= '9' && Keyboard.IsKeyHeld(key);
					chip.OutputPins[0].State = isHeld ? PinState.LogicHigh : PinState.LogicLow;
					break;
				}
				case ChipType.DisplayRGB:
				{
					const uint addressSpace = 256;
					uint addressPin = chip.InputPins[0].State;
					uint redPin = chip.InputPins[1].State;
					uint greenPin = chip.InputPins[2].State;
					uint bluePin = chip.InputPins[3].State;
					uint resetPin = chip.InputPins[4].State;
					uint writePin = chip.InputPins[5].State;
					uint refreshPin = chip.InputPins[6].State;
					uint clockPin = chip.InputPins[7].State;

					int lastIdx = chip.InternalState.Length - 1;
					bool clockHigh = PinState.FirstBitHigh(clockPin);
					bool isRisingEdge = clockHigh && chip.InternalState[lastIdx] == 0;
					chip.InternalState[lastIdx] = clockHigh ? 1u : 0u;

					if (isRisingEdge)
					{
						if (PinState.FirstBitHigh(resetPin))
						{
							for (int i = 0; i < addressSpace; i++) chip.InternalState[i + addressSpace] = 0;
						}
						else if (PinState.FirstBitHigh(writePin))
						{
							uint addressIndex = PinState.GetBitStates(addressPin) + addressSpace;
							uint data = (uint)(PinState.GetBitStates(redPin) | (PinState.GetBitStates(greenPin) << 4) | (PinState.GetBitStates(bluePin) << 8));
							chip.InternalState[addressIndex] = data;
						}

						if (PinState.FirstBitHigh(refreshPin))
						{
							for (int i = 0; i < addressSpace; i++) chip.InternalState[i] = chip.InternalState[i + addressSpace];
						}
					}

					uint colData = chip.InternalState[PinState.GetBitStates(addressPin)];
					chip.OutputPins[0].State = (ushort)((colData >> 0) & 0b1111);
					chip.OutputPins[1].State = (ushort)((colData >> 4) & 0b1111);
					chip.OutputPins[2].State = (ushort)((colData >> 8) & 0b1111);
					break;
				}
				case ChipType.DisplayDot:
				{
					const uint addressSpace = 256;
					uint addressPin = chip.InputPins[0].State;
					uint pixelInputPin = chip.InputPins[1].State;
					uint resetPin = chip.InputPins[2].State;
					uint writePin = chip.InputPins[3].State;
					uint refreshPin = chip.InputPins[4].State;
					uint clockPin = chip.InputPins[5].State;

					int lastIdx = chip.InternalState.Length - 1;
					bool clockHigh = PinState.FirstBitHigh(clockPin);
					bool isRisingEdge = clockHigh && chip.InternalState[lastIdx] == 0;
					chip.InternalState[lastIdx] = clockHigh ? 1u : 0u;

					if (isRisingEdge)
					{
						if (PinState.FirstBitHigh(resetPin))
						{
							for (int i = 0; i < addressSpace; i++) chip.InternalState[i + addressSpace] = 0;
						}
						else if (PinState.FirstBitHigh(writePin))
						{
							uint addressIndex = PinState.GetBitStates(addressPin) + addressSpace;
							chip.InternalState[addressIndex] = PinState.GetBitStates(pixelInputPin);
						}

						if (PinState.FirstBitHigh(refreshPin))
						{
							for (int i = 0; i < addressSpace; i++) chip.InternalState[i] = chip.InternalState[i + addressSpace];
						}
					}

					ushort pixelState = (ushort)chip.InternalState[PinState.GetBitStates(addressPin)];
					chip.OutputPins[0].State = pixelState;
					break;
				}
				case ChipType.dev_Ram_8Bit:
				{
					uint addressPin = chip.InputPins[0].State;
					uint dataPin = chip.InputPins[1].State;
					uint writeEnablePin = chip.InputPins[2].State;
					uint resetPin = chip.InputPins[3].State;
					uint clockPin = chip.InputPins[4].State;

					int lastIdx = chip.InternalState.Length - 1;
					bool clockHigh = PinState.FirstBitHigh(clockPin);
					bool isRisingEdge = clockHigh && chip.InternalState[lastIdx] == 0;
					chip.InternalState[lastIdx] = clockHigh ? 1u : 0u;

					if (isRisingEdge)
					{
						if (PinState.FirstBitHigh(resetPin))
						{
							for (int i = 0; i < 256; i++) chip.InternalState[i] = 0;
						}
						else if (PinState.FirstBitHigh(writeEnablePin))
						{
							chip.InternalState[PinState.GetBitStates(addressPin)] = PinState.GetBitStates(dataPin);
						}
					}

					chip.OutputPins[0].State = (ushort)chip.InternalState[PinState.GetBitStates(addressPin)];
					break;
				}
				case ChipType.Rom_256x16:
				{
					const int ByteMask = 0b11111111;
					uint address = PinState.GetBitStates(chip.InputPins[0].State);
					uint data = chip.InternalState[address];
					chip.OutputPins[0].State = (ushort)((data >> 8) & ByteMask);
					chip.OutputPins[1].State = (ushort)(data & ByteMask);
					break;
				}
				case ChipType.Buzzer:
				{
					int freqIndex = PinState.GetBitStates(chip.InputPins[0].State);
					int volumeIndex = PinState.GetBitStates(chip.InputPins[1].State);
					Audio.RegisterNote(freqIndex, (uint)volumeIndex);
					break;
				}
				default:
				{
					if (ChipTypeHelper.IsBusOriginType(chip.ChipType))
					{
						PinState.Set(ref chip.OutputPins[0].State, chip.InputPins[0].State);
					}
					break;
				}
			}
		}

		public void EnqueueModification(SimModifyCommand cmd) => _modificationQueue.Enqueue(cmd);

		public void ApplyModifications()
		{
			while (_modificationQueue.Count > 0)
			{
				SimModifyCommand cmd = _modificationQueue.Dequeue();
				if (cmd.Type != SimModifyCommand.ModificationType.UpdateInternalState) NeedsOrderPass = true;

				switch (cmd.Type)
				{
					case SimModifyCommand.ModificationType.AddSubChip:
					{
						RefSimChip newSubChip = BuildSimChip(cmd.ChipDesc, cmd.Library, cmd.SubChipId, cmd.SubChipInternalData);
						cmd.ModifyTarget.AddSubChip(newSubChip);
						break;
					}
					case SimModifyCommand.ModificationType.RemoveSubChip:
						cmd.ModifyTarget.RemoveSubChip(cmd.RemoveSubChipId);
						break;
					case SimModifyCommand.ModificationType.AddConnection:
						cmd.ModifyTarget.AddConnection(cmd.SourcePinAddress, cmd.TargetPinAddress);
						break;
					case SimModifyCommand.ModificationType.RemoveConnection:
						cmd.ModifyTarget.RemoveConnection(cmd.SourcePinAddress, cmd.TargetPinAddress);
						break;
					case SimModifyCommand.ModificationType.AddPin:
						cmd.ModifyTarget.AddPin(new RefSimPin(cmd.AddPinId, cmd.PinIsInput, cmd.ModifyTarget), cmd.PinIsInput);
						break;
					case SimModifyCommand.ModificationType.RemovePin:
						cmd.ModifyTarget.RemovePin(cmd.RemovePinId);
						break;
					case SimModifyCommand.ModificationType.UpdateInternalState:
						cmd.ModifyTarget.UpdateInternalState(cmd.NewInternalState);
						break;
				}
			}
		}

		public struct SimModifyCommand
		{
			public enum ModificationType
			{
				AddSubChip,
				RemoveSubChip,
				AddConnection,
				RemoveConnection,
				AddPin,
				RemovePin,
				UpdateInternalState
			}

			public ModificationType Type;
			public RefSimChip ModifyTarget;
			public ChipDescription ChipDesc;
			public CoreChipLibrary Library;
			public int SubChipId;
			public uint[] SubChipInternalData;
			public PinAddress SourcePinAddress;
			public PinAddress TargetPinAddress;
			public int AddPinId;
			public bool PinIsInput;
			public int RemovePinId;
			public int RemoveSubChipId;
			public uint[] NewInternalState;
		}
	}
}
