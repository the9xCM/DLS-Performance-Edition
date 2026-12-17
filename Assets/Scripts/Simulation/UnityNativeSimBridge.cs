#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using DLS.Core.Persistence;
using DLS.Core.Platform;
using DLS.Core.Simulation;
using DLS.Core.Simulation.Backends;
using DLS.Description;
using DLS.Game;
using DLS.SaveSystem;
using UnityEngine;
using Debug = UnityEngine.Debug;
using UnitySimAudio = DLS.Simulation.SimAudio;

namespace DLS.Simulation
{
	/// <summary>
	/// Thread-safe bridge connecting DLS v2.1.6's Unity frontend (Project, SimChip, SimPin, SimAudio)
	/// with DLS.Core's ISimulationInstance (NativeScalarBackend / CompactIrManagedBackend).
	/// </summary>
	public static class UnityNativeSimBridge
	{
		static readonly object _syncLock = new();
		static readonly Stopwatch _metricsClock = Stopwatch.StartNew();
		static UnitySimAudio _publishedAudio;

		static ISimulationBackend _backend;
		static ISimulationInstance _instance;
		static SimChip _boundRootSimChip;
		static long _instanceGeneration;

		// Explicit fault/halt state: if live topology or memory synchronization fails,
		// simulation halts rather than wiping runtime state or falling back to a stale SimChip tree.
		static bool _simulationHalted;
		static string _haltReason;
		static bool _loggedHaltNotice;

		static double _lastMetricsLogTime;

		// Cached presentation bindings: viewed chip, its immediate children, and embedded display leaves.
		static SimChip _cachedViewedSimChip;
		static readonly List<(SimChip chip, SimPin[] pins, VisualChipReadback readback)> _visualBindings = new();
		static long _visualTicks;
		static int _visualFrames;
		static double _lastVisualLogTime;
		static string _lastVisualError;

		// Generation-stamped Main-thread -> Sim-thread queue for live internal memory edits (Key, Pulse, ROM, LED)
		static readonly ConcurrentQueue<(long generation, int subChipId, uint[] data)> _pendingMemoryUpdates = new();

		public static bool IsSimulationHalted
		{
			get
			{
				lock (_syncLock) { return _simulationHalted; }
			}
		}

		public static string HaltReason
		{
			get
			{
				lock (_syncLock) { return _haltReason; }
			}
		}

		static ISimulationBackend GetBackend()
		{
			if (_backend != null) return _backend;
			var native = new NativeScalarBackend();
			_backend = native.IsAvailable ? native : new CompactIrManagedBackend();
			Debug.Log($"[DLS Native Bridge] Selected backend: {_backend.Name} (NativeAvailable={native.IsAvailable})");
			return _backend;
		}

		/// <summary>
		/// Initializes a fresh simulation instance from the live in-memory DevChipInstance
		/// and ChipLibrary (never from stale LastSavedDescription or persistent disk IR cache).
		/// </summary>
		public static void InitializeFromLiveDevChip(
			DevChipInstance devChip,
			ChipLibrary unityLibrary,
			SimChip rootSimChip,
			int stepsPerClockTransition,
			int? seed = null)
		{
			lock (_syncLock)
			{
				DisposeInstanceUnsafe();

				if (devChip == null || rootSimChip == null || unityLibrary == null)
					return;

				ChipDescription liveRootDesc = DescriptionCreator.CreateChipDescription(devChip);
				CoreChipLibrary coreLib = BuildCoreChipLibrary(unityLibrary);

				var options = new SimulationOptions
				{
					Seed = seed ?? Environment.TickCount,
					StepsPerClockTransition = stepsPerClockTransition,
					EnableAudio = true,
					StrictPrngParity = true,
					IrCacheDirectory = null
				};

				_instance = GetBackend().CreateInstance(liveRootDesc, coreLib, options);
				_boundRootSimChip = rootSimChip;
				_cachedViewedSimChip = null;
				_visualBindings.Clear();


				SimulationMetrics m = _instance.GetMetrics();
				Debug.Log($"[DLS Native Bridge] Compiled live circuit '{liveRootDesc.Name}': Backend={m.BackendKind}, Gates={m.GateCount}, Slots={m.SlotCount}, Edges={m.ConsumerEdgeCount}, CompileMs={m.CompileTimeMs:F2}");
			}
		}

