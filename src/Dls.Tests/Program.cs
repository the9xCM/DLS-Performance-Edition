using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DLS.Core.Persistence;
using DLS.Core.Simulation;
using DLS.Core.Simulation.Reference;
using DLS.Core.Simulation.Backends;
using DLS.Core.Simulation.IR;
using DLS.Description;
using Dls.Diagnostics;

// [DEV DIAGNOSTIC] Engineering checks. Independent qualification is maintained separately.
var builtins = BuiltinChipCatalogue.CreateAllBuiltinChipDescriptions();
var library = new CoreChipLibrary(Array.Empty<ChipDescription>(), builtins);
IrNativeAbi.ValidateManagedX64Layout();
Console.WriteLine($"[DEV DIAGNOSTIC] Managed x64 ABI revision {IrNativeAbi.Revision} field offsets and sizes match.");
using (var aligned = new AlignedIrSlots(new uint[] { 11, 22, 33 }))
{
	if (!aligned.IsAligned || aligned[1] != 22 || aligned.AllocatedBytes != 75)
		throw new Exception("[DEV DIAGNOSTIC] Invalid slot alignment, contents or allocation accounting.");
}
CheckWideFanout();
Console.WriteLine("[DEV DIAGNOSTIC] 64-byte slot alignment and 65,536 ordered arrivals verified.");

var backends = new List<ISimulationBackend> { new ReferenceSimulationBackend(), new CompactIrManagedBackend() };
var scalar = new NativeScalarBackend();
if (scalar.IsAvailable) backends.Add(scalar);
else if (args.Contains("--require-native")) throw new Exception("[DEV DIAGNOSTIC] Native scalar ABI/library unavailable.");
ChipDescription buzzer = builtins.Single(chip => chip.ChipType == ChipType.Buzzer);
ChipDescription rom = builtins.Single(chip => chip.ChipType == ChipType.Rom_256x16);
ChipDescription nand = builtins.Single(chip => chip.ChipType == ChipType.Nand);
if (args.Contains("--native-dirty-schedule"))
{
	if (!scalar.IsAvailable) throw new Exception("[DEV DIAGNOSTIC] Native scalar ABI/library unavailable.");
	CheckNativeDirtySchedule(scalar, library, rom, nand);
	return;
}
if (args.Contains("--native-buzzer"))
{
	if (!scalar.IsAvailable) throw new Exception("[DEV DIAGNOSTIC] Native scalar ABI/library unavailable.");
	CheckNativeBuzzer(scalar, library, buzzer);
	CheckNativeBuzzerAudioTiming(scalar, library, buzzer);
	return;
}
if (args.Contains("--native-display"))
{
	if (!scalar.IsAvailable) throw new Exception("[DEV DIAGNOSTIC] Native scalar ABI/library unavailable.");
	CheckNativeDisplays(scalar, library, builtins);
	return;
}
if (args.Contains("--native-audio-lifecycle"))
{
	if (!scalar.IsAvailable) throw new Exception("[DEV DIAGNOSTIC] Native scalar ABI/library unavailable.");
	CheckSilentNativeAudioTiming(scalar, library, builtins.Single(chip => chip.ChipType == ChipType.Nand));
	CheckNativeFadingWithoutBuzzer(scalar, library, buzzer);
	CheckPausedAudioTiming(backends, library, buzzer);
	return;
}
if (args.Contains("--native-address-fault"))
{
	if (!scalar.IsAvailable) throw new Exception("[DEV DIAGNOSTIC] Native scalar ABI/library unavailable.");
	CheckAddressFault(scalar, library, builtins.Single(chip => chip.ChipType == ChipType.Rom_256x16));
	CheckReorderFault(scalar, library, builtins.Single(chip => chip.ChipType == ChipType.Rom_256x16));
	return;
}
const string componentPrefix = "--native-component=";
string component = args.FirstOrDefault(arg => arg.StartsWith(componentPrefix, StringComparison.Ordinal));
if (component != null)
{
	if (!scalar.IsAvailable) throw new Exception("[DEV DIAGNOSTIC] Native scalar ABI/library unavailable.");
	CheckNativeComponent(scalar, library, WrapBuiltin(builtins.Single(chip => chip.ChipType.ToString() == component.Substring(componentPrefix.Length))));
	return;
}
var lowercaseKey = WrapBuiltin(builtins.Single(c => c.ChipType == ChipType.Key));
lowercaseKey.Name = "Lowercase key data";
lowercaseKey.SubChips[0].InternalData = new uint[] { 'k' };
var scenarios = builtins.Select(WrapBuiltin).Append(lowercaseKey).Append(FeedbackCircuit())
	.Append(OutputOverwriteCircuit(builtins.Single(c => c.ChipType == ChipType.Nand)))
	.Append(SelfArrivalCircuit()).ToArray();
string projectPath = args.FirstOrDefault(arg => arg != "--require-native")
	?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../TestData/Projects/MainTest"));
