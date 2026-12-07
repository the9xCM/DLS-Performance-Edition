using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;

namespace DLS.Core.Persistence
{
	public static class BuiltinChipCatalogue
	{
		public static ChipDescription[] CreateAllBuiltinChipDescriptions()
		{
			return new[]
			{
				CreateInputOrOutputPin(ChipType.In_1Bit),
				CreateInputOrOutputPin(ChipType.Out_1Bit),
				CreateInputOrOutputPin(ChipType.In_4Bit),
				CreateInputOrOutputPin(ChipType.Out_4Bit),
				CreateInputOrOutputPin(ChipType.In_8Bit),
				CreateInputOrOutputPin(ChipType.Out_8Bit),
				CreateInputKeyChip(),

				CreateNand(),
				CreateTristateBuffer(),
				CreateClock(),
				CreatePulse(),

				CreateDevRam8(),
				CreateRom256x16(),

				CreateBitConversionChip(ChipType.Split_4To1Bit, PinBitCount.Bit4, PinBitCount.Bit1, 1, 4),
				CreateBitConversionChip(ChipType.Split_8To4Bit, PinBitCount.Bit8, PinBitCount.Bit4, 1, 2),
				CreateBitConversionChip(ChipType.Split_8To1Bit, PinBitCount.Bit8, PinBitCount.Bit1, 1, 8),

				CreateBitConversionChip(ChipType.Merge_1To8Bit, PinBitCount.Bit1, PinBitCount.Bit8, 8, 1),
				CreateBitConversionChip(ChipType.Merge_1To4Bit, PinBitCount.Bit1, PinBitCount.Bit4, 4, 1),
				CreateBitConversionChip(ChipType.Merge_4To8Bit, PinBitCount.Bit4, PinBitCount.Bit8, 2, 1),

				CreateDisplay7Seg(),
				CreateDisplayRGB(),
				CreateDisplayDot(),
				CreateDisplayLED(),

				CreateBus(PinBitCount.Bit1),
				CreateBusTerminus(PinBitCount.Bit1),
				CreateBus(PinBitCount.Bit4),
				CreateBusTerminus(PinBitCount.Bit4),
				CreateBus(PinBitCount.Bit8),
				CreateBusTerminus(PinBitCount.Bit8),

				CreateBuzzer()
			};
		}

		public static uint[] CreateDefaultInstanceData(ChipType type)
		{
			return type switch
			{
				ChipType.Rom_256x16 => new uint[256],
				ChipType.Key => new uint[] { 'K' },
				ChipType.Pulse => new uint[] { 50, 0, 0 },
				ChipType.DisplayLED => new uint[] { 0 },
				_ => ChipTypeHelper.IsBusType(type) ? new uint[2] : null
			};
		}

		static ChipDescription CreateNand() => CreateBuiltin(
			ChipType.Nand,
			new[] { CreatePin("IN B", 0), CreatePin("IN A", 1) },
			new[] { CreatePin("OUT", 2) });

		static ChipDescription CreateBuzzer() => CreateBuiltin(
			ChipType.Buzzer,
			new[] { CreatePin("PITCH", 1, PinBitCount.Bit8), CreatePin("VOLUME", 0, PinBitCount.Bit4) },
			null);

		static ChipDescription CreateDevRam8() => CreateBuiltin(
			ChipType.dev_Ram_8Bit,
			new[]
			{
				CreatePin("ADDRESS", 0, PinBitCount.Bit8),
				CreatePin("DATA", 1, PinBitCount.Bit8),
				CreatePin("WRITE", 2),
				CreatePin("RESET", 3),
				CreatePin("CLOCK", 4)
			},
			new[] { CreatePin("OUT", 5, PinBitCount.Bit8) });

		static ChipDescription CreateRom256x16() => CreateBuiltin(
			ChipType.Rom_256x16,
			new[] { CreatePin("ADDRESS", 0, PinBitCount.Bit8) },
			new[] { CreatePin("OUT B", 1, PinBitCount.Bit8), CreatePin("OUT A", 2, PinBitCount.Bit8) });

		static ChipDescription CreateInputKeyChip() => CreateBuiltin(
			ChipType.Key,
			null,
			new[] { CreatePin("OUT", 0) },
			null,
			NameDisplayLocation.Hidden);

		static ChipDescription CreateTristateBuffer() => CreateBuiltin(
			ChipType.TriStateBuffer,
			new[] { CreatePin("IN", 0), CreatePin("ENABLE", 1) },
			new[] { CreatePin("OUT", 2) });