		static CoreChipLibrary BuildCoreChipLibrary(ChipLibrary unityLibrary)
		{
			string[] customNames = unityLibrary.GetAllCustomChipNames() ?? Array.Empty<string>();
			var customChips = new List<ChipDescription>(customNames.Length);
			var customNameSet = new HashSet<string>(ChipDescription.NameComparer);

			for (int i = 0; i < customNames.Length; i++)
			{
				if (unityLibrary.TryGetChipDescription(customNames[i], out ChipDescription desc))
				{
					customChips.Add(desc);
					customNameSet.Add(desc.Name);
				}
			}

			ChipDescription[] builtinChips = BuiltinChipCatalogue.CreateAllBuiltinChipDescriptions()
				.Where(b => !customNameSet.Contains(b.Name))
				.ToArray();

			return new CoreChipLibrary(customChips.ToArray(), builtinChips);
		}

		/// <summary>
		/// Queues a live internal-state edit (Key binding, Pulse width, ROM contents, LED colour)
		/// stamped with the current instance generation so stale edits cannot leak across circuit loads.
		/// </summary>
		public static void EnqueueSubChipInternalStateUpdate(int subChipId, uint[] data)
		{
			if (data == null) return;
			lock (_syncLock)
			{
				if (_instance == null || _simulationHalted) return;
				_pendingMemoryUpdates.Enqueue((_instanceGeneration, subChipId, (uint[])data.Clone()));
			}
		}

		static bool DrainPendingMemoryUpdatesUnsafe()
		{
			if (_instance == null) return false;

			while (_pendingMemoryUpdates.TryDequeue(out var update))
			{
				if (update.generation != _instanceGeneration)
					continue;

				try
				{
					if (!_instance.TryUpdateSubChipInternalState(update.subChipId, update.data))
					{
						HaltSimulationUnsafe($"TryUpdateSubChipInternalState returned false for subchip ID={update.subChipId}. Reload or reset the circuit to resynchronize.");
						return false;
					}
				}
				catch (Exception ex)
				{
					HaltSimulationUnsafe($"TryUpdateSubChipInternalState failed for subchip ID={update.subChipId}: {ex.Message}. Reload or reset the circuit to resynchronize.");
					return false;
				}
			}

			return true;
		}

		/// <summary>
		/// Called on the Sim Thread inside Simulator.ApplyModifications().
		/// Applies structural edits incrementally (preserving simulation frame, PRNG state,
		/// and existing memories). If path resolution or ApplyModification fails, halts simulation
		/// explicitly rather than wiping a running CPU or resuming stale stock state.
		/// </summary>
		public static void ForwardModification(
			SimChip modifyTarget,
			SimModificationKind kind,
			ChipDescription subChipDesc = default,
			int subChipId = 0,
			uint[] subChipInternalData = null,
			PinAddress sourcePin = default,
			PinAddress targetPin = default,
			int pinId = 0,
			bool isInputPin = false)
		{
			lock (_syncLock)
			{
				if (_simulationHalted || _instance == null || _boundRootSimChip == null)
					return;

				if (!DrainPendingMemoryUpdatesUnsafe())
					return;

				int[] path = FindChipPath(_boundRootSimChip, modifyTarget);
				if (path == null)
				{
					HaltSimulationUnsafe($"Target SimChip (ID={modifyTarget?.ID}) could not be resolved in rootSimChip during {kind}. Reset/reload circuit to continue.");
					return;
				}

				try
				{
					var req = new SimModificationRequest
					{
						Kind = kind,
						TargetChipPath = path,
						SubChipDesc = subChipDesc,
						SubChipId = subChipId,
						SubChipInternalData = subChipInternalData,
						SourcePin = sourcePin,
						TargetPin = targetPin,
						PinId = pinId,
						IsInputPin = isInputPin
					};

					_instance.ApplyModification(in req);
					_cachedViewedSimChip = null;
					_visualBindings.Clear();

				}
				catch (Exception ex)
				{
					HaltSimulationUnsafe($"ApplyModification({kind}) failed: {ex.Message}. Reset/reload circuit to continue.");
				}
			}
		}

		static void HaltSimulationUnsafe(string reason)
		{
			_simulationHalted = true;
			_haltReason = reason;
			_loggedHaltNotice = false;
			_instance?.Dispose();
			_instance = null;
			_cachedViewedSimChip = null;
			_visualBindings.Clear();
			while (_pendingMemoryUpdates.TryDequeue(out _)) { }
			Debug.LogError($"[DLS Native Bridge] SIMULATION HALTED: {reason}");
		}

		static int[] FindChipPath(SimChip current, SimChip target)
		{
			if (current == null || target == null) return null;
			if (current == target) return Array.Empty<int>();
			var path = new List<int>();
			return FindChipPathRecursive(current, target, path) ? path.ToArray() : null;
		}

		static bool FindChipPathRecursive(SimChip current, SimChip target, List<int> path)
		{
			for (int i = 0; i < current.SubChips.Length; i++)
			{
				SimChip child = current.SubChips[i];
				path.Add(child.ID);
				if (child == target || FindChipPathRecursive(child, target, path))
					return true;
				path.RemoveAt(path.Count - 1);
			}
			return false;
		}

