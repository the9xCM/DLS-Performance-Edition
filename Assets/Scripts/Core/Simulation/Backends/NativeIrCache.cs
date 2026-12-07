using System;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using DLS.Core.Simulation.IR;

namespace DLS.Core.Simulation.Backends
{
	internal sealed partial class CompactIrManagedInstance
	{
		const int CacheFormat = 1;
		const int HashSize = 32;
		const int CacheHeaderSize = sizeof(int) + 2 * HashSize;
		const long CacheSizeLimit = 64L * 1024 * 1024;
		long ArtifactBytes => ir.Pins.LongLength * 16 + (ir.Chips.LongLength + ir.ArrivalTargets.LongLength) * 4;

		string CacheEntryPath()
		{
			if (string.IsNullOrWhiteSpace(cacheDirectory) || ArtifactBytes > CacheSizeLimit) return null;

			using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			var buffer = new byte[4096];
			int used = 0;
			Add(CacheFormat);
			Add(IrNativeAbi.Revision);
			Add(2); // Scalar companion ABI and artifact kind.
			Add(ir.Chips.Length);
			Add(ir.Pins.Length);
			Add(ir.Gates.Length);
			Add(ir.InitialChildren.Length);
			Add(ir.ArrivalTargets.Length);
			foreach (IrChip chip in ir.Chips)
			{
				Add(chip.Id);
				Add((int)chip.Type);
				Add(chip.InputStart);
				Add(chip.InputCount);
				Add(chip.OutputStart);
				Add(chip.OutputCount);
				Add(chip.ChildStart);
				Add(chip.ChildCount);
				Add(chip.Gate);
				Add(chip.MemoryLength);
			}
			for (int i = 0; i < ir.Pins.Length; i++)
			{
				IrPin pin = ir.Pins[i];
				Add(pin.Id);
				Add(pin.Owner);
				Add(pin.Input);
				Add(pin.SourceCount);
				Add(ir.SlotMeta[i].ConsCount);
			}
			foreach (int child in ir.InitialChildren) Add(child);
			foreach (int target in ir.ArrivalTargets) Add(target);
			foreach (IrGateHot gate in ir.Gates) Add(gate.Op);
			hash.AppendData(buffer, 0, used);
			string key = BitConverter.ToString(hash.GetHashAndReset()).Replace("-", "");
			return Path.Combine(cacheDirectory, "dls-scalar-ir-v1", key + ".bin");

			void Add(int value)
			{
				if (used == buffer.Length)
				{
					hash.AppendData(buffer);
					used = 0;
				}
				BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(used, sizeof(int)), value);
				used += sizeof(int);
			}
		}

		bool TryReadNativeArtifact(string entry)
		{
			try
			{
				using var file = new FileStream(entry, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
				if (file.Length != CacheHeaderSize + ArtifactBytes) return false;
				Span<byte> header = stackalloc byte[CacheHeaderSize];
				if (!ReadFully(file, header) || BinaryPrimitives.ReadInt32LittleEndian(header) != CacheFormat
					|| !header.Slice(4, HashSize).SequenceEqual(ContentKey(entry))) return false;

				var pins = new NativePin[ir.Pins.Length];
				var gates = new int[ir.Chips.Length];
				var sources = new int[ir.ArrivalTargets.Length];
				if (!ReadFully(file, MemoryMarshal.AsBytes(pins.AsSpan()))
					|| !ReadFully(file, MemoryMarshal.AsBytes(gates.AsSpan()))
					|| !ReadFully(file, MemoryMarshal.AsBytes(sources.AsSpan()))
					|| !header.Slice(4 + HashSize, HashSize).SequenceEqual(ArtifactHash(pins, gates, sources)))
					return false;

				// Validate semantic binding before the arrays can reach native code.
				for (int i = 0; i < pins.Length; i++)
				{
					NativePin expected = BuildNativePin(ir.Pins[i]);
					NativePin actual = pins[i];
					if (actual.Id != expected.Id || actual.ParentId != expected.ParentId ||
						actual.Owner != expected.Owner || actual.ReadyAfter != expected.ReadyAfter) return false;
					IrSlotMeta span = ir.SlotMeta[i];
					for (int j = span.ConsStart; j < span.ConsStart + span.ConsCount; j++)
						if (sources[j] != i) return false;
				}
				for (int i = 0; i < gates.Length; i++)
					if (gates[i] != ir.Chips[i].Gate) return false;

				nativePins = pins;
				nativeGateByChip = gates;
				nativeRouteSources = sources;
				return true;
			}
			catch (IOException) { return false; }
			catch (UnauthorizedAccessException) { return false; }
		}

		void WriteNativeArtifact(string entry)
		{
			string temporary = entry + "." + Guid.NewGuid().ToString("N") + ".tmp";
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(entry));
				using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
				{
					Span<byte> format = stackalloc byte[sizeof(int)];
					BinaryPrimitives.WriteInt32LittleEndian(format, CacheFormat);
					file.Write(format);
					file.Write(ContentKey(entry));
					file.Write(ArtifactHash(nativePins, nativeGateByChip, nativeRouteSources));
					file.Write(MemoryMarshal.AsBytes(nativePins.AsSpan()));
					file.Write(MemoryMarshal.AsBytes(nativeGateByChip.AsSpan()));
					file.Write(MemoryMarshal.AsBytes(nativeRouteSources.AsSpan()));
					file.Flush(flushToDisk: true);
				}
				try { File.Move(temporary, entry); }
				catch (IOException) when (File.Exists(entry)) { File.Replace(temporary, entry, null); }
			}
			catch (IOException) { }
			catch (UnauthorizedAccessException) { }
			finally
			{
				try { File.Delete(temporary); }
				catch (IOException) { }
				catch (UnauthorizedAccessException) { }
			}
		}

		static byte[] ContentKey(string entry)
		{
			string hex = Path.GetFileNameWithoutExtension(entry);
			var key = new byte[HashSize];
			for (int i = 0; i < key.Length; i++) key[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
			return key;
		}

		static byte[] ArtifactHash(NativePin[] pins, int[] gates, int[] sources)
		{
			using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			hash.AppendData(MemoryMarshal.AsBytes(pins.AsSpan()));
			hash.AppendData(MemoryMarshal.AsBytes(gates.AsSpan()));
			hash.AppendData(MemoryMarshal.AsBytes(sources.AsSpan()));
			return hash.GetHashAndReset();
		}

		static bool ReadFully(Stream file, Span<byte> destination)
		{
			while (!destination.IsEmpty)
			{
				int count = file.Read(destination);
				if (count == 0) return false;
				destination = destination.Slice(count);
			}
			return true;
		}
	}
}
