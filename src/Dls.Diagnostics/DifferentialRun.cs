using System;
using DLS.Core.Persistence;
using DLS.Core.Simulation;
using DLS.Description;

namespace Dls.Diagnostics;

public static class DifferentialRun
{
	public static int CompareWithStock(ChipDescription chip, CoreChipLibrary library,
		ISimulationBackend backend, int seed, int steps, int clockPeriod)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(steps);
		using var expected = new StockOracle(chip, library, seed, clockPeriod);
		using var actual = backend.CreateInstance(chip, library, new SimulationOptions
		{
			Seed = seed, StepsPerClockTransition = clockPeriod, EnableIdleSkipping = false
		});
		var stimulus = new Random(seed ^ 0x2A818FB7);

		AssertMatch(chip.Name, expected.CaptureSnapshot(), actual.CaptureSnapshot());
		for (int frame = 0; frame < steps; frame++)
		{
			for (int pin = 0; pin < chip.InputPins.Length; pin++)
			{
				int limit = 1 << (int)chip.InputPins[pin].BitCount;
				uint state = (uint)stimulus.Next(limit);
				if ((frame + pin) % 13 == 0) state = PinState.AllDisconnectedState;
				else if ((frame + pin) % 11 == 0) state |= (uint)stimulus.Next(limit) << 16;
				expected.SetInput(pin, state);
				actual.SetRootInput(pin, state);
			}
			ulong mask = (frame % 7 <= 2 ? 1UL << 10 : 0) | (frame % 11 <= 3 ? 1UL << 26 : 0);
			expected.SetKeyboard(mask);
			actual.Keyboard.SetKeyMask(mask);
			expected.Step();
			actual.Step();
			AssertMatch(chip.Name, expected.CaptureSnapshot(), actual.CaptureSnapshot());
		}
		return steps + 1;
	}

	public static void AssertMatch(string scenario, SimulationSnapshot expected, SimulationSnapshot actual)
	{
		StateDifference difference = SnapshotComparison.FindFirst(expected, actual);
		if (difference != null)
			throw new InvalidOperationException(
				$"{scenario}, frame {expected.SimulationFrame}, {difference.Location}. Expected {difference.Expected}, actual {difference.Actual}.");
	}
}