		/// <summary>
		/// Lock-free atomic keyboard update called on the Main Thread after SimKeyboardHelper.RefreshInputState().
		/// </summary>
		public static void SyncKeyboardFromMainThread()
		{
			ISimulationInstance inst = _instance;
			if (inst == null) return;

			ulong mask = 0;
			foreach (KeyCode key in SimKeyboardHelper.ValidInputKeys)
			{
				if (SimKeyboardHelper.KeyIsHeld(char.ToUpper((char)key)))
				{
					int bit = AtomicKeyboardState.KeyCharToBitIndex((char)key);
					if (bit >= 0) mask |= 1UL << bit;
				}
			}
			inst.Keyboard.SetKeyMask(mask);
		}

		/// <summary>
		/// Steps the simulation (called from SimThread or Debug_RunMainThreadSimStep).
		/// Never falls back to the stale stock SimChip tree once bound or halted.
		/// </summary>
		public static int StepSimulation(SimChip rootSimChip, DevPinInstance[] inputPins, UnitySimAudio unityAudio, int stepsToRun = 1)
		{
			lock (_syncLock)
			{
				if (_simulationHalted)
				{
					if (!_loggedHaltNotice)
					{
						_loggedHaltNotice = true;
						Debug.LogWarning($"[DLS Native Bridge] Simulation remains halted until circuit reset/reload: {_haltReason}");
					}
					return 0;
				}

				if (_instance == null || rootSimChip != _boundRootSimChip)
					return 0;

				if (!DrainPendingMemoryUpdatesUnsafe())
					return 0;

				_instance.SetStepsPerClockTransition(Simulator.stepsPerClockTransition);

				// Root DevPinInstance addresses store the dev pin's ID in PinOwnerID (matching SimChip.GetSimPinFromAddress)
				for (int i = 0; i < inputPins.Length; i++)
				{
					DevPinInstance input = inputPins[i];
					uint playerState = input.Pin.PlayerInputState;
					input.Pin.State = playerState;
					_instance.SetRootInputByPinId(input.Pin.Address.PinOwnerID, playerState);
				}

				BatchStepResult steps = _instance.StepBatch(stepsToRun);
				Simulator.simulationFrame = _instance.SimulationFrame;

				PublishAudioUnsafe(unityAudio);

				double now = _metricsClock.Elapsed.TotalSeconds;
				if (now - _lastMetricsLogTime >= 5.0)
				{
					_lastMetricsLogTime = now;
					SimulationMetrics m = _instance.GetMetrics();
					Debug.Log(FormattableString.Invariant($"[DLS Native Metrics] TimeS={now:F6}, Backend={m.BackendKind}, NativeSteps={m.NativeSteps}, NativeBatches={m.NativeBatches}, TotalSteps={m.TotalSteps}, IdleSkipped={m.IdleSkippedSteps}, GateEvals={m.GateEvaluations}"));
				}
				return steps.RealSteps;
			}
		}

		public static void UpdateAudioWhilePaused(UnitySimAudio unityAudio)
		{
			lock (_syncLock)
			{
				if (_instance == null) return;
				_instance.UpdateAudioWhilePaused();
				PublishAudioUnsafe(unityAudio);
			}
		}

		static void PublishAudioUnsafe(UnitySimAudio unityAudio)
		{
			var audio = _instance.Audio;
			bool active = audio.HasInput || audio.IsSmoothing;
			if (_publishedAudio != null && (!active || unityAudio != _publishedAudio))
				ClearPublishedAudioUnsafe();
			if (active && unityAudio != null)
			{
				Array.Copy(audio.targetAmplitudesPerFreq, unityAudio.targetAmplitudesPerFreq, UnitySimAudio.freqCount);
				_publishedAudio = unityAudio;
			}
		}

		static void ClearPublishedAudioUnsafe()
		{
			if (_publishedAudio == null) return;
			Array.Clear(_publishedAudio.targetAmplitudesPerFreq, 0, UnitySimAudio.freqCount);
			_publishedAudio = null;
		}

