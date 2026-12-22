# Frontend Optimization V2

Only DevChipInstance, Project and UnityNativeSimBridge changed at runtime. The wire code, native evaluator sources and upstream attribution are preserved. See [qualification](FrontendV2/QUALIFICATION.md).

# Performance Renaissance update

See the [Performance Renaissance record](Renaissance/ENGINEERING.md) for the candidate following v1.1.0. Earlier records below are historical.

# SOURCE_AUDIT.md — Repository & Architecture Audit

Audit conducted against exact pinned upstream revision `7aeb66ddff44f916ff7fafb043ab4476ef4409fe` (`SebLague/Digital-Logic-Sim` 2.1.6) and reference fork `9f9caa2` (`lucasBertola/Digital-Logic-Sim`).

---

## 1. Upstream `SebLague/Digital-Logic-Sim` (v2.1.6) Audit

### 1.1 Code-Driven Unity Architecture
- **Single Scene (`Assets/Build/DLS.unity`)**: Contains only `Camera`, `Main` (`UnityMain`), and `Audio` (`AudioUnity` + `AudioSource`). Zero UGUI prefabs or Inspector-driven circuit objects.
- **4 `.asmdef` Assemblies**:
  1. `DLS.Description` (`Assets/Scripts/Description/`) — Data contracts (`ChipDescription`, `ProjectDescription`, `PinDescription`, `SubChipDescription`, `WireDescription`, `DisplayDescription`, `PinAddress`, `ChipType`, `AppSettings`), `ChipTypeHelper`, `Serializer`, `UnsavedChangeDetector`, vendored `Newtonsoft.Json.dll` (`12.0.301`). Only Unity dependency is `Vector2`, `Color`, `FullScreenMode`, and `Debug.LogError` in `Serializer.cs`.
  2. `Assembly-Seb` (`Assets/Scripts/Seb/`) — Immediate-mode GPU instanced rendering (`Seb.Vis`, `InstancedDrawer` using `ComputeBuffer` + `DrawMeshInstancedIndirect` + `Draw.shader` + custom SDF text renderer `SebText`), input abstraction (`InputHelper`, `IInputSource`, `UnityInputSource`), math/color/string helpers.
  3. `DLS` (`Assets/Scripts/`) — Game state (`Project`, `DevChipInstance`, `ChipLibrary`, `BuiltinChipCreator`, `BuiltinCollectionCreator`), Elements (`DevPinInstance`, `SubChipInstance`, `WireInstance`, `PinInstance`, `DisplayInstance`), Interaction (`ChipInteractionController`, `CameraController`, `UndoController`, `KeyboardShortcuts`), Graphics (`DevSceneDrawer`, `CustomizationSceneDrawer`, `WorldDrawer`, `UIDrawer`, Menus), SaveSystem (`Loader`, `Saver`, `SavePaths`, `DescriptionCreator`, `UpgradeHelper`, `SaveUtils`), Simulation (`Simulator`, `SimChip`, `SimPin`, `PinState`, `SimAudio`, `SimKeyboardHelper`), Audio (`AudioState`, `AudioUnity`).
  4. `DLS.Dev` (`Assets/Dev/`) — Video recording / author dev scratch tools.

### 1.2 Unity & .NET Toolchain Baseline
- `ProjectSettings/ProjectVersion.txt`: `6000.0.46f1 (fb93bc360d3a)`.
- `ProjectSettings/ProjectSettings.asset`:
  - `scriptingBackend.Standalone: 0` (Mono; note public itch/release builds may use IL2CPP — local installed `Digital-Logic-Sim` build ships `GameAssembly.dll`).
  - `apiCompatibilityLevel: 6` (`.NET Standard 2.1`).
  - `gcIncremental: 0` (non-incremental Boehm GC in Mono — stops all threads on collection).
  - `managedStrippingLevel.Standalone: 2`.
- **Unity `com.unity.burst` compatibility**: Burst 1.8.x (e.g., `1.8.19` used in reference, `1.8.31` latest 1.8.x for Unity 6000.0) compiles HPC# (`[BurstCompile]`, unmanaged structs/pointers, `Unity.Burst.Intrinsics.X86.Avx2 / Bmi1 / Bmi2 / Popcnt`, `Unity.Mathematics.math`). Regular Mono `.NET Standard 2.1` lacks `System.Numerics.BitOperations` and `System.Runtime.Intrinsics`.