var mainTest = ProjectRepository.LoadFromDirectory(projectPath);
var romRoot = WrapBuiltin(rom);
foreach (ISimulationBackend backend in backends)
{
	int compared = 0;
	foreach (int seed in new[] { 1234, -71237 })
		foreach (ChipDescription scenario in scenarios)
			compared += DifferentialRun.CompareWithStock(scenario, library, backend, seed, 205, 7);
	Console.WriteLine($"[DEV DIAGNOSTIC] Stock/{backend.Kind} synthetic parity, {compared:N0} full snapshots across {scenarios.Length} circuits and 2 seeds.");

	compared = 0;
	foreach (string name in mainTest.Description.AllCustomChipNames)
		compared += DifferentialRun.CompareWithStock(mainTest.Library.GetChipDescription(name), mainTest.Library,
			backend, 21, 12, mainTest.Description.Prefs_SimStepsPerClockTick);
	Console.WriteLine($"[DEV DIAGNOSTIC] Stock/{backend.Kind} MainTest parity, {compared:N0} full snapshots across {mainTest.Description.AllCustomChipNames.Length} circuits.");

	using var stock = new StockOracle(romRoot, library, 6, 7);
	using var candidate = backend.CreateInstance(romRoot, library, new SimulationOptions { Seed = 6, StepsPerClockTransition = 7 });
	var full = Enumerable.Range(0, 256).Select(x => (uint)(x + 1)).ToArray();
	stock.UpdateMemory(1, full);
	candidate.TryUpdateSubChipInternalState(1, full);
	Exception stockFailure = Observe(() => stock.UpdateMemory(1, new uint[] { 999 }));
	Exception candidateFailure = Observe(() => candidate.TryUpdateSubChipInternalState(1, new uint[] { 999 }));
	if (stockFailure is not ArgumentException || candidateFailure?.GetType() != stockFailure.GetType())
		throw new Exception($"[DEV DIAGNOSTIC] Short memory update. Stock {stockFailure?.GetType().Name}, {backend.Kind} {candidateFailure?.GetType().Name ?? "accepted"}.");
	DifferentialRun.AssertMatch("short memory update leaves memory unchanged", stock.CaptureSnapshot(), candidate.CaptureSnapshot());
	CheckLiveEdits(stock, candidate, rom);
	Console.WriteLine($"[DEV DIAGNOSTIC] {backend.Kind} short memory update matches stock exception and preserves all words.");
}

foreach (ISimulationBackend backend in backends)
{
	var agreement = new ChipDescription
	{
		Name = "Agreeing drivers", InputPins = new[] { RootPin(1000, PinBitCount.Bit1), RootPin(1001, PinBitCount.Bit1) },
		OutputPins = new[] { RootPin(2000, PinBitCount.Bit1) }, SubChips = Array.Empty<SubChipDescription>(),
		Wires = new[] { Wire(1000, 1000, 2000, 2000), Wire(1001, 1001, 2000, 2000) }
	};
	using var stock = new StockOracle(agreement, library, 42, 7);
	using var candidate = backend.CreateInstance(agreement, library,
		new SimulationOptions { Seed = 42, StepsPerClockTransition = 7, EnableIdleSkipping = true });
	for (int pin = 0; pin < 2; pin++)
	{
		stock.SetInput(pin, 1);
		candidate.SetRootInput(pin, 1);
	}
	const int steps = 205;
	for (int i = 0; i < steps; i++) stock.Step();
	var batch = candidate.StepBatch(steps);
	var expected = stock.CaptureSnapshot();
	var actual = candidate.CaptureSnapshot();
	if (batch.RealSteps != steps || batch.IdleSkippedSteps != 0 || expected.PcgBoolCalls != steps)
		throw new Exception("[DEV DIAGNOSTIC] Agreeing drivers require one PCG draw in every real frame.");
	DifferentialRun.AssertMatch(agreement.Name, expected, actual);
	if (backend.Kind == SimulationBackendKind.NativeScalar)
	{
		var metrics = candidate.GetMetrics();
		if (metrics.NativeSteps != steps || metrics.NativeBatches != 6)
			throw new Exception("[DEV DIAGNOSTIC] Scalar batches must stop at all three stock reorder boundaries.");
		candidate.Reset(42);
		candidate.SetRootInput(0, 1);
		candidate.SetRootInput(1, 1);
		candidate.StepBatch(steps);
		DifferentialRun.AssertMatch("native restart with same seed", expected, candidate.CaptureSnapshot());
	}
	actual.PcgBoolCalls--;
	if (SnapshotComparison.FindFirst(expected, actual)?.Location != "PCG calls")
		throw new Exception("[DEV DIAGNOSTIC] Full comparison missed a non-signal difference.");
	Console.WriteLine($"[DEV DIAGNOSTIC] {backend.Kind} live edits and {steps}-frame agreeing-driver batch verified.");
}

if (scalar.IsAvailable)
{
	CheckPersistentCache(scalar, library);
	foreach (ChipType type in new[] { ChipType.Pulse, ChipType.Key, ChipType.dev_Ram_8Bit, ChipType.Rom_256x16 })
		CheckNativeComponent(scalar, library, WrapBuiltin(builtins.Single(chip => chip.ChipType == type)));
	CheckAddressFault(scalar, library, builtins.Single(chip => chip.ChipType == ChipType.Rom_256x16));
	CheckReorderFault(scalar, library, rom);
	CheckNativeDirtySchedule(scalar, library, rom, nand);
	CheckNativeBuzzer(scalar, library, buzzer);
	CheckNativeBuzzerAudioTiming(scalar, library, buzzer);
	CheckNativeDisplays(scalar, library, builtins);
	CheckSilentNativeAudioTiming(scalar, library, builtins.Single(chip => chip.ChipType == ChipType.Nand));
	CheckNativeFadingWithoutBuzzer(scalar, library, buzzer);
}
CheckPausedAudioTiming(backends, library, buzzer);

