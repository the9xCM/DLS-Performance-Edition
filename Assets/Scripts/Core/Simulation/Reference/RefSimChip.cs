using System;
using System.Linq;
using DLS.Core.Platform;
using DLS.Description;

namespace DLS.Core.Simulation.Reference
{
	public sealed class RefSimChip
	{
		public readonly ChipType ChipType;
		public readonly int ID;
		public readonly uint[] InternalState = Array.Empty<uint>();
		public readonly bool IsBuiltin;
		public RefSimPin[] InputPins = Array.Empty<RefSimPin>();
		public RefSimPin[] OutputPins = Array.Empty<RefSimPin>();
		public RefSimChip[] SubChips = Array.Empty<RefSimChip>();
		public RefSimChip[] OriginalSubChipsOrder = Array.Empty<RefSimChip>();

		public int numConnectedInputs;
		public int numInputsReady;

		public RefSimChip()
		{
			ID = -1;
		}

		public RefSimChip(ChipDescription desc, int id, uint[] internalState, RefSimChip[] subChips, IRandomSource rng)
		{
			SubChips = subChips;
			OriginalSubChipsOrder = subChips.Length == 0 ? Array.Empty<RefSimChip>() : (RefSimChip[])subChips.Clone();
			ID = id;
			ChipType = desc.ChipType;
			IsBuiltin = ChipType != ChipType.Custom;

			if (desc.InputPins != null && desc.InputPins.Length > 0)
			{
				InputPins = new RefSimPin[desc.InputPins.Length];
				for (int i = 0; i < InputPins.Length; i++)
				{
					InputPins[i] = new RefSimPin(desc.InputPins[i].ID, true, this);
				}
			}

			if (desc.OutputPins != null && desc.OutputPins.Length > 0)
			{
				OutputPins = new RefSimPin[desc.OutputPins.Length];
				for (int i = 0; i < OutputPins.Length; i++)
				{
					OutputPins[i] = new RefSimPin(desc.OutputPins[i].ID, false, this);
				}
			}

			const int addressSize8Bit = 256;

			if (ChipType is ChipType.DisplayRGB || ChipType is ChipType.DisplayDot)
			{
				InternalState = new uint[addressSize8Bit * 2 + 1];
			}
			else if (ChipType is ChipType.dev_Ram_8Bit)
			{
				InternalState = new uint[addressSize8Bit + 1];
				Span<byte> randomBytes = stackalloc byte[4];
				for (int i = 0; i < InternalState.Length - 1; i++)
				{
					rng.NextBytes(randomBytes);
					InternalState[i] = BitConverter.ToUInt32(randomBytes);
				}
			}
			else if (internalState is { Length: > 0 })
			{
				InternalState = new uint[internalState.Length];
				UpdateInternalState(internalState);
			}
		}

		public void UpdateInternalState(uint[] source) => Array.Copy(source, InternalState, InternalState.Length);

		public void Sim_PropagateInputs(int simulationFrame, ref Pcg32State pcg)
		{
			for (int i = 0; i < InputPins.Length; i++)
			{
				InputPins[i].PropagateSignal(simulationFrame, ref pcg);
			}
		}

		public void Sim_PropagateOutputs(int simulationFrame, ref Pcg32State pcg)
		{
			for (int i = 0; i < OutputPins.Length; i++)
			{
				OutputPins[i].PropagateSignal(simulationFrame, ref pcg);
			}
			numInputsReady = 0;
		}

		public bool Sim_IsReady() => numInputsReady == numConnectedInputs;

		public (bool success, RefSimChip chip) TryGetSubChipFromID(int id)
		{
			foreach (RefSimChip s in SubChips)
			{
				if (s?.ID == id) return (true, s);
			}
			return (false, null);
		}

		public RefSimChip GetSubChipFromID(int id)
		{
			(bool success, RefSimChip chip) = TryGetSubChipFromID(id);
			if (success) return chip;
			throw new Exception("Failed to find subchip with id " + id);
		}

		public (RefSimPin pin, RefSimChip chip) GetSimPinFromAddressWithChip(PinAddress address)
		{
			foreach (RefSimChip s in SubChips)
			{
				if (s.ID == address.PinOwnerID)
				{
					foreach (RefSimPin pin in s.InputPins)
						if (pin.ID == address.PinID) return (pin, s);
					foreach (RefSimPin pin in s.OutputPins)
						if (pin.ID == address.PinID) return (pin, s);
				}
			}

			foreach (RefSimPin pin in InputPins)
				if (pin.ID == address.PinOwnerID) return (pin, null);
			foreach (RefSimPin pin in OutputPins)
				if (pin.ID == address.PinOwnerID) return (pin, null);

			throw new Exception("Failed to find pin with address: " + address.PinID + ", " + address.PinOwnerID);
		}

