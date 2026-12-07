namespace DLS.Core.Simulation.IR
{
	/// <summary>Tracks pure builtin evaluations. Every wire arrival still runs.</summary>
	internal sealed class IrGateActivity
	{
		readonly bool[] canSkip;
		readonly ulong[] dirty;
		readonly ulong[] summary;

		internal IrGateActivity(CircuitIr program)
		{
			canSkip = new bool[program.Chips.Length];
			dirty = new ulong[WordCount(canSkip.Length)];
			summary = new ulong[WordCount(dirty.Length)];
			for (int chip = 0; chip < canSkip.Length; chip++)
			{
				int gate = program.Chips[chip].Gate;
				if (gate >= 0 && IsPure((IrOpKind)program.Gates[gate].Op))
				{
					canSkip[chip] = true;
					Mark(chip);
				}
			}
		}

		internal long PayloadBytes => canSkip.LongLength + (dirty.LongLength + summary.LongLength) * sizeof(ulong);
		internal bool[] PureGates => canSkip;
		internal ulong[] DirtyWords => dirty;
		internal ulong[] SummaryWords => summary;

		internal void Mark(int chip)
		{
			if (!canSkip[chip]) return;
			int word = chip >> 6;
			dirty[word] |= 1UL << (chip & 63);
			summary[word >> 6] |= 1UL << (word & 63);
		}

		internal bool Take(int chip)
		{
			if (!canSkip[chip]) return true;
			int word = chip >> 6;
			int parent = word >> 6;
			ulong member = 1UL << (word & 63);
			if ((summary[parent] & member) == 0) return false;
			ulong bits = dirty[word];
			ulong gateBit = 1UL << (chip & 63);
			if ((bits & gateBit) == 0) return false;
			bits &= ~gateBit;
			dirty[word] = bits;
			if (bits == 0) summary[parent] &= ~member;
			return true;
		}

		static int WordCount(int bits) => (bits >> 6) + ((bits & 63) == 0 ? 0 : 1);

		static bool IsPure(IrOpKind operation) => operation is IrOpKind.Nand or IrOpKind.TriStateBuffer
			or IrOpKind.Split4To1 or IrOpKind.Split8To4 or IrOpKind.Split8To1
			or IrOpKind.Merge1To4 or IrOpKind.Merge1To8 or IrOpKind.Merge4To8 or IrOpKind.BusCopy;
	}
}