static void CheckNativeBuzzer(ISimulationBackend scalar, CoreChipLibrary library, ChipDescription buzzer)
{
	var root = WrapBuiltin(buzzer);
	root.Name = "Three buzzers with shared and distinct pitches";
	root.InputPins = Enumerable.Range(0, 6)
		.Select(i => RootPin(1000 + i, i % 2 == 0 ? PinBitCount.Bit8 : PinBitCount.Bit4)).ToArray();
	root.SubChips = Enumerable.Range(1, 3).Select(id => Child(buzzer.Name, id)).ToArray();
	root.Wires = root.InputPins.Select((pin, i) => Wire(pin.ID, pin.ID, 1 + i / 2, buzzer.InputPins[i % 2].ID)).ToArray();

	using var stock = new StockOracle(root, library, 41, 7);
	using var candidate = scalar.CreateInstance(root, library, new SimulationOptions { Seed = 41, StepsPerClockTransition = 7 });
	SetInputs(0xFFFF0000u, 1, 255, 4, 256, 1);
	CheckFault("startup buzzer fault");

	for (int frame = 1; frame <= 205; frame++)
	{
		SetInputs(0x008000FFu, 0xFFFFu, 255, 10, 256, PinState.AllDisconnectedState);
		if (frame % 2 == 0) SetInputs(0, 3, 255, 12, 255, 5);
		stock.Step();
		candidate.Step();
		Compare($"buzzer frame {frame}");
	}
	var metrics = candidate.GetMetrics();
	if (metrics.NativeSteps != 205 || metrics.NativeBatches != 206)
		throw new Exception("[DEV DIAGNOSTIC] Buzzer frames, including reorders, must execute natively.");

	SetInputs(255, 3, 0, 5, 256, 1);
	CheckFault("ordinary buzzer fault");
	SetInputs(0, 0, 0, 0, 256, 0);
	for (int frame = 0; frame < 3; frame++) stock.Step();
	candidate.Step(3);
	Compare("buzzer recovery batch");
	if (candidate.GetMetrics().NativeSteps != 208)
		throw new Exception("[DEV DIAGNOSTIC] Buzzer recovery frames must execute natively.");
	Console.WriteLine("[DEV DIAGNOSTIC] Native Buzzer matches stock through mixed notes, reorder frames, invalid pitch faults and recovery.");

	void SetInputs(params uint[] states)
	{
		for (int i = 0; i < states.Length; i++)
		{
			stock.SetInput(i, states[i]);
			candidate.SetRootInput(i, states[i]);
		}
	}

	void Compare(string label) => DifferentialRun.AssertMatch(label, stock.CaptureSnapshot(), candidate.CaptureSnapshot());

	void CheckFault(string label)
	{
		Exception expected = Observe(stock.Step);
		Exception actual = Observe(() => candidate.Step(3));
		if (expected is not IndexOutOfRangeException || actual?.GetType() != expected.GetType())
			throw new Exception($"[DEV DIAGNOSTIC] {label} mismatch. Stock {expected}, native {actual}.");
		Compare(label);
	}
}

static void CheckNativeBuzzerAudioTiming(ISimulationBackend scalar, CoreChipLibrary library, ChipDescription buzzer)
{
	using var candidate = scalar.CreateInstance(WrapBuiltin(buzzer), library, new SimulationOptions { Seed = 41, EnableAudio = true });
	candidate.SetRootInput(0, 19);
	candidate.SetRootInput(1, 15);
	candidate.Step();
	if (candidate.Audio.targetAmplitudesPerFreq[19] != 0)
		throw new Exception("[DEV DIAGNOSTIC] Buzzer first-frame smoothing delta must be zero.");

	System.Threading.Thread.Sleep(50);
	candidate.Step();
	var active = candidate.CaptureSnapshot();
	if (!active.AudioIsSmoothing || active.AudioRegisteredAmplitudes[19] <= 0
		|| active.AudioAmplitudes[19] != active.AudioRegisteredAmplitudes[19])
		throw new Exception("[DEV DIAGNOSTIC] Timed native Buzzer did not reach its registered amplitude.");

	candidate.SetRootInput(1, 0);
	System.Threading.Thread.Sleep(50);
	candidate.Step();
	var silent = candidate.CaptureSnapshot();
	if (silent.AudioHasInput || silent.AudioIsSmoothing || silent.AudioAmplitudes[19] != 0
		|| candidate.GetMetrics().NativeSteps != 3)
		throw new Exception("[DEV DIAGNOSTIC] Timed native Buzzer did not fade after muting.");
	Console.WriteLine("[DEV DIAGNOSTIC] Timed native Buzzer preserves first-frame silence, audible amplitude and fade to zero.");
}

static void CheckSilentNativeAudioTiming(ISimulationBackend scalar, CoreChipLibrary library, ChipDescription nand)
{
	var root = WrapBuiltin(nand);
	using var stock = new StockOracle(root, library, 51, 7);
	using var candidate = scalar.CreateInstance(root, library,
		new SimulationOptions { Seed = 51, StepsPerClockTransition = 7, EnableAudio = true });
	stock.SetInput(0, 1);
	stock.SetInput(1, 0);
	candidate.SetRootInput(0, 1);
	candidate.SetRootInput(1, 0);
	const int steps = 205;
	for (int frame = 0; frame < steps; frame++) stock.Step();
	candidate.Step(steps);
	DifferentialRun.AssertMatch("timed silent native batch", stock.CaptureSnapshot(), candidate.CaptureSnapshot());
	var metrics = candidate.GetMetrics();
	if (metrics.NativeSteps != steps || metrics.NativeBatches != 6)
		throw new Exception("[DEV DIAGNOSTIC] Wall-clock audio timing must preserve silent native batching and reorders.");
	Console.WriteLine("[DEV DIAGNOSTIC] A silent circuit with audio timing enabled matches stock across 205 native frames in six calls.");
}