		static ChipDescription CreateClock() => CreateBuiltin(
			ChipType.Clock,
			null,
			new[] { CreatePin("CLK", 0) });

		static ChipDescription CreatePulse() => CreateBuiltin(
			ChipType.Pulse,
			new[] { CreatePin("IN", 0) },
			new[] { CreatePin("PULSE", 1) });

		static ChipDescription CreateBitConversionChip(ChipType chipType, PinBitCount bitCountIn, PinBitCount bitCountOut, int numIn, int numOut)
		{
			PinDescription[] inputPins = new PinDescription[numIn];
			PinDescription[] outputPins = new PinDescription[numOut];

			for (int i = 0; i < numIn; i++)
				inputPins[i] = CreatePin(GetPinName(i, numIn, true), i, bitCountIn);

			for (int i = 0; i < numOut; i++)
				outputPins[i] = CreatePin(GetPinName(i, numOut, false), numIn + i, bitCountOut);

			return CreateBuiltin(chipType, inputPins, outputPins);
		}

		static string GetPinName(int pinIndex, int pinCount, bool isInput)
		{
			string letter = " " + (char)('A' + pinCount - pinIndex - 1);
			if (pinCount == 1) letter = "";
			return (isInput ? "IN" : "OUT") + letter;
		}

		static ChipDescription CreateDisplay7Seg()
		{
			PinDescription[] inputPins =
			{
				CreatePin("A", 0), CreatePin("B", 1), CreatePin("C", 2), CreatePin("D", 3),
				CreatePin("E", 4), CreatePin("F", 5), CreatePin("G", 6), CreatePin("COL", 7)
			};
			DisplayDescription[] displays = { new DisplayDescription(-1, DlsVector2.Zero, 1f) };
			return CreateBuiltin(ChipType.SevenSegmentDisplay, inputPins, null, displays, NameDisplayLocation.Hidden);
		}

		static ChipDescription CreateDisplayRGB()
		{
			PinDescription[] inputPins =
			{
				CreatePin("ADDRESS", 0, PinBitCount.Bit8),
				CreatePin("RED", 1, PinBitCount.Bit4),
				CreatePin("GREEN", 2, PinBitCount.Bit4),
				CreatePin("BLUE", 3, PinBitCount.Bit4),
				CreatePin("RESET", 4),
				CreatePin("WRITE", 5),
				CreatePin("REFRESH", 6),
				CreatePin("CLOCK", 7)
			};
			PinDescription[] outputPins =
			{
				CreatePin("R OUT", 8, PinBitCount.Bit4),
				CreatePin("G OUT", 9, PinBitCount.Bit4),
				CreatePin("B OUT", 10, PinBitCount.Bit4)
			};
			DisplayDescription[] displays = { new DisplayDescription(-1, DlsVector2.Zero, 1f) };
			return CreateBuiltin(ChipType.DisplayRGB, inputPins, outputPins, displays, NameDisplayLocation.Hidden);
		}

		static ChipDescription CreateDisplayDot()
		{
			PinDescription[] inputPins =
			{
				CreatePin("ADDRESS", 0, PinBitCount.Bit8),
				CreatePin("PIXEL IN", 1),
				CreatePin("RESET", 2),
				CreatePin("WRITE", 3),
				CreatePin("REFRESH", 4),
				CreatePin("CLOCK", 5)
			};
			PinDescription[] outputPins = { CreatePin("PIXEL OUT", 6) };
			DisplayDescription[] displays = { new DisplayDescription(-1, DlsVector2.Zero, 1f) };
			return CreateBuiltin(ChipType.DisplayDot, inputPins, outputPins, displays, NameDisplayLocation.Hidden);
		}

		static ChipDescription CreateDisplayLED()
		{
			PinDescription[] inputPins = { CreatePin("IN", 0) };
			DisplayDescription[] displays = { new DisplayDescription(-1, DlsVector2.Zero, 1f) };
			return CreateBuiltin(ChipType.DisplayLED, inputPins, null, displays, NameDisplayLocation.Hidden);
		}

		public static ChipDescription CreateInputOrOutputPin(ChipType type)
		{
			(bool isInput, bool _, PinBitCount numBits) = ChipTypeHelper.IsInputOrOutputPin(type);
			string name = isInput ? "IN" : "OUT";
			PinDescription[] pin = { CreatePin(name, 0, numBits) };
			return CreateBuiltin(type, isInput ? pin : null, isInput ? null : pin);
		}

