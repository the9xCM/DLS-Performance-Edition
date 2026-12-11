using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using DLS.Core.Persistence;
using DLS.Core.Simulation;
using DLS.Description;
using DLS.Game;
using DLS.Simulation;

namespace Dls.Diagnostics;

/// <summary>
/// Runs the original simulator files serially in this process with controlled
/// host input, a seeded System.Random, and a stopped audio clock.
/// </summary>
public sealed class StockOracle : IDisposable
{
	private delegate ref Random RandomField();
	private static readonly CountingRandom Random = InstallRandom();
	private static readonly FieldInfo Pcg = StockField("pcg_rngState");
	private static readonly FieldInfo Clock = StockField("stopwatch");
	private static readonly FieldInfo RegisteredAudio = AudioField("targetAmplitudesPerFreq_temp");
	private static readonly FieldInfo AudioHasInput = AudioField("hasInputSinceLastInit");
	private static readonly FieldInfo AudioIsSmoothing = AudioField("isSmoothing");
	private static readonly object Ownership = new();
	private static bool active;

	private readonly DLS.Simulation.SimAudio audio = new();
	private readonly ChipLibrary chipLibrary;
	private DevPinInstance[] inputs;
	private readonly SimChip root;
	private long pcgCalls;
	private ulong keyMask;
	private bool disposed;

	public StockOracle(ChipDescription description, CoreChipLibrary library, int seed, int clockPeriod)
	{
		lock (Ownership)
		{
			if (active) throw new InvalidOperationException("The stock simulator permits only one active oracle.");
			active = true;
		}
		try
		{
			Random.Reset(seed);
			Simulator.Reset();
			// Freeze at zero even when a first-frame fault skips the timestamp update.
			((Stopwatch)Clock.GetValue(null)).Reset();
			Simulator.needsOrderPass = true;
			Simulator.canDynamicReorderThisFrame = false;
			Simulator.stepsPerClockTransition = clockPeriod;
			Pcg.SetValue(null, 0u);
			SetKeyboard(0);
			chipLibrary = new ChipLibrary(library);
			root = Simulator.BuildSimChip(description, chipLibrary);
			inputs = Array.ConvertAll(root.InputPins, CreateInput);
		}
		catch
		{
			Dispose();
			throw;
		}
	}

	public void SetInput(int index, uint state) => inputs[index].Pin.PlayerInputState = state;
	public void UpdateMemory(int subChipId, uint[] data) => root.GetSubChipFromID(subChipId).UpdateInternalState(data);