static void CheckNativeFadingWithoutBuzzer(ISimulationBackend scalar, CoreChipLibrary library, ChipDescription buzzer)
{
	var root = WrapBuiltin(buzzer);
	using var candidate = scalar.CreateInstance(root, library, new SimulationOptions { Seed = 51 });
	candidate.SetRootInput(0, 19);
	candidate.SetRootInput(1, 15);
	candidate.Step();
	// Seed the fade, then leave its clock frozen so it remains active after the topology edit.
	candidate.Audio.NotifyAllNotesRegistered(1.0);
	double amplitude = candidate.Audio.targetAmplitudesPerFreq[19];
	foreach (var wire in root.Wires)
		candidate.ApplyModification(new SimModificationRequest
		{
			Kind = SimModificationKind.RemoveConnection, SourcePin = wire.SourcePinAddress, TargetPin = wire.TargetPinAddress
		});
	candidate.ApplyModification(new SimModificationRequest { Kind = SimModificationKind.RemoveSubChip, SubChipId = 1 });
	candidate.Step(3);
	var actual = candidate.CaptureSnapshot();
	var metrics = candidate.GetMetrics();
	if (amplitude <= 0 || actual.AudioHasInput || !actual.AudioIsSmoothing || actual.AudioAmplitudes[19] != amplitude
		|| metrics.GateCount != 0 || metrics.NativeSteps != 4 || metrics.NativeBatches != 4)
		throw new Exception("[DEV DIAGNOSTIC] Active fade after Buzzer removal must retain native frame boundaries.");
	Console.WriteLine("[DEV DIAGNOSTIC] Audio fade state keeps frame-sized native calls after the last Buzzer is removed.");
}

static void CheckPausedAudioTiming(IEnumerable<ISimulationBackend> backends, CoreChipLibrary library, ChipDescription buzzer)
{
	foreach (ISimulationBackend backend in backends)
	{
		using var candidate = backend.CreateInstance(WrapBuiltin(buzzer), library, new SimulationOptions { Seed = 51, EnableAudio = true });
		candidate.SetRootInput(0, 19);
		candidate.SetRootInput(1, 15);
		candidate.Step();
		System.Threading.Thread.Sleep(50);
		candidate.Step();
		double amplitude = candidate.Audio.targetAmplitudesPerFreq[19];
		if (amplitude <= 0)
			throw new Exception($"[DEV DIAGNOSTIC] {backend.Kind} did not reach an audible amplitude.");

		candidate.SetRootInput(0, 256);
		System.Threading.Thread.Sleep(50);
		if (Observe(() => candidate.Step()) is not IndexOutOfRangeException
			|| candidate.Audio.targetAmplitudesPerFreq[19] != amplitude)
			throw new Exception($"[DEV DIAGNOSTIC] {backend.Kind} smoothed audio after a fault.");
		candidate.SetRootInput(0, 19);
		var stopping = candidate.CaptureSnapshot();
		var beforePause = candidate.GetMetrics();
		System.Threading.Thread.Sleep(50);
		candidate.UpdateAudioWhilePaused();
		var paused = candidate.CaptureSnapshot();
		var afterPause = candidate.GetMetrics();
		if (paused.AudioHasInput || paused.AudioIsSmoothing || paused.AudioAmplitudes[19] != 0
			|| paused.AudioRegisteredAmplitudes[19] != 0 || paused.SimulationFrame != stopping.SimulationFrame
			|| paused.RngNextCalls != stopping.RngNextCalls || paused.PcgState != stopping.PcgState
			|| afterPause.NativeBatches != beforePause.NativeBatches)
			throw new Exception($"[DEV DIAGNOSTIC] {backend.Kind} pause must fade audio without advancing the circuit.");

		System.Threading.Thread.Sleep(50);
		candidate.Step();
		if (candidate.Audio.targetAmplitudesPerFreq[19] != amplitude)
			throw new Exception($"[DEV DIAGNOSTIC] {backend.Kind} did not restore sound on resume.");
		Console.WriteLine($"[DEV DIAGNOSTIC] {backend.Kind} preserves faulted audio, fades while paused, and restores a held note on resume.");
	}
}