### 1.3 Upstream Simulation Architecture & Exact Semantics
1. **Object-Graph Interpreter**:
   - `Simulator` holds static globals (`simulationFrame`, `stepsPerClockTransition`, `needsOrderPass`, `canDynamicReorderThisFrame`, `pcg_rngState`, `rng`, `prevRootSimChip`, `modificationQueue`). Not thread-isolated!
   - Every simulation step walks the entire `SimChip` object tree recursively, calling `Sim_PropagateInputs()`, iterating `SubChips` in reverse, calling `ProcessBuiltinChip` or `StepChip` recursively, then `Sim_PropagateOutputs()`. Zero dirty gating — every single gate runs on every step (`O(total_nodes)` per step).
   - `SimPin` allocates `ConnectedTargetPins[]` arrays, mutates via `Array.Resize`, and tracks `lastUpdatedFrameIndex`, `numInputsReceivedThisFrame`, `latestSourceID`, `latestSourceParentChipID`.
2. **Pin State & Floating Signals**:
   - `uint` packed as `(tristateFlags << 16) | bitStates`.
   - New `SimPin` initializes to `PinState.SetAllDisconnected` (`0xFFFF0000` — all 16 tristate bits = 1, bit values = 0).
   - Unconnected pins remain `0xFFFF0000` deterministically (no random floating noise).
   - `Nand` computes `(1 ^ (in0 & in1)) & 1`, ignoring tristate flags (so floating low bit `0` acts as logic `0` and produces driven `1` with `tri = 0`).
   - `TriStateBuffer`: if `FirstBitHigh(enable)`, `out = data.State` (preserves tristate flags); else `0xFFFF0000`.
   - `Pulse`: if `ticksRemaining == 0` and rising edge (`inputHigh && prevInput == 0`), sets `ticksRemaining = duration`. If `ticksRemaining > 0`, decrements and outputs `LogicHigh` (`1`); else if `GetTristateFlags(input) != 0`, outputs `0xFFFF0000`; else `LogicLow` (`0`). Updates `prevInput = inputHigh ? 1u : 0`.
   - `Split_*` and `Merge_*`: preserve per-bit tristate flags. Note pin indices in `BuiltinChipCreator`: `Merge_4To8Bit` maps `InputPins[0]` (`IN B`) to bits `4..7` and `InputPins[1]` (`IN A`) to bits `0..3`; `Split_8To4Bit` maps `OutputPins[0]` (`OUT B`) to bits `4..7` and `OutputPins[1]` (`OUT A`) to bits `0..3`.
3. **Multi-Driver Contention (`SimPin.ReceiveInput`)**:
   - First arrival in `simulationFrame` (`lastUpdatedFrameIndex != simulationFrame`): `State = source.State; set = true`.
   - Subsequent arrivals in same `simulationFrame` (`numInputsReceivedThisFrame > 0`):
     - `OR = source.State | State`, `AND = source.State & State`
     - Unconditionally calls `Simulator.RandomBool()` (`bitsNew = RandomBool() ? OR : AND`)
     - `mask = (ushort)(OR >> 16)` (bits where either source is tristated take `(ushort)OR`)
     - `tristateNew = (ushort)(AND >> 16)` (tristated only if both tristated)
     - `stateNew = (uint)(bitsNew | (tristateNew << 16))`
     - `set = stateNew != State`; updates `latestSourceID` / `latestSourceParentChipID` when `set` is true.
   - Note: `source.State` is NOT overwritten by the merged net state.
4. **Scheduling & Feedback Ordering**:
   - On `needsOrderPass == true`, `StepChipReorder` runs recursive topological sorting per `Custom` chip level:
     - `Sim_PropagateInputs()`, then scans `subChips[0..numRemaining-1]` for the first `Sim_IsReady()` (`numInputsReady == numConnectedInputs`), swaps chosen to `numRemaining - 1`, runs it, calls `Sim_PropagateOutputs()` (which resets `numInputsReady = 0` on the finished child!).
     - Cycle breaking when no chip is ready: `rng.Next(0, numRemaining)`, scanning forward modulo `numRemaining` to skip `BusOrigin` chips if any non-bus chip remains.
   - On `needsOrderPass == false`, `StepChip` loops `i = SubChips.Length - 1` down to `0`. Every 100 steps (`simulationFrame % 100 == 0` before `simulationFrame++`), if `i > 0 && !nextSubChip.Sim_IsReady() && RandomBool()` and `!IsBusOriginType(SubChips[i - 1].ChipType)`, swaps `SubChips[i]` and `SubChips[i - 1]` and executes `SubChips[i - 1]`.
