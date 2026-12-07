using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Core.Simulation;

namespace Dls.Diagnostics;

public sealed record StateDifference(string Location, object Expected, object Actual);

public static class SnapshotComparison
{
	public static StateDifference FindFirst(SimulationSnapshot expected, SimulationSnapshot actual)
	{
		ArgumentNullException.ThrowIfNull(expected);
		ArgumentNullException.ThrowIfNull(actual);
		return Value("frame", expected.SimulationFrame, actual.SimulationFrame)
			?? Value("PCG state", expected.PcgState, actual.PcgState)
			?? Value("PCG calls", expected.PcgBoolCalls, actual.PcgBoolCalls)
			?? Value("Random.Next calls", expected.RngNextCalls, actual.RngNextCalls)
			?? Value("Random.NextBytes calls", expected.RngNextBytesCalls, actual.RngNextBytesCalls)
			?? Value("order pass pending", expected.NeedsOrderPass, actual.NeedsOrderPass)
			?? Value("dynamic reorder", expected.CanDynamicReorder, actual.CanDynamicReorder)
			?? Value("clock period", expected.StepsPerClockTransition, actual.StepsPerClockTransition)
			?? Value("forced clock", expected.ForcedClockState, actual.ForcedClockState)
			?? Value("keyboard mask", expected.KeyMask, actual.KeyMask)
			?? Values("root inputs", expected.RootInputStates, actual.RootInputStates)
			?? Values("root outputs", expected.RootOutputStates, actual.RootOutputStates)
			?? ArrayFields("pins", SortPins(expected.Pins), SortPins(actual.Pins), ComparePin)
			?? ArrayFields("memories", SortPaths(expected.Memories, m => m.ChipPath),
				SortPaths(actual.Memories, m => m.ChipPath), CompareMemory)
			?? ArrayFields("schedules", SortPaths(expected.Orders, o => o.ChipPath),
				SortPaths(actual.Orders, o => o.ChipPath), CompareSchedule)
			?? ArrayFields("smoothed audio", expected.AudioAmplitudes, actual.AudioAmplitudes, CompareDouble)
			?? ArrayFields("registered audio", expected.AudioRegisteredAmplitudes, actual.AudioRegisteredAmplitudes, CompareDouble)
			?? Value("audio has input", expected.AudioHasInput, actual.AudioHasInput)
			?? Value("audio is smoothing", expected.AudioIsSmoothing, actual.AudioIsSmoothing);
	}

	static PinStateSnapshot[] SortPins(PinStateSnapshot[] pins) => pins?
		.OrderBy(p => p.ChipPath, StringComparer.Ordinal).ThenBy(p => p.PinId).ThenBy(p => p.IsInput).ToArray();

	static T[] SortPaths<T>(T[] items, Func<T, string> path) =>
		items?.OrderBy(path, StringComparer.Ordinal).ToArray();

	static StateDifference ComparePin(string location, PinStateSnapshot expected, PinStateSnapshot actual)
	{
		location += $" {expected.ChipPath}:{expected.PinId} ({(expected.IsInput ? "input" : "output")})";
		return Value(location + ".path", expected.ChipPath, actual.ChipPath)
			?? Value(location + ".id", expected.PinId, actual.PinId)
			?? Value(location + ".isInput", expected.IsInput, actual.IsInput)
			?? Value(location + ".packedState", expected.State, actual.State)
			?? Value(location + ".latestSourceId", expected.LatestSourceId, actual.LatestSourceId)
			?? Value(location + ".latestSourceParentChipId", expected.LatestSourceParentChipId, actual.LatestSourceParentChipId)
			?? Value(location + ".arrivals", expected.NumInputsReceivedThisFrame, actual.NumInputsReceivedThisFrame)
			?? Value(location + ".lastUpdatedFrame", expected.LastUpdatedFrame, actual.LastUpdatedFrame)
			?? Value(location + ".sourceCount", expected.NumInputConnections, actual.NumInputConnections)
			?? Values(location + ".targets", expected.Targets, actual.Targets);
	}

	static StateDifference CompareMemory(string location, InternalMemorySnapshot expected, InternalMemorySnapshot actual)
	{
		location += " " + expected.ChipPath;
		return Value(location + ".path", expected.ChipPath, actual.ChipPath)
			?? Value(location + ".type", expected.ChipType, actual.ChipType)
			?? Values(location + ".word", expected.Data, actual.Data);
	}

	static StateDifference CompareSchedule(string location, ScheduleOrderSnapshot expected, ScheduleOrderSnapshot actual)
	{
		location += " " + expected.ChipPath;
		return Value(location + ".path", expected.ChipPath, actual.ChipPath)
			?? Value(location + ".type", expected.ChipType, actual.ChipType)
			?? Value(location + ".readyCount", expected.NumInputsReady, actual.NumInputsReady)
			?? Value(location + ".connectedCount", expected.NumConnectedInputs, actual.NumConnectedInputs)
			?? Values(location + ".executionOrder", expected.SubChipExecutionOrderIds, actual.SubChipExecutionOrderIds);
	}

	static StateDifference CompareDouble(string location, double expected, double actual) =>
		BitConverter.DoubleToInt64Bits(expected) == BitConverter.DoubleToInt64Bits(actual)
			? null : new StateDifference(location, expected, actual);

	static StateDifference Value<T>(string location, T expected, T actual) =>
		EqualityComparer<T>.Default.Equals(expected, actual) ? null : new StateDifference(location, expected, actual);

	static StateDifference Values<T>(string location, T[] expected, T[] actual) =>
		ArrayFields(location, expected, actual, Value<T>);

	static StateDifference ArrayFields<T>(string location, T[] expected, T[] actual,
		Func<string, T, T, StateDifference> compare)
	{
		if (expected?.Length != actual?.Length)
			return new StateDifference(location + ".length", expected?.Length, actual?.Length);
		if (expected == null) return null;
		for (int i = 0; i < expected.Length; i++)
		{
			StateDifference mismatch = compare($"{location}[{i}]", expected[i], actual[i]);
			if (mismatch != null) return mismatch;
		}
		return null;
	}
}