static void CheckNativeDisplays(ISimulationBackend scalar, CoreChipLibrary library, ChipDescription[] builtins)
{
	foreach (ChipType type in new[] { ChipType.DisplayDot, ChipType.DisplayRGB })
	{
		var root = WrapBuiltin(builtins.Single(chip => chip.ChipType == type));
		using var stock = new StockOracle(root, library, 33, 7);
		using var candidate = scalar.CreateInstance(root, library, new SimulationOptions { Seed = 33, StepsPerClockTransition = 7 });
		bool rgb = type == ChipType.DisplayRGB;
		int succeeded = 0;
		int faulted = 0;

		Frame("startup invalid read", 513, high: true, refresh: true, fault: true);
		Frame("clock low after startup fault", 5);
		Frame("write only", 5, high: true, write: true, pixel: PinState.Make(0x1237, 0x0008));
		Frame("held high skips refresh", 5, high: true, refresh: true);
		Frame("back buffer read alias", 261);
		Frame("rising refresh", 5, high: true, refresh: true);
		Frame("read clock word", 512, high: true);
		Frame("clock low before write alias", 256);
		Frame("write clock word alias", 256, high: true, write: true);
		Frame("alias allows rising edge while input remains high", 5, high: true, reset: true, refresh: true, write: true, pixel: 1);
		Frame("clock low before faulted write", 5);
		Frame("invalid write before refresh", 257, high: true, write: true, refresh: true, fault: true);
		Frame("clock low after faulted write", 5);
		Frame("write new back-buffer pixel", 5, high: true, write: true, pixel: 9);
		Frame("clock low before faulted read", 5);
		Frame("invalid read after refresh", 513, high: true, refresh: true, fault: true);
		Frame("read refreshed pixel after fault", 5);

		while (candidate.SimulationFrame < 200)
		{
			int frame = candidate.SimulationFrame;
			Frame("display trace", (uint)(frame % 16), high: frame % 2 == 0, write: true, refresh: frame % 7 == 0, pixel: (uint)frame);
		}
		Frame("periodic invalid read", 513, high: true, refresh: true, fault: true);
		Frame("recovery after periodic reorder fault", 5);
		for (int step = 0; step < 3; step++) stock.Step();
		candidate.Step(3);
		succeeded += 3;
		DifferentialRun.AssertMatch($"{type} recovery batch", stock.CaptureSnapshot(), candidate.CaptureSnapshot());

		var metrics = candidate.GetMetrics();
		if (metrics.NativeSteps != succeeded || metrics.NativeBatches != succeeded + faulted)
			throw new Exception($"[DEV DIAGNOSTIC] {type} display frames and reorder faults must execute natively.");
		Console.WriteLine($"[DEV DIAGNOSTIC] {type} matches stock through {succeeded} native frames and {faulted} ordered faults.");

		void Frame(string label, uint address, bool high = false, bool reset = false, bool write = false, bool refresh = false, uint pixel = 0, bool fault = false)
		{
			Set(0, address);
			Set(1, pixel);
			if (rgb)
			{
				Set(2, pixel == 0 ? 0u : 10u);
				Set(3, pixel == 0 ? 0u : 4u);
			}
			int control = rgb ? 4 : 2;
			Set(control, reset ? 1u : 0u);
			Set(control + 1, write ? 1u : 0u);
			Set(control + 2, refresh ? 1u : 0u);
			Set(control + 3, high ? 1u : 0u);
			if (fault)
			{
				Exception expected = Observe(stock.Step);
				Exception actual = Observe(() => candidate.Step(3));
				if (expected is not IndexOutOfRangeException || actual?.GetType() != expected.GetType())
					throw new Exception($"[DEV DIAGNOSTIC] {type} {label} mismatch. Stock {expected}, native {actual}.");
				faulted++;
			}
			else
			{
				stock.Step();
				candidate.Step();
				succeeded++;
			}
			DifferentialRun.AssertMatch($"{type} {label}", stock.CaptureSnapshot(), candidate.CaptureSnapshot());
		}

		void Set(int pin, uint state)
		{
			stock.SetInput(pin, state);
			candidate.SetRootInput(pin, state);
		}
	}
}

static void CheckReorderFault(ISimulationBackend scalar, CoreChipLibrary library, ChipDescription rom)
{
	var root = WrapBuiltin(rom);
	using var stock = new StockOracle(root, library, -7, 11);
	using var native = scalar.CreateInstance(root, library, new SimulationOptions { Seed = -7, StepsPerClockTransition = 11 });
	FaultAndRecover("initial order pass");
	for (int i = 0; i < 98; i++) stock.Step();
	native.StepBatch(98);
	FaultAndRecover("periodic reorder pass");
	var metrics = native.GetMetrics();
	if (metrics.NativeSteps != 100 || metrics.NativeBatches != 102)
		throw new Exception("[DEV DIAGNOSTIC] Reorder fault frame accounting differs.");
	Console.WriteLine("[DEV DIAGNOSTIC] Startup and periodic reorder faults and recovery match stock.");

	void FaultAndRecover(string context)
	{
		stock.SetInput(0, 256);
		native.SetRootInput(0, 256);
		if (Observe(stock.Step) is not IndexOutOfRangeException ||
			Observe(() => native.StepBatch(5)) is not IndexOutOfRangeException)
			throw new Exception($"[DEV DIAGNOSTIC] Expected address fault during {context}.");
		DifferentialRun.AssertMatch(context, stock.CaptureSnapshot(), native.CaptureSnapshot());
		stock.SetInput(0, 0);
		native.SetRootInput(0, 0);
		stock.Step();
		native.Step();
		DifferentialRun.AssertMatch(context + " recovery", stock.CaptureSnapshot(), native.CaptureSnapshot());
	}
}

static void CheckNativeDirtySchedule(ISimulationBackend scalar, CoreChipLibrary library, ChipDescription rom, ChipDescription nand)
{
	var root = WrapBuiltin(rom);
	const int driver = 1001;
	const int first = 2;
	const int gates = 640;
	const int independent = 256;
	int last = first + gates - 1;
	root.InputPins = root.InputPins.Append(RootPin(driver, PinBitCount.Bit1)).ToArray();
	root.OutputPins = root.OutputPins.Append(RootPin(2002, PinBitCount.Bit1)).ToArray();
	var children = Enumerable.Range(first, gates).Select(id => Child(nand.Name, id)).ToList();
	// Place ROM between ready NANDs so the fault follows at least one clean span.
	children.Insert(independent - 1, root.SubChips[0]);
	root.SubChips = children.ToArray();
	var fanout = Enumerable.Range(first, gates).Select(id => Wire(driver, driver, id, nand.InputPins[1].ID));
	var independentInputs = Enumerable.Range(first, independent)
		.Select(id => Wire(driver, driver, id, nand.InputPins[0].ID));
	var chain = Enumerable.Range(first + independent, gates - independent - 1)
		.Select(id => Wire(id, nand.OutputPins[0].ID, id + 1, nand.InputPins[0].ID));
	root.Wires = root.Wires.Concat(fanout).Concat(independentInputs).Concat(chain)
		.Append(Wire(driver, driver, first + independent, nand.InputPins[0].ID))
		.Append(Wire(last, nand.OutputPins[0].ID, 2002, 2002)).ToArray();

	long totalElided = 0;
	bool elidedOnFault = false;
	foreach (int seed in new[] { 21, -71237 })
	{
		using var stock = new StockOracle(root, library, seed, 11);
		using var native = scalar.CreateInstance(root, library, new SimulationOptions { Seed = seed, StepsPerClockTransition = 11 });
		for (int frame = 0; frame < 235; frame++)
		{
			uint signal = frame >= 105 && frame < 119 ? (uint)(frame % 2) : 0;
			bool fault = frame == 95;
			uint address = fault ? 256u : 0u;
			stock.SetInput(0, address);
			native.SetRootInput(0, address);
			stock.SetInput(1, signal);
			native.SetRootInput(1, signal);
			long before = native.GetMetrics().NativeScheduleOperationsElided;
			Type expectedFailure = fault ? typeof(IndexOutOfRangeException) : null;
			if (Observe(stock.Step)?.GetType() != expectedFailure || Observe(() => native.Step())?.GetType() != expectedFailure)
				throw new Exception($"[DEV DIAGNOSTIC] Unexpected dirty-schedule fault at frame {frame}.");
			elidedOnFault |= fault && native.GetMetrics().NativeScheduleOperationsElided > before;
			DifferentialRun.AssertMatch($"dirty schedule seed {seed}, frame {frame}", stock.CaptureSnapshot(), native.CaptureSnapshot());
		}
		var metrics = native.GetMetrics();
		if (metrics.NativeSteps != 234 || metrics.NativeBatches != 235 || metrics.IdleSkippedSteps != 0)
			throw new Exception("[DEV DIAGNOSTIC] Dirty scheduling changed completed frame accounting.");
		totalElided += metrics.NativeScheduleOperationsElided;
	}
	if (totalElided == 0 || !elidedOnFault)
		throw new Exception($"[DEV DIAGNOSTIC] Dirty-schedule coverage incomplete. Elided operations {totalElided:N0}. Elided on fault {elidedOnFault}.");
	Console.WriteLine($"[DEV DIAGNOSTIC] Dirty schedule matched 470 snapshots over 2 seeds, including a fault after clean-span elision and recovery. Elided operations: {totalElided:N0}.");
}