	public void ApplyModification(SimModificationRequest modification)
	{
		ObjectDisposedException.ThrowIf(disposed, this);
		SimChip target = root;
		foreach (int id in modification.TargetChipPath ?? Array.Empty<int>())
		{
			if (!target.TryGetSubChipFromID(id).success) return;
			target = target.GetSubChipFromID(id);
		}

		SimPin[] previousInputs = root.InputPins;
		switch (modification.Kind)
		{
			case SimModificationKind.AddSubChip:
				Simulator.AddSubChip(target, modification.SubChipDesc, chipLibrary, modification.SubChipId, modification.SubChipInternalData);
				break;
			case SimModificationKind.RemoveSubChip:
				Simulator.RemoveSubChip(target, modification.SubChipId);
				break;
			case SimModificationKind.AddConnection:
				Simulator.AddConnection(target, modification.SourcePin, modification.TargetPin);
				break;
			case SimModificationKind.RemoveConnection:
				Simulator.RemoveConnection(target, modification.SourcePin, modification.TargetPin);
				break;
			case SimModificationKind.AddPin:
				Simulator.AddPin(target, modification.PinId, modification.IsInputPin);
				break;
			case SimModificationKind.RemovePin:
				Simulator.RemovePin(target, modification.PinId);
				break;
			case SimModificationKind.UpdateInternalState:
				target.UpdateInternalState(modification.NewInternalState);
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(modification));
		}
		Simulator.ApplyModifications();
		if (!ReferenceEquals(previousInputs, root.InputPins))
		{
			inputs = Array.ConvertAll(root.InputPins, pin =>
			{
				int priorIndex = Array.IndexOf(previousInputs, pin);
				return priorIndex < 0 ? CreateInput(pin) : inputs[priorIndex];
			});
		}
	}

	private static DevPinInstance CreateInput(SimPin pin)
	{
		var input = new DevPinInstance(pin.ID);
		DLS.Simulation.PinState.SetAllDisconnected(ref input.Pin.PlayerInputState);
		return input;
	}

	public void SetKeyboard(ulong mask)
	{
		keyMask = mask;
		Seb.Helpers.InputHelper.KeyMask = mask;
		Simulator.UpdateKeyboardInputFromMainThread();
	}

	public void Step()
	{
		ObjectDisposedException.ThrowIf(disposed, this);
		Simulator.ApplyModifications();
		int previousFrame = Simulator.simulationFrame;
		try
		{
			Simulator.RunSimulationStep(root, inputs, audio);
		}
		finally
		{
			if (Simulator.simulationFrame != previousFrame) CountFramePcgCalls();
		}
	}

	private void CountFramePcgCalls()
	{
		// Each stock PCG call advances the state once. The odd increment and
		// multiplier congruent to 1 mod 4 give a full period modulo 2^32.
		uint state = Random.LastFrameSeed;
		uint actual = (uint)Pcg.GetValue(null);
		for (ulong steps = 0; state != actual; steps++)
		{
			if (steps == 100_000_000)
				throw new InvalidOperationException("Cannot recover this frame's PCG call count from the stock state.");
			state = unchecked(state * 747796405u + 2891336453u);
			pcgCalls++;
		}
	}

	public SimulationSnapshot CaptureSnapshot()
	{
		ObjectDisposedException.ThrowIf(disposed, this);
		var pins = new List<PinStateSnapshot>();
		var memories = new List<InternalMemorySnapshot>();
		var orders = new List<ScheduleOrderSnapshot>();
		var paths = new Dictionary<SimChip, string>();
		Index(root, "root");

		foreach ((SimChip chip, string path) in paths)
		{
			foreach (SimPin pin in chip.InputPins) CapturePin(pin, path);
			foreach (SimPin pin in chip.OutputPins) CapturePin(pin, path);
			if (chip.InternalState.Length > 0)
				memories.Add(new InternalMemorySnapshot
				{
					ChipPath = path, ChipType = chip.ChipType, Data = (uint[])chip.InternalState.Clone()
				});
			orders.Add(new ScheduleOrderSnapshot
			{
				ChipPath = path, ChipType = chip.ChipType,
				NumInputsReady = chip.numInputsReady, NumConnectedInputs = chip.numConnectedInputs,
				SubChipExecutionOrderIds = chip.SubChips.Reverse().Select(c => c.ID).ToArray()
			});
		}

		return new SimulationSnapshot
		{
			SimulationFrame = Simulator.simulationFrame,
			PcgState = (uint)Pcg.GetValue(null),
			PcgBoolCalls = pcgCalls,
			RngNextCalls = Random.NextCalls,
			RngNextBytesCalls = Random.NextBytesCalls,
			NeedsOrderPass = Simulator.needsOrderPass,
			CanDynamicReorder = Simulator.canDynamicReorderThisFrame,
			StepsPerClockTransition = Simulator.stepsPerClockTransition,
			ForcedClockState = -1,
			KeyMask = keyMask,
			RootInputStates = inputs.Select(p => p.Pin.PlayerInputState).ToArray(),
			RootOutputStates = root.OutputPins.Select(p => p.State).ToArray(),
			Pins = pins.ToArray(),
			Memories = memories.ToArray(),
			Orders = orders.ToArray(),
			AudioAmplitudes = (double[])audio.targetAmplitudesPerFreq.Clone(),
			AudioRegisteredAmplitudes = (double[])((double[])RegisteredAudio.GetValue(audio)).Clone(),
			AudioHasInput = (bool)AudioHasInput.GetValue(audio),
			AudioIsSmoothing = (bool)AudioIsSmoothing.GetValue(audio)
		};

		void Index(SimChip chip, string path)
		{
			paths.Add(chip, path);
			foreach (SimChip child in chip.SubChips) Index(child, path + "/" + child.ID);
		}

		void CapturePin(SimPin pin, string path)
		{
			pins.Add(new PinStateSnapshot
			{
				ChipPath = path, PinId = pin.ID, IsInput = pin.isInput, State = pin.State,
				LatestSourceId = pin.latestSourceID, LatestSourceParentChipId = pin.latestSourceParentChipID,
				NumInputsReceivedThisFrame = pin.numInputsReceivedThisFrame,
				LastUpdatedFrame = pin.lastUpdatedFrameIndex, NumInputConnections = pin.numInputConnections,
				Targets = pin.ConnectedTargetPins.Select(target => new PinTargetSnapshot
				{
					ChipPath = paths.TryGetValue(target.parentChip, out string targetPath) ? targetPath : "removed/" + target.parentChip.ID,
					PinId = target.ID, IsInput = target.isInput
				}).ToArray()
			});
		}
	}

	public void Dispose()
	{
		lock (Ownership)
		{
			if (disposed) return;
			disposed = true;
			active = false;
		}
	}

	private static FieldInfo StockField(string name) =>
		typeof(Simulator).GetField(name, BindingFlags.Static | BindingFlags.NonPublic);

	private static FieldInfo AudioField(string name) =>
		typeof(DLS.Simulation.SimAudio).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);

	private static CountingRandom InstallRandom()
	{
		RuntimeHelpers.RunClassConstructor(typeof(Simulator).TypeHandle);
		var field = typeof(Simulator).GetField(nameof(Simulator.rng));
		var method = new DynamicMethod("StockRandomField", typeof(Random).MakeByRefType(), Type.EmptyTypes, true);
		ILGenerator il = method.GetILGenerator();
		il.Emit(OpCodes.Ldsflda, field);
		il.Emit(OpCodes.Ret);
		var getField = method.CreateDelegate<RandomField>();
		var random = new CountingRandom();
		getField() = random;
		return random;
	}

	private sealed class CountingRandom : Random
	{
		private Random seeded;
		public long NextCalls { get; private set; }
		public long NextBytesCalls { get; private set; }
		public uint LastFrameSeed { get; private set; }

		public void Reset(int seed)
		{
			seeded = new Random(seed);
			NextCalls = 0;
			NextBytesCalls = 0;
			LastFrameSeed = 0;
		}

		public override int Next()
		{
			NextCalls++;
			int value = seeded.Next();
			LastFrameSeed = (uint)value;
			return value;
		}

		public override int Next(int minValue, int maxValue)
		{
			NextCalls++;
			return seeded.Next(minValue, maxValue);
		}

		public override void NextBytes(Span<byte> buffer)
		{
			NextBytesCalls++;
			seeded.NextBytes(buffer);
		}
	}
}