		static ChipDescription CreateBus(PinBitCount bitCount)
		{
			ChipType type = bitCount switch
			{
				PinBitCount.Bit1 => ChipType.Bus_1Bit,
				PinBitCount.Bit4 => ChipType.Bus_4Bit,
				PinBitCount.Bit8 => ChipType.Bus_8Bit,
				_ => throw new Exception("Bus bit count not implemented")
			};
			string name = ChipTypeHelper.GetName(type);
			return CreateBuiltin(
				type,
				new[] { CreatePin(name + " (Hidden)", 0, bitCount) },
				new[] { CreatePin(name, 1, bitCount) },
				null,
				NameDisplayLocation.Hidden);
		}

		static ChipDescription CreateBusTerminus(PinBitCount bitCount)
		{
			ChipType type = bitCount switch
			{
				PinBitCount.Bit1 => ChipType.BusTerminus_1Bit,
				PinBitCount.Bit4 => ChipType.BusTerminus_4Bit,
				PinBitCount.Bit8 => ChipType.BusTerminus_8Bit,
				_ => throw new Exception("Bus bit count not implemented")
			};
			ChipType originType = bitCount switch
			{
				PinBitCount.Bit1 => ChipType.Bus_1Bit,
				PinBitCount.Bit4 => ChipType.Bus_4Bit,
				PinBitCount.Bit8 => ChipType.Bus_8Bit,
				_ => throw new Exception("Bus bit count not implemented")
			};
			string originName = ChipTypeHelper.GetName(originType);
			return CreateBuiltin(
				type,
				new[] { CreatePin(originName, 0, bitCount) },
				null,
				null,
				NameDisplayLocation.Hidden);
		}

		static ChipDescription CreateBuiltin(
			ChipType type,
			PinDescription[] inputs,
			PinDescription[] outputs,
			DisplayDescription[] displays = null,
			NameDisplayLocation nameLoc = NameDisplayLocation.Centre)
		{
			string name = ChipTypeHelper.GetName(type);
			return new ChipDescription
			{
				Name = name,
				NameLocation = nameLoc,
				Colour = DlsColor.Clear,
				Size = DlsVector2.Zero,
				InputPins = inputs ?? Array.Empty<PinDescription>(),
				OutputPins = outputs ?? Array.Empty<PinDescription>(),
				SubChips = Array.Empty<SubChipDescription>(),
				Wires = Array.Empty<WireDescription>(),
				Displays = displays,
				ChipType = type
			};
		}

		static PinDescription CreatePin(string name, int id, PinBitCount bitCount = PinBitCount.Bit1) =>
			new PinDescription(name, id, DlsVector2.Zero, bitCount, PinColour.Red, PinValueDisplayMode.Off);
	}

	public static class BuiltinCollectionCatalogue
	{
		public static StarredItem[] GetDefaultStarredList() => new StarredItem[]
		{
			new StarredItem("IN/OUT", true),
			new StarredItem(ChipTypeHelper.GetName(ChipType.Nand), false)
		};

		public static ChipCollection[] CreateDefaultChipCollections() => new[]
		{
			CreateCollection("BASIC", ChipType.Nand, ChipType.Clock, ChipType.Pulse, ChipType.Key, ChipType.TriStateBuffer),
			CreateCollection("IN/OUT", ChipType.In_1Bit, ChipType.In_4Bit, ChipType.In_8Bit, ChipType.Out_1Bit, ChipType.Out_4Bit, ChipType.Out_8Bit),
			CreateCollection("MERGE/SPLIT", ChipType.Merge_1To4Bit, ChipType.Merge_1To8Bit, ChipType.Merge_4To8Bit, ChipType.Split_4To1Bit, ChipType.Split_8To4Bit, ChipType.Split_8To1Bit),
			CreateCollection("BUS", ChipType.Bus_1Bit, ChipType.Bus_4Bit, ChipType.Bus_8Bit),
			CreateCollection("DISPLAY", ChipType.SevenSegmentDisplay, ChipType.DisplayDot, ChipType.DisplayRGB, ChipType.DisplayLED),
			CreateCollection("MEMORY", ChipType.Rom_256x16)
		};

		static ChipCollection CreateCollection(string name, params ChipType[] chipTypes)
			=> new ChipCollection(name, chipTypes.Select(t => ChipTypeHelper.GetName(t)).ToArray());
	}
}