static void CheckAddressFault(ISimulationBackend scalar, CoreChipLibrary library, ChipDescription rom)
{
	// Two ordered arrivals let stock PCG select a valid or invalid raw ROM address.
	var root = WrapBuiltin(rom);
	root.InputPins = root.InputPins.Append(RootPin(1001, rom.InputPins[0].BitCount)).ToArray();
	root.Wires = root.Wires.Append(Wire(1001, 1001, 1, rom.InputPins[0].ID)).ToArray();
	const int seed = 31;
	var options = new SimulationOptions { Seed = seed, StepsPerClockTransition = 11 };
	using var stock = new StockOracle(root, library, seed, 11);
	using var scalarSteps = scalar.CreateInstance(root, library, options);
	using var batch = scalar.CreateInstance(root, library, options);
	SetInputs(0);
	for (int i = 0; i < 4; i++)
	{
		stock.Step();
		scalarSteps.Step();
		batch.Step();
	}

	SetInputs(256);
	int completed = 0;
	for (; completed < 32; completed++)
	{
		Exception oracleFault = Observe(stock.Step);
		Exception scalarFault = Observe(() => scalarSteps.Step());
		if (oracleFault?.GetType() != scalarFault?.GetType())
			throw new Exception("[DEV DIAGNOSTIC] Scalar and stock faulted on different frames.");
		if (oracleFault is IndexOutOfRangeException) break;
		if (oracleFault != null) throw oracleFault;
	}
	var before = batch.GetMetrics();
	if (completed == 0 || completed == 32 || Observe(() => batch.StepBatch(32)) is not IndexOutOfRangeException)
		throw new Exception($"[DEV DIAGNOSTIC] Expected ROM fault inside a multi-frame request after successful frames, got {completed}.");
	var after = batch.GetMetrics();
	long nativeCalls = after.NativeBatches - before.NativeBatches;
	if (nativeCalls < 1 || nativeCalls > completed + 1 || after.NativeSteps - before.NativeSteps != completed)
		throw new Exception("[DEV DIAGNOSTIC] Wrong native call or completed-frame count after a multi-frame request fault.");
	Compare("multi-frame ROM fault");
	SetInputs(0);
	for (int i = 0; i < 205; i++)
	{
		stock.Step();
		scalarSteps.Step();
	}
	batch.StepBatch(205);
	Compare("multi-frame ROM recovery");
	Console.WriteLine($"[DEV DIAGNOSTIC] ROM fault after {completed} completed frames preserves partial state and recovers across reorders.");

	void SetInputs(uint secondAddress)
	{
		stock.SetInput(0, 0);
		stock.SetInput(1, secondAddress);
		foreach (var candidate in new[] { scalarSteps, batch })
		{
			candidate.SetRootInput(0, 0);
			candidate.SetRootInput(1, secondAddress);
		}
	}

	void Compare(string checkpoint)
	{
		var expected = stock.CaptureSnapshot();
		DifferentialRun.AssertMatch(checkpoint, expected, scalarSteps.CaptureSnapshot());
		DifferentialRun.AssertMatch(checkpoint, expected, batch.CaptureSnapshot());
	}
}

