using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DLS.Core.Simulation.IR
{
	/// <summary>Owns the original allocation behind a 64-byte aligned slot payload.</summary>
	internal sealed unsafe class AlignedIrSlots : SafeHandleZeroOrMinusOneIsInvalid
	{
		const int Alignment = 64;
		readonly uint* slots;
		readonly int length;
		internal long AllocatedBytes { get; }
		internal bool IsAligned => ((ulong)slots & (Alignment - 1)) == 0;


		internal AlignedIrSlots(uint[] initial) : base(true)
		{
			length = initial.Length;
			if (length == 0) return;
			AllocatedBytes = checked((long)length * sizeof(uint) + Alignment - 1);
			SetHandle(Marshal.AllocHGlobal(new IntPtr(AllocatedBytes)));
			byte* start = (byte*)handle.ToPointer();
			int padding = (Alignment - (int)((ulong)start & (Alignment - 1))) & (Alignment - 1);
			slots = (uint*)(start + padding);
			initial.AsSpan().CopyTo(new Span<uint>(slots, length));
		}

		internal uint this[int index]
		{
			get
			{
				CheckIndex(index);
				uint value = slots[index];
				GC.KeepAlive(this);
				return value;
			}
			set
			{
				CheckIndex(index);
				slots[index] = value;
				GC.KeepAlive(this);
			}
		}

		void CheckIndex(int index)
		{
			if (IsClosed) throw new ObjectDisposedException(nameof(AlignedIrSlots));
			if ((uint)index >= (uint)length) throw new IndexOutOfRangeException();
		}

		protected override bool ReleaseHandle()
		{
			Marshal.FreeHGlobal(handle);
			return true;
		}
	}
}