5. **Randomness**:
   - `System.Random` (`Simulator.rng`): (a) `dev_Ram_8Bit` power-on initialization (`256 * 4` bytes via `NextBytes`), (b) per-step PCG reseed `(uint)rng.Next()`, (c) `ChooseNextSubChip` cycle-breaking `rng.Next(0, num)`.
   - `pcg_rngState` (`RandomBool()`): (a) dynamic adjacent swap in `StepChip`, (b) multi-driver `SimPin.ReceiveInput` arrivals.
6. **Native Stateful Builtins**:
   - `Clock`: `high = stepsPerClockTransition != 0 && ((simulationFrame / stepsPerClockTransition) & 1) == 0` (evaluated AFTER `simulationFrame++`).
   - `dev_Ram_8Bit`: 256 words + `InternalState[256]` prevClock. Rising edge resets `[0..255]` if `reset` high, else writes `GetBitStates(dataPin)` at `GetBitStates(addressPin)` if `writeEnable` high. Outputs `(ushort)InternalState[GetBitStates(addressPin)]` (note: power-on random 32-bit values expose random 16-bit low halves!).
   - `Rom_256x16`: Outputs `OUT B` (`(data >> 8) & 0xFF`) and `OUT A` (`data & 0xFF`).
   - `DisplayRGB` / `DisplayDot`: 513 words (`[0..255]` front buffer, `[256..511]` back buffer, `[512]` prevClock). Rising clock edge handles reset/write into back buffer, and `if (refresh)` (independent `if`, can combine with reset/write!) copies back buffer to front buffer. Outputs current front-buffer pixel at `addressPin`.
   - `Key`: `SimKeyboardHelper.KeyIsHeld((char)InternalState[0])` checks `HashSet<char>` under a `lock` every step! Refreshed on main thread for `A-Z`, `0-9` when no Ctrl/Shift/Alt modifiers are held.
   - `Buzzer`: Calls `audioState.RegisterNote(GetBitStates(pitch), GetBitStates(vol))` every step; `UpdateAudioState()` calls `NotifyAllNotesRegistered(deltaTime)` via `Stopwatch`.
7. **Persistence & Threading**:
   - `SavePaths.AllData`: `TestData/` in Editor, `Application.persistentDataPath` in Build.
   - `Project.SimThread`: runs continuously with `Thread.SpinWait(10)` pacing toward `targetTicksPerSecond`, draining `modificationQueue` at top of loop and syncing `ViewedChip.UpdateStateFromSim(...)` when `mainThreadFrameCount` advances (lock-free racy read with swallowed exceptions).

---

## 2. Reference Fork (`lucasBertola/Digital-Logic-Sim`) Audit

### 2.1 High-Value Performance Engineering Techniques
- **Flat Compiled Program (`SimProgram`)**: Compiles hierarchical `SimChip` tree once into contiguous arrays (`sType`, `sIn0`, `sIn1`, `sOut0`, `states[]`, CSR consumer lists) reordered in topological schedule order, renumbering slots in first-touch order for sequential memory access.
- **Single-Driver Slot Aliasing**: Eliminates copy overhead across `Custom` chip boundaries for 1-driver wires.
- **Hierarchical Dirty Bitsets (`dirty` + `dirtyTop`)**: Scans only active gates via lowest-set-bit extraction (`tzcnt` in Burst, De Bruijn in Mono).
- **NAND Controlling-Value Wake-up Filter**: Avoids waking a `NAND` consumer if its other input is driven `0` and its output is already `1`.
- **Safe Idle-Step Skipping & Adaptive Batching**: Skips spans when `dirty == 0`, root inputs/ROM/keys are unchanged, no buzzer is active, and no clock transition is due (`period - frame % period - 1`).
- **Unity Burst Kernel (`SimKernel` via Burst 1.8.19)**: Runs hot gate loop and batched loop in unmanaged pinned memory (`StepCtx`), keeping `Step` off the Mono JIT/GC.
- **GC Stall Elimination**: Eliminates per-frame JSON serialization in `IsChipDirty` UI checks (in Mono non-incremental GC, `~60 GC/s` stalled the sim thread).