static void CheckNativeComponent(ISimulationBackend scalar, CoreChipLibrary library, ChipDescription root)
{
	const int seed = 31;
	const int period = 11;
	ChipType type = library.GetChipDescription(root.SubChips[0].Name).ChipType;
	if (type == ChipType.Rom_256x16)
		root.SubChips[0].InternalData = Enumerable.Range(0, 256).Select(address => (uint)(0x10000 | (address << 8) | (255 - address))).ToArray();
	using var stock = new StockOracle(root, library, seed, period);
	using var candidate = scalar.CreateInstance(root, library, new SimulationOptions { Seed = seed, StepsPerClockTransition = period });
	DifferentialRun.AssertMatch(root.Name, stock.CaptureSnapshot(), candidate.CaptureSnapshot());
	for (int frame = 0; frame < 205; frame++)
	{
		if (type == ChipType.Key)
		{
			uint[] saved = { (frame % 3) switch { 0 => 'A', 1 => '9', _ => 'a' } };
			stock.UpdateMemory(1, saved);
			candidate.TryUpdateSubChipInternalState(1, saved);
		}
		else if (type == ChipType.Pulse && frame == 5)
		{
			uint[] saved = { 2, 0, 0 };
			stock.UpdateMemory(1, saved);
			candidate.TryUpdateSubChipInternalState(1, saved);
		}
		for (int pin = 0; pin < root.InputPins.Length; pin++)
		{
			uint value = type == ChipType.Pulse
				? (frame % 5) switch { 0 => 1u, 1 => 0xffff0001u, 2 => PinState.AllDisconnectedState, _ => 0u }
				: (uint)((frame + pin) & ((1 << (int)root.InputPins[pin].BitCount) - 1));
			if (type == ChipType.dev_Ram_8Bit)
				value = pin switch
				{
					0 => frame % 8 < 2 ? 256u : 7u,
					1 => 0x0012a5c3u,
					2 => frame % 8 != 3 ? 1u : 0u,
					3 => frame % 8 == 5 ? 1u : 0u,
					_ => (uint)(frame % 2)
				};
			stock.SetInput(pin, value);
			candidate.SetRootInput(pin, value);
		}
		ulong keys = frame % 4 < 2 ? 1UL | (1UL << 35) : 0;
		stock.SetKeyboard(keys);
		candidate.Keyboard.SetKeyMask(keys);
		stock.Step();
		candidate.Step();
		DifferentialRun.AssertMatch(root.Name, stock.CaptureSnapshot(), candidate.CaptureSnapshot());
	}
	SimulationMetrics metrics = candidate.GetMetrics();
	if (metrics.NativeSteps != 205 || metrics.RealSteps != metrics.NativeSteps)
		throw new Exception($"[DEV DIAGNOSTIC] {type} did not execute all ordinary and reorder frames natively.");
	Console.WriteLine($"[DEV DIAGNOSTIC] {type} matches stock for 206 snapshots, 205 native frames, zero fallback frames.");
	if (type is ChipType.dev_Ram_8Bit or ChipType.Rom_256x16)
	{
		uint badAddress = type == ChipType.dev_Ram_8Bit ? 257u : 256u;
		SetBoth(0, badAddress);
		if (type == ChipType.dev_Ram_8Bit)
		{
			SetBoth(3, 1);
			SetBoth(4, 1);
		}
		if (Observe(stock.Step) is not IndexOutOfRangeException ||
			Observe(() => candidate.StepBatch(10)) is not IndexOutOfRangeException)
			throw new Exception($"[DEV DIAGNOSTIC] {type} should fault on the raw out-of-range address.");
		DifferentialRun.AssertMatch($"{type} partial fault frame", stock.CaptureSnapshot(), candidate.CaptureSnapshot());
		SetBoth(0, 0);
		stock.Step();
		candidate.Step();
		DifferentialRun.AssertMatch($"{type} resumes after bounds failure", stock.CaptureSnapshot(), candidate.CaptureSnapshot());
		Console.WriteLine($"[DEV DIAGNOSTIC] {type} matched stock fault state and recovery without consuming future frame seeds.");
	}

	void SetBoth(int pin, uint value)
	{
		stock.SetInput(pin, value);
		candidate.SetRootInput(pin, value);
	}
}

static void CheckPersistentCache(ISimulationBackend scalar, CoreChipLibrary library)
{
	string cache = Path.Combine(Path.GetTempPath(), "dls-ir-dev-" + Guid.NewGuid().ToString("N"));
	string entries = Path.Combine(cache, "dls-scalar-ir-v1");
	try
	{
		ChipDescription chip = SelfArrivalCircuit();
		var options = new SimulationOptions { Seed = 7, StepsPerClockTransition = 9, IrCacheDirectory = cache };
		SimulationSnapshot baseline = Run(chip, 0, 1);
		chip.Name = "Same structure in a different project";
		DifferentialRun.AssertMatch("cross-project native artifact", baseline, Run(chip, 1, 0));
		string path = Directory.GetFiles(entries, "*.bin").Single();
		byte[] file = File.ReadAllBytes(path);
		file[^1] ^= 1;
		File.WriteAllBytes(path, file);
		DifferentialRun.AssertMatch("corrupt native artifact recovery", baseline, Run(chip, 0, 1));
		DifferentialRun.AssertMatch("regenerated native artifact", baseline, Run(chip, 1, 0));

		chip.Wires[0] = Wire(1000, 1000, 2000, 2000);
		Run(chip, 0, 1);
		if (Directory.GetFiles(entries, "*.bin").Length != 2)
			throw new Exception("[DEV DIAGNOSTIC] Structural change did not produce a separate native artifact.");
		Console.WriteLine("[DEV DIAGNOSTIC] Native artifact reused across names, regenerated after corruption, and invalidated by a wiring change.");

		SimulationSnapshot Run(ChipDescription root, long hits, long misses)
		{
			using var instance = scalar.CreateInstance(root, library, options);
			instance.SetRootInput(0, 3);
			instance.StepBatch(205);
			SimulationMetrics metrics = instance.GetMetrics();
			if (metrics.IrCacheHits != hits || metrics.IrCacheMisses != misses || metrics.NativeSteps != 205)
				throw new Exception("[DEV DIAGNOSTIC] Unexpected cache or native execution counters.");
			return instance.CaptureSnapshot();
		}
	}
	finally
	{
		if (Directory.Exists(entries))
		{
			foreach (string entry in Directory.GetFiles(entries)) File.Delete(entry);
			Directory.Delete(entries);
		}
		if (Directory.Exists(cache)) Directory.Delete(cache);
	}
}