		public RefSimPin GetSimPinFromAddress(PinAddress address)
		{
			foreach (RefSimChip s in SubChips)
			{
				if (s.ID == address.PinOwnerID)
				{
					foreach (RefSimPin pin in s.InputPins)
						if (pin.ID == address.PinID) return pin;
					foreach (RefSimPin pin in s.OutputPins)
						if (pin.ID == address.PinID) return pin;
				}
			}

			foreach (RefSimPin pin in InputPins)
				if (pin.ID == address.PinOwnerID) return pin;
			foreach (RefSimPin pin in OutputPins)
				if (pin.ID == address.PinOwnerID) return pin;

			throw new Exception("Failed to find pin with address: " + address.PinID + ", " + address.PinOwnerID);
		}

		public void RemoveSubChip(int id)
		{
			SubChips = SubChips.Where(s => s.ID != id).ToArray();
			OriginalSubChipsOrder = OriginalSubChipsOrder.Where(s => s.ID != id).ToArray();
		}

		public void AddPin(RefSimPin pin, bool isInput)
		{
			if (isInput)
			{
				Array.Resize(ref InputPins, InputPins.Length + 1);
				InputPins[InputPins.Length - 1] = pin;
			}
			else
			{
				Array.Resize(ref OutputPins, OutputPins.Length + 1);
				OutputPins[OutputPins.Length - 1] = pin;
			}
		}

		public void RemovePin(int removePinID)
		{
			InputPins = InputPins.Where(p => p.ID != removePinID).ToArray();
			OutputPins = OutputPins.Where(p => p.ID != removePinID).ToArray();
		}

		public void AddSubChip(RefSimChip subChip)
		{
			Array.Resize(ref SubChips, SubChips.Length + 1);
			SubChips[SubChips.Length - 1] = subChip;
			Array.Resize(ref OriginalSubChipsOrder, OriginalSubChipsOrder.Length + 1);
			OriginalSubChipsOrder[OriginalSubChipsOrder.Length - 1] = subChip;
		}

		public void AddConnection(PinAddress sourcePinAddress, PinAddress targetPinAddress)
		{
			try
			{
				RefSimPin sourcePin = GetSimPinFromAddress(sourcePinAddress);
				(RefSimPin targetPin, RefSimChip targetChip) = GetSimPinFromAddressWithChip(targetPinAddress);

				Array.Resize(ref sourcePin.ConnectedTargetPins, sourcePin.ConnectedTargetPins.Length + 1);
				sourcePin.ConnectedTargetPins[sourcePin.ConnectedTargetPins.Length - 1] = targetPin;
				targetPin.numInputConnections++;
				if (targetPin.numInputConnections == 1 && targetChip != null) targetChip.numConnectedInputs++;
			}
			catch (Exception)
			{
				// Ignored per stock DLS 2.1.6 behavior for stale removed subchip pins
			}
		}

		public void RemoveConnection(PinAddress sourcePinAddress, PinAddress targetPinAddress)
		{
			RefSimPin sourcePin = GetSimPinFromAddress(sourcePinAddress);
			(RefSimPin removeTargetPin, RefSimChip targetChip) = GetSimPinFromAddressWithChip(targetPinAddress);

			for (int i = 0; i < sourcePin.ConnectedTargetPins.Length; i++)
			{
				if (sourcePin.ConnectedTargetPins[i] == removeTargetPin)
				{
					RefSimPin[] newArray = new RefSimPin[sourcePin.ConnectedTargetPins.Length - 1];
					Array.Copy(sourcePin.ConnectedTargetPins, 0, newArray, 0, i);
					Array.Copy(sourcePin.ConnectedTargetPins, i + 1, newArray, i, sourcePin.ConnectedTargetPins.Length - i - 1);
					sourcePin.ConnectedTargetPins = newArray;

					removeTargetPin.numInputConnections -= 1;
					if (removeTargetPin.numInputConnections == 0)
					{
						PinState.SetAllDisconnected(ref removeTargetPin.State);
						removeTargetPin.latestSourceID = -1;
						removeTargetPin.latestSourceParentChipID = -1;
						if (targetChip != null) removeTargetPin.parentChip.numConnectedInputs--;
					}

					break;
				}
			}
		}
	}
}