### 2.2 Semantic Divergences & Non-Stock Features (MUST NOT Adopt Uncritically)
1. **Floating-Pin Semantics Changed**: Converted unconnected pins to quiet `LogicLow` (`0`) and made floating lines generate random 16-bit noise (`Noisy()` / `NoisePeriod = 1024`) on logic reads. *Stock 2.1.6 keeps unconnected/floating lines deterministically at `0xFFFF0000` (`tri=1, bit=0`).*
2. **Multi-Driver Merge Semantics Changed**: Changed `Merge` to write net values back into floating driver pins, omitted `RandomBool()` consumption when `conflict == 0`, and moved merges strictly pre-owner/post-owner without handling feedback-straddling arrivals.
3. **Behavioral Circuit Substitution (`RUN FAST`)**: Replaces user sub-modules with synthesized `LutModel` truth tables and `FastModel` register/counter/RAM behavioral templates (eliminating internal gate-level timing/glitches and changing latency). *Forbidden in our default compatibility-preserving backend.*
4. **Non-Stock Builtins & Save-Format Extensions**: Added `Vcc`, `Gnd`, `Ram65536`, `LcdSt7920`, `LcdDem122032`, `ChipDescription.MemoryState`, `PinDescription.InputState`, `LayoutCol/Row`, `ShowLabel`, removed `ViewMode`. *Must not alter stock 2.1.6 project compatibility or require modifying user projects.*
5. **Layout & Cache Costs in `SimKernel`**: `SimProgram` still scatters `10+` separate arrays (`sType`, `sIn0`, `sIn1`, `sOut0`, `sOut1`, `sCanon`, `slotConsPos`, `slotConsOther`, `slotConsOut`, `dirty`, `dirtyTop`), causing multiple cache-line misses per gate evaluation, and relies on per-gate scalar dispatch without SIMD lane packing or cache-line coalesced `IrGateHot` / `IrConsumerEdge` structures.

## 3. December 2026 development audit

- The Unity boundary audit found enum comparisons, assignment and Screen API conversions, two wire array boundaries, and mixed vector and color expressions. Console logging supplies the standalone fallback. The Unity frontend installs its logging adapter before loading settings.
- Executing the byte-identical stock simulator exposed three initial reference differences. A short memory copy throws in stock and preserves existing memory, the key chip reads the saved character without normalizing its case, and buzzer gain is sensitive to float evaluation order. Both candidates now match the recorded stock checks.
- Duplicate or agreeing drivers still make later arrivals advance PCG. An apparently idle step always reseeds PCG from System.Random and can also consume PCG through scheduling or propagation. The managed baseline retains all arrivals and schedules every frame.
- CC56785's external PR is a useful locality and startup study. Its classification and binary table paths are documented in DESIGN_DECISIONS.md and OPTIMIZATION_ROADMAP.md. The source was reviewed without integrating modifications into the upstream oracle. [PR #507 source changes](https://github.com/SebLague/Digital-Logic-Sim/pull/507/files)

## 4. Managed performance audit

- EventPipe profiles of ALU-8, DISP-7 and MEM-256 put most managed samples in traversal with inlined propagation and operation dispatch. The reference tree loop similarly dominates reference samples. Profiles do not isolate each inlined operation, so paired implementation changes were used to establish the cost of the slot access path and hierarchical traversal.
- The exact schedule is replayable between stock dynamic-reorder epochs. Rebuilding on a swap or full reorder is required. A memory-only edit can change arena data without requesting a full order pass. The replay is reconstructed from the current order in that case.
- Pure builtin skipping is safe only when sampled input slots and existing output values have not been altered since evaluation. A wire can target a builtin output, so dirty marking covers those writes too. Metadata updates and PCG consumption remain distinct from data changes.
- MEM-256's measured switching run consumed 255 PCG draws per real frame. RAM-sync consumed 2,040 per frame. These counts remain unchanged after gate evaluation gating. BuzzTest exercises a side-effecting builtin and executes its audio registration each time.
- The managed replay format remains process-local. Persistent structural layouts and a future native engine have separate equivalence and ABI requirements.