static void CheckWideFanout()
{
	const int count = 65536;
	var root = new RefSimChip();
	var source = new RefSimPin(1, true, root);
	var target = new RefSimPin(2, false, root) { numInputConnections = count };
	root.InputPins = new[] { source };
	root.OutputPins = new[] { target };
	source.ConnectedTargetPins = Enumerable.Repeat(target, count).ToArray();
	CircuitIr program = CircuitIrCompiler.Compile(root, out _, out _);
	if (program.SlotMeta[0].ConsCount != count || program.ArrivalTargets.Length != count
		|| program.ArrivalTargets.Any(slot => slot != 1))
		throw new Exception("[DEV DIAGNOSTIC] Fanout was truncated or miscompiled.");
}

static void CheckLiveEdits(StockOracle stock, ISimulationInstance candidate, ChipDescription rom)
{
	Advance("before edits");
	Modify(new SimModificationRequest { Kind = SimModificationKind.AddPin, PinId = 2010, IsInputPin = true });
	Modify(new SimModificationRequest { Kind = SimModificationKind.AddSubChip, SubChipId = 2, SubChipDesc = rom, SubChipInternalData = new uint[256] });
	var connect = new SimModificationRequest
	{
		Kind = SimModificationKind.AddConnection, SourcePin = new PinAddress(2010, 2010),
		TargetPin = new PinAddress(2, rom.InputPins[0].ID)
	};
	Modify(connect);
	stock.SetInput(1, 5);
	candidate.SetRootInputByPinId(2010, 5);
	Advance("connected added ROM");
	Modify(new SimModificationRequest
	{
		Kind = SimModificationKind.UpdateInternalState, TargetChipPath = new[] { 2 },
		NewInternalState = Enumerable.Repeat(0xCAFEu, 256).ToArray()
	});
	Advance("live full memory update");
	Modify(new SimModificationRequest { Kind = SimModificationKind.RemoveSubChip, SubChipId = 2 });
	Advance("removed ROM with a surviving inbound edge");
	Modify(new SimModificationRequest { Kind = SimModificationKind.RemovePin, PinId = 1000 });
	Advance("removed first input and preserved remaining input identity");

	void Modify(SimModificationRequest change)
	{
		stock.ApplyModification(change);
		candidate.ApplyModification(change);
		DifferentialRun.AssertMatch(change.Kind.ToString(), stock.CaptureSnapshot(), candidate.CaptureSnapshot());
	}

	void Advance(string name)
	{
		stock.Step();
		candidate.Step();
		DifferentialRun.AssertMatch(name, stock.CaptureSnapshot(), candidate.CaptureSnapshot());
	}
}

static Exception Observe(Action action)
{
	try { action(); return null; }
	catch (Exception error) { return error; }
}

static ChipDescription WrapBuiltin(ChipDescription builtin)
{
	var inputs = builtin.InputPins.Select((p, i) => RootPin(1000 + i, p.BitCount)).ToArray();
	var outputs = builtin.OutputPins.Select((p, i) => RootPin(2000 + i, p.BitCount)).ToArray();
	var wires = builtin.InputPins.Select((p, i) => Wire(inputs[i].ID, inputs[i].ID, 1, p.ID))
		.Concat(builtin.OutputPins.Select((p, i) => Wire(1, p.ID, outputs[i].ID, outputs[i].ID))).ToArray();
	return new ChipDescription
	{
		Name = "Builtin " + builtin.Name, ChipType = ChipType.Custom, InputPins = inputs, OutputPins = outputs,
		SubChips = new[] { Child(builtin.Name, 1, BuiltinChipCatalogue.CreateDefaultInstanceData(builtin.ChipType)) },
		Wires = wires
	};
}

static ChipDescription FeedbackCircuit() => new()
{
	Name = "Feedback and repeated arrival", ChipType = ChipType.Custom,
	InputPins = new[] { RootPin(1000, PinBitCount.Bit1), RootPin(1001, PinBitCount.Bit1) },
	OutputPins = new[] { RootPin(2000, PinBitCount.Bit1) },
	SubChips = new[] { Child("NAND", 1), Child("NAND", 2) },
	Wires = new[]
	{
		Wire(1000, 1000, 1, 0), Wire(1000, 1000, 1, 0),
		Wire(1001, 1001, 2, 0), Wire(2, 2, 1, 1),
		Wire(1, 2, 2, 1), Wire(1, 2, 2000, 2000), Wire(2, 2, 2000, 2000)
	}
};

static PinDescription RootPin(int id, PinBitCount width) => new() { ID = id, BitCount = width };
static ChipDescription SelfArrivalCircuit() => new()
{
	Name = "Repeated self arrival before fanout",
	InputPins = new[] { RootPin(1000, PinBitCount.Bit4) },
	OutputPins = new[] { RootPin(2000, PinBitCount.Bit4) },
	SubChips = Array.Empty<SubChipDescription>(),
	Wires = new[] { Wire(1000, 1000, 1000, 1000), Wire(1000, 1000, 1000, 1000), Wire(1000, 1000, 2000, 2000) }
};

static ChipDescription OutputOverwriteCircuit(ChipDescription nand)
{
	var root = WrapBuiltin(nand);
	root.Name = "Wire arrival overwrites a builtin output before evaluation";
	root.Wires = root.Wires.Append(Wire(1000, 1000, 1, nand.OutputPins[0].ID)).ToArray();
	return root;
}

static SubChipDescription Child(string name, int id, uint[] data = null) =>
	new() { Name = name, ID = id, InternalData = data };
static WireDescription Wire(int from, int source, int to, int target) => new()
{
	SourcePinAddress = new PinAddress(from, source), TargetPinAddress = new PinAddress(to, target)
};