		/// <summary>Copies actual resolved IR states, including embedded display inputs, without diagnostic snapshots.</summary>
		public static void SyncVisualStateToSimChip(SimChip viewedSimChip)
		{
			lock (_syncLock)
			{
				if (_simulationHalted || _instance == null || _boundRootSimChip == null || viewedSimChip == null) return;
				long start = Stopwatch.GetTimestamp();
				try
				{
					if (_cachedViewedSimChip != viewedSimChip || _visualBindings.Count == 0)
						BuildVisualBindingsUnsafe(viewedSimChip);
					if (!RefreshVisualBindingsUnsafe())
					{
						BuildVisualBindingsUnsafe(viewedSimChip);
						if (!RefreshVisualBindingsUnsafe()) throw new InvalidOperationException("Visual layout changed during readback.");
					}
					_lastVisualError = null;
				}
				catch (Exception ex)
				{
					_cachedViewedSimChip = null;
					_visualBindings.Clear();
					if (_lastVisualError != ex.Message)
					{
						_lastVisualError = ex.Message;
						Debug.LogError("[DLS Visual Readback] Failed; visuals may be stale: " + ex);
					}
				}
				_visualTicks += Stopwatch.GetTimestamp() - start;
				_visualFrames++;
			double now = _metricsClock.Elapsed.TotalSeconds;
				if (now - _lastVisualLogTime >= 5.0)
				{
					double ms = _visualTicks * 1000.0 / Stopwatch.Frequency;
					Debug.Log($"[DLS Visual Metrics] Frames={_visualFrames}, BoundChips={_visualBindings.Count}, TotalMs={ms:F3}, AvgMs={ms / _visualFrames:F3}, Readback=DirectIR");
					_lastVisualLogTime = now;
					_visualTicks = 0;
					_visualFrames = 0;
				}
			}
		}

		static bool RefreshVisualBindingsUnsafe()
		{
			// Refresh every buffer before publishing any values, so an invalidated layout cannot mix generations.
			foreach (var entry in _visualBindings)
				if (!entry.readback.Refresh()) return false;
			foreach (var entry in _visualBindings)
			{
				for (int i = 0; i < entry.pins.Length; i++)
				{
					SimPin pin = entry.pins[i];
					pin.State = entry.readback.States[i];
					pin.latestSourceID = entry.readback.LatestSourceIds[i];
					pin.latestSourceParentChipID = entry.readback.LatestSourceOwnerIds[i];
				}
				Array.Copy(entry.readback.Memory, entry.chip.InternalState, entry.readback.Memory.Length);
			}
			return true;
		}

		static void BuildVisualBindingsUnsafe(SimChip viewed)
		{
			_visualBindings.Clear();
			_cachedViewedSimChip = null;
			int[] initial = FindChipPath(_boundRootSimChip, viewed);
			if (initial == null) throw new InvalidOperationException("Viewed chip is not in the active root.");
			var path = new List<int>(initial);
			void Bind(SimChip chip)
			{
				var pins = new SimPin[chip.InputPins.Length + chip.OutputPins.Length];
				Array.Copy(chip.InputPins, 0, pins, 0, chip.InputPins.Length);
				Array.Copy(chip.OutputPins, 0, pins, chip.InputPins.Length, chip.OutputPins.Length);
				var readback = VisualChipReadback.Bind(_instance, path.ToArray(),
					Array.ConvertAll(chip.InputPins, p => p.ID), Array.ConvertAll(chip.OutputPins, p => p.ID), chip.InternalState.Length);
				_visualBindings.Add((chip, pins, readback));
			}
			void BindEmbeddedDisplays(SimChip parent)
			{
				foreach (SimChip child in parent.SubChips)
				{
					path.Add(child.ID);
					if (child.ChipType is ChipType.SevenSegmentDisplay or ChipType.DisplayLED or ChipType.DisplayRGB or ChipType.DisplayDot)
						Bind(child);
					else if (!child.IsBuiltin) BindEmbeddedDisplays(child);
					path.RemoveAt(path.Count - 1);
				}
			}
			Bind(viewed);
			foreach (SimChip child in viewed.SubChips)
			{
				path.Add(child.ID);
				Bind(child);
				if (!child.IsBuiltin) BindEmbeddedDisplays(child);
				path.RemoveAt(path.Count - 1);
			}
			_cachedViewedSimChip = viewed;
		}

		public static bool TryGetMetrics(out SimulationMetrics metrics)
		{
			lock (_syncLock)
			{
				if (_instance == null)
				{
					metrics = default;
					return false;
				}
				metrics = _instance.GetMetrics();
				return true;
			}
		}

		public static void DisposeInstance()
		{
			lock (_syncLock)
			{
				DisposeInstanceUnsafe();
			}
		}

		static void DisposeInstanceUnsafe()
		{
			ClearPublishedAudioUnsafe();
			_instanceGeneration++;
			_instance?.Dispose();
			_instance = null;
			_boundRootSimChip = null;
			_simulationHalted = false;
			_haltReason = null;
			_loggedHaltNotice = false;
			_cachedViewedSimChip = null;
			_visualBindings.Clear();
			while (_pendingMemoryUpdates.TryDequeue(out _)) { }
		}
	}
}
#endif

