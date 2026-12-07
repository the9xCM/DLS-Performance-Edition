using System;
using DLS.Core.Simulation.IR;

namespace DLS.Core.Simulation.Backends
{
	internal sealed partial class CompactIrManagedInstance
	{
		void Evaluate(IrChip chip)
		{
			State.GateEvaluations++;
			IrGateHot gate = ir.Gates[chip.Gate];
			int input = gate.In0;
			int output = gate.Out0;
			switch ((IrOpKind)gate.Op)
			{
				case IrOpKind.Nop:
					break;
				case IrOpKind.Nand:
					slots[output] = 1u ^ ((slots[input] & slots[input + 1]) & 1u);
					break;
				case IrOpKind.Clock:
					int period = State.StepsPerClockTransition;
					bool high = State.ForcedClockState >= 0
						? State.ForcedClockState == 1
						: period != 0 && ((SimulationFrame / period) & 1) == 0;
					slots[output] = high ? PinState.LogicHigh : PinState.LogicLow;
					break;
				case IrOpKind.Pulse:
					slots[output] = EvaluatePulse(slots[input], Memory(chip));
					break;
				case IrOpKind.TriStateBuffer:
					slots[output] = PinState.FirstBitHigh(slots[input + 1]) ? slots[input] : PinState.AllDisconnectedState;
					break;
				case IrOpKind.Key:
					char key = (char)Memory(chip)[0];
					bool held = key is >= 'A' and <= 'Z' or >= '0' and <= '9' && Keyboard.IsKeyHeld(key);
					slots[output] = held ? PinState.LogicHigh : PinState.LogicLow;
					break;
				case IrOpKind.Split4To1:
					SplitBits(slots[input], output, 4);
					break;
				case IrOpKind.Split8To1:
					SplitBits(slots[input], output, 8);
					break;
				case IrOpKind.Split8To4:
					uint nibble = 0;
					PinState.Set4BitFrom8BitSource(ref nibble, slots[input], false);
					slots[output] = nibble;
					PinState.Set4BitFrom8BitSource(ref nibble, slots[input], true);
					slots[output + 1] = nibble;
					break;
				case IrOpKind.Merge1To4:
				case IrOpKind.Merge1To8:
					int width = (IrOpKind)gate.Op == IrOpKind.Merge1To4 ? 4 : 8;
					uint merged = 0;
					for (int i = 0; i < width; i++)
						merged |= (slots[input + i] & PinState.SingleBitMask) << (width - i - 1);
					slots[output] = merged;
					break;
				case IrOpKind.Merge4To8:
					uint result = 0;
					PinState.Set8BitFrom4BitSources(ref result, slots[input + 1], slots[input]);
					slots[output] = result;
					break;
				case IrOpKind.Buzzer:
					Audio.RegisterNote(PinState.GetBitStates(slots[input]), PinState.GetBitStates(slots[input + 1]));
					break;
				case IrOpKind.BusCopy:
					slots[output] = slots[input];
					break;
				case IrOpKind.Ram8:
					slots[output] = EvaluateRam(input, Memory(chip));
					break;
				case IrOpKind.Rom256x16:
					uint word = Memory(chip)[PinState.GetBitStates(slots[input])];
					slots[output] = (word >> 8) & 0xff;
					slots[output + 1] = word & 0xff;
					break;
				case IrOpKind.DisplayRgb:
					uint rgb = EvaluateDisplay(input, Memory(chip), rgb: true);
					slots[output] = rgb & 15;
					slots[output + 1] = (rgb >> 4) & 15;
					slots[output + 2] = (rgb >> 8) & 15;
					break;
				case IrOpKind.DisplayDot:
					slots[output] = (ushort)EvaluateDisplay(input, Memory(chip), rgb: false);
					break;
				default:
					throw new InvalidOperationException($"Unsupported baseline IR opcode {gate.Op}.");
			}
		}

		Span<uint> Memory(IrChip chip) => memory.AsSpan(chip.MemoryStart, chip.MemoryLength);

		void SplitBits(uint packed, int output, int width)
		{
			for (int i = 0; i < width; i++)
				slots[output + i] = (packed >> (width - i - 1)) & PinState.SingleBitMask;
		}

		static uint EvaluatePulse(uint input, Span<uint> data)
		{
			bool high = PinState.FirstBitHigh(input);
			if (data[1] == 0 && high && data[2] == 0) data[1] = data[0];
			uint output;
			if (data[1] > 0)
			{
				data[1]--;
				output = PinState.LogicHigh;
			}
			else output = PinState.GetTristateFlags(input) != 0 ? PinState.AllDisconnectedState : PinState.LogicLow;
			data[2] = high ? 1u : 0u;
			return output;
		}

		uint EvaluateRam(int input, Span<uint> data)
		{
			int address = PinState.GetBitStates(slots[input]);
			if (RisingEdge(slots[input + 4], ref data[256]))
			{
				if (PinState.FirstBitHigh(slots[input + 3])) data.Slice(0, 256).Clear();
				else if (PinState.FirstBitHigh(slots[input + 2])) data[address] = PinState.GetBitStates(slots[input + 1]);
			}
			return (ushort)data[address];
		}

		uint EvaluateDisplay(int input, Span<uint> data, bool rgb)
		{
			int address = PinState.GetBitStates(slots[input]);
			int reset = input + (rgb ? 4 : 2);
			if (RisingEdge(slots[reset + 3], ref data[512]))
			{
				if (PinState.FirstBitHigh(slots[reset])) data.Slice(256, 256).Clear();
				else if (PinState.FirstBitHigh(slots[reset + 1]))
				{
					uint pixel = PinState.GetBitStates(slots[input + 1]);
					if (rgb)
					{
						pixel |= (uint)PinState.GetBitStates(slots[input + 2]) << 4;
						pixel |= (uint)PinState.GetBitStates(slots[input + 3]) << 8;
					}
					data[256 + address] = pixel;
				}
				if (PinState.FirstBitHigh(slots[reset + 2])) data.Slice(256, 256).CopyTo(data.Slice(0, 256));
			}
			return data[address];
		}

		static bool RisingEdge(uint clock, ref uint previous)
		{
			bool high = PinState.FirstBitHigh(clock);
			bool edge = high && previous == 0;
			previous = high ? 1u : 0u;
			return edge;
		}
	}
}