## 5. Ordered propagation versus gate count

The 68.08× MEM-256 gate-evaluation reduction compares the original full-evaluation IR to the retained managed pass. The roughly 1.44× throughput change is cumulative across arrays, schedule replay and dirty tracking. The dirty-tracking change alone moved the paired MEM-256 median from 6,769 to 7,564 SPS.

In an instrumented retained build, sampled stacks attributed 80.5% of weighted stepping time to Propagate and 17.1% to ExecuteSchedule. Named Evaluate accounted for about 0.3%. Inlining and instrumentation change attribution, so the percentages are diagnostic rather than an additive decomposition of individual costs. Ordered propagation retains pin reads and writes, source metadata and readiness updates at every event. MEM-256 still consumes 255 PCG draws per frame at the tested workload. The instrumentation did not isolate PCG or dirty bit operations enough to estimate separate uninstrumented cycle shares.

The native route program groups the same ordered arrivals by stock propagation point. Most successful improvement came from avoiding empty-source traversal and replay overhead. No Boolean computation tables or benchmark workload names determine eligibility. Stateful builtin fallback remains in effect, and BuzzTest exercises managed audio on every frame.

## 6. Native stateful operations

The stock evaluator uses packed pin values for PULSE, casts the KEY code to a UTF-16 character, treats RAM word 256 as both the clock latch and an addressable word, and bounds ROM reads by its loaded array. The scalar port preserves these behaviors. Directed diagnostics cover held-high and disconnected pulses, key masks and key-code edits, RAM writes and reset, ROM byte order, and full partial-frame state and recovery after out-of-range reads. The original simulator remains the comparison oracle.

## Addressed-memory batch investigation

The native scalar kernel already stops at the first address fault and returns the entered frame index, completed-frame count, PCG state and memory changes. The .NET caller can commit exactly that many frame seeds, including the faulting frame, and leave later seeds for a retry. The untouched stock simulator is still the oracle. Its diagnostic adapter now reconstructs the PCG draw count even when an entered frame throws.

## Native reorder parity

The retained host tree walk handled initial, edit-triggered and periodic passes because ordinary replay has no readiness-based selection. Full order discovery and periodic adjacent swaps now share the native evaluator and its ordered arrivals. The .NET host performs each required System.Random draw against the same instance at the original point. The pinned simulator, qualification rules and original CPU projects remain preserved.


## Builtins, audio and work elimination

The pinned catalogue has 30 entries. There are no VCC/GND names or primitive cases. Buzzer uses raw low-16-bit pitch and volume, including the partial registration before an out-of-range pitch faults. DOT and RGB expose frame-ordered front/back buffers and raw word aliases. Full details and limitations are in BUILTIN_COMPATIBILITY.md.

A captured SUBLEQ native frame delivered 18,744 route arrivals. These include 16,604 single-driver input arrivals and 2,076 single-driver non-input arrivals. Sixty-four arrivals reached 16 multi-driver targets. Every route still has to deliver its stock event. The single-driver work is an opportunity to avoid only redundant state reads and stores.

Verilator's dependency partitioning and static region ordering are a useful way to structure a compilation experiment. DLS regions need an explicit proof for packed floating values, exact arrival positions, ready-state history, faults and inspection state before they can omit work. [Verilator internals](https://github.com/verilator/verilator/blob/master/docs/internals.rst)

Thorium publishes distinct compiler profiles and uses PGO and ThinLTO. DLS can apply the same separation of training workloads and held-out checks, with its own portable and Zen 3 flags. [Thorium](https://thorium.rocks/)

## Fixed-schedule dirty groups

The planner accepts spans containing only pure builtin evaluations and single-arrival routes. Its dependency set includes route sources and destinations and every builtin pin. External input injection and all native signal changes participate in invalidation. No PCG merge, memory, audio, order change or clock computation is in an elidable span. The same order and deferred-arrival metadata apply on export and to a partially faulted frame.
