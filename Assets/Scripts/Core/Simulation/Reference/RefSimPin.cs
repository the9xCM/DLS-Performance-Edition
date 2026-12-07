using System;
using DLS.Core.Platform;

namespace DLS.Core.Simulation.Reference
{
	public sealed class RefSimPin
	{
		public readonly int ID;
		public readonly RefSimChip parentChip;
		public readonly bool isInput;
		public uint State;

		public RefSimPin[] ConnectedTargetPins = Array.Empty<RefSimPin>();

		public int lastUpdatedFrameIndex;
		public int latestSourceID;
		public int latestSourceParentChipID;

		public int numInputConnections;
		public int numInputsReceivedThisFrame;

		public RefSimPin(int id, bool isInput, RefSimChip parentChip)
		{
			this.parentChip = parentChip;
			this.isInput = isInput;
			ID = id;
			latestSourceID = -1;
			latestSourceParentChipID = -1;
			PinState.SetAllDisconnected(ref State);
		}

		public bool FirstBitHigh => PinState.FirstBitHigh(State);

		public void PropagateSignal(int simulationFrame, ref Pcg32State pcg)
		{
			int length = ConnectedTargetPins.Length;
			for (int i = 0; i < length; i++)
			{
				ConnectedTargetPins[i].ReceiveInput(this, simulationFrame, ref pcg);
			}
		}

		void ReceiveInput(RefSimPin source, int simulationFrame, ref Pcg32State pcg)
		{
			if (lastUpdatedFrameIndex != simulationFrame)
			{
				lastUpdatedFrameIndex = simulationFrame;
				numInputsReceivedThisFrame = 0;
			}

			bool set;

			if (numInputsReceivedThisFrame > 0)
			{
				uint OR = source.State | State;
				uint AND = source.State & State;
				ushort bitsNew = (ushort)(pcg.NextBool() ? OR : AND);

				ushort mask = (ushort)(OR >> 16);
				bitsNew = (ushort)((bitsNew & ~mask) | ((ushort)OR & mask));

				ushort tristateNew = (ushort)(AND >> 16);
				uint stateNew = (uint)(bitsNew | (tristateNew << 16));
				set = stateNew != State;
				State = stateNew;
			}
			else
			{
				State = source.State;
				set = true;
			}

			if (set)
			{
				latestSourceID = source.ID;
				latestSourceParentChipID = source.parentChip.ID;
			}

			numInputsReceivedThisFrame++;

			if (isInput && numInputsReceivedThisFrame == numInputConnections)
			{
				parentChip.numInputsReady++;
			}
		}
	}
}
