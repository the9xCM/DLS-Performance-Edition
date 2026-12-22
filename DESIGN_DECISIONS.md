# Frontend Optimization V2

The simulation worker binds editor pins per layout, reuses pacing timestamps and owns the memory queue with the existing lock. See [profiling](FrontendV2/PROFILING.md).

# Performance Renaissance update

See the [Performance Renaissance record](Renaissance/ENGINEERING.md) for the candidate following v1.1.0. Earlier records below are historical.

# DESIGN_DECISIONS.md — DLS Performance Edition

## D1. Clean Separation of Concerns (4-Layer Architecture)
Exploiting upstream DLS's code-driven architecture (`UnityMain` + `AudioUnity` only in `DLS.unity`), we split the system into strictly decoupled layers:
1. **Circuit Description & Serialization (`DLS.Description`)**:
   - Replaces direct `UnityEngine.Vector2` / `UnityEngine.Color` / `FullScreenMode` fields with zero-dependency blittable structs `DlsVector2`, `DlsColor`, and `DlsFullScreenMode` whose JSON serialization (`{"x":..,"y":..}`, `{"r":..,"g":..,"b":..,"a":1}`, integer enum) is **byte-for-byte compatible** with stock DLS 2.1.6.
   - Inside Unity builds (`#if UNITY_5_3_OR_NEWER`), implicit conversions between `DlsVector2`/`UnityEngine.Vector2` and `DlsColor`/`UnityEngine.Color` preserve source compatibility for existing rendering/UI code.
2. **Platform Services & Persistence (`DLS.Core.Platform`, `DLS.Core.Persistence`)**:
   - `IStoragePaths` / `IsolatedStoragePaths`: Prevents headless tests, diagnostics, and benchmarks from ever touching user projects in `%USERPROFILE%\AppData\LocalLow\SebastianLague\Digital-Logic-Sim`.
   - `IKeyboardStateProvider` / `AtomicKeyboardState`: Replaces `SimKeyboardHelper`'s per-step `lock(KeyLookup)` + `UnityEngine.KeyCode` dependency with a lock-free `ulong` bitmask snapshot (`A-Z`, `0-9`, plus virtual key injection).
   - `IRandomSource`: Supports unseeded `System.Random` (runtime) and deterministic seeded PRNG (`SeededRandomSource`) + `Pcg32` for reproducible differential testing.
   - `ILogger` & `IAudioSink`: Abstract Unity `Debug.Log` and `AudioUnity` dependencies.
3. **Simulation Core & Backend Abstraction (`DLS.Core.Simulation`)**:
   - `ISimulationBackend` / `ISimulationInstance` decouple circuit compilation, stepping, pin/memory inspection, live editing (`SimModification`), and snapshotting from the frontend.
   - Multiple interchangeable backends share the same differential snapshot contract (`SimulationSnapshot`).
4. **Frontend (`Assets/Scripts/Game`, `Assets/Scripts/Graphics`, `Assets/Scripts/Seb`)**:
   - Consumes `DLS.Core` and `DLS.Description` while retaining full UI, immediate-mode `SebVis` rendering, and Unity audio behavior.

## D2. Toolchain & Unity Compatibility Strategy
- **Core Compatibility Constraint**: Shared core libraries (`Dls.Core`) are explicitly compiled as **`netstandard2.1` with `<LangVersion>9.0</LangVersion>` and `<AllowUnsafeCode>true</AllowUnsafeCode>`** using the offline vendored `Newtonsoft.Json.dll` (`12.0.301`), matching Unity `6000.0.46f1`.
- **SIMD / Native Execution Without Breaking Unity Mono**:
  - Unity Mono (`netstandard2.1`) lacks `System.Runtime.Intrinsics` and `System.Numerics.BitOperations`.
  - Rather than using `.NET 10`-only intrinsics in `Dls.Core`, hardware acceleration (AVX2, BMI1 `tzcnt`/`blsr`, BMI2, POPCNT) targets:
    1. **Native x86-64 Zen 3 C Kernel (`native/dls_sim_native.c` -> `dls_sim_native.dll`)** compiled with `-O3 -march=znver3 -mavx2 -mbmi -mbmi2 -mpopcnt`, invoked via a single P/Invoke pointer (`IrNativeContext*`) from **both** standalone `.NET` and Unity Windows x64!
    2. **Unity Burst Kernel (`Assets/Scripts/Simulation/Burst/BurstIrKernel.cs`)** guarded by `#if UNITY_BURST`, operating on the exact same unmanaged `IrNativeContext*` memory layout using `Unity.Burst.Intrinsics.X86`.

## D3. Managed IR baseline and draft ABI

The compiler emits an indexed chip hierarchy, 16-byte gate records, a 12-byte per-slot arrival span with signed 32-bit offset and count, and an ordered array of target slot IDs. Each pin owns a distinct slot. Live state includes per-pin arrival counts, winning sources, readiness, mutable child order and a separate memory arena. Schedule selection happens during real execution. Topology edits compile from the current graph instead of rerunning power-on initialization. The snapshot adapter synchronizes the edit graph with the managed arena.

Signal storage reserves alignment padding and frees the original allocation. Managed x64 ABI revision 2 checks sizes and offsets for the draft native context and records. A future C or Burst consumer must validate its own layout and buffer dimensions before any calls. Unused dirty tables are unallocated. Retained payload reporting includes IR tables, runtime arrays, graph bindings, retained edit graph arrays, audio buffers and unmanaged slot reservation. It excludes runtime headers, caller-owned descriptions and unrelated process memory.

## D4. Stock execution and optimization gates

Each real frame consumes its System.Random reseed. Later arrivals consume PCG even with identical driven values. Arrivals stay ordered across hierarchy boundaries and feedback cuts. Readiness, cycle-breaking selection, adjacent swap checks, bus priority, floating masks, memory words and intermediate slots all remain visible to differential verification. Batch stepping runs every frame.

An empty dirty set, unchanged signal, absence of contention, or distant clock edge alone leaves PRNG draws and scheduling unaccounted for. Future activity gating and idle folding need a proof for skipped propagation, metadata, stateful builtins and every relevant System.Random and PCG event. First-touch packing, exact slot aliasing, safe NAND wake-up filters, hierarchical dirty bitsets and SIMD are candidates to measure separately.

## D5. Oracle and parity evidence

The diagnostic assembly compiles the pinned simulator files unchanged. A serial host sets a seeded System.Random, feeds the original input interface, and stops the audio clock for deterministic comparison. The port stays instance-isolated and preserves stock operation order. Seeded stock and candidate runs compare exact packed pin states, ordered connections and source metadata, memories, schedules and readiness, clock and keyboard settings, random state and counters, and registered and smoothed audio. The comparison reports the first differing field and frame. ComputeObservableDigest remains suitable only for a fingerprint. See TEST_RESULTS.md for observed results and scope.

## D6. Persistent compilation and lookup artifacts

CC56785's PR #507 uses a recursive combinational classifier and a binary-input table of output words indexed by chip name. The source automatically considers up to 12 input bits and exposes optional caching up to 24 bits in its UI. Its runtime takes the normal path for tristated inputs, disables cached execution in view mode and clears the project cache on load. Generation enumerates inputs by stepping the live graph. The classifier skips same-chip edges in its cycle walk. These implementation choices motivate separate checks for true self-feedback, full-state equivalence and isolated compilation. [PR #507](https://github.com/SebLague/Digital-Logic-Sim/pull/507) · [Source changes](https://github.com/SebLague/Digital-Logic-Sim/pull/507/files)

Define immutable artifacts by a canonical, dependency-aware structural SHA-256 digest. Hash the resolved builtin versions and transitive child hashes, pin widths and IDs, ordered child/pin/wire data, multiplicity, simulation-relevant configuration and serialized builtin parameters. Exclude presentation and paths once the compiler proves they do not affect the artifact. Include artifact kind, format/parser version, upstream semantic revision, compiler version, ABI, endianness and target features where applicable. Equivalent structures may reuse artifacts across projects and sessions. Dependency changes invalidate affected parent entries. Runtime RAM initialization, random streams, feedback choices and mutable gate state are per-instance.

Use an explicit versioned header, validated bounds and a payload SHA-256. Publish only complete validated artifacts with a same-directory temporary file and an atomic rename. A missing, stale, truncated or corrupt entry is a cache miss and can be regenerated. Multiple producers may share a content key and must safely race to publish complete artifacts. Keep the store outside DLS saved projects. Configure disk and resident-byte budgets, evict unused artifacts, and evaluate mmap versus buffered loading and compression by artifact type. Background building operates on immutable input snapshots with cancellation and progress for expensive artifacts.

Start with cached IR and dependency graphs. Add feedback/SCC results, cache-aware partitions and SIMD plans when the corresponding runtimes are verified. Executable artifacts need locally generated or otherwise trusted provenance and a matching CPU/ABI/codegen key. A checksum is only an integrity check. Defer native code caching until the code generator and native verification are mature.

A pure combinational output function alone does not establish temporal equivalence. The strict path requires a proven equivalence for every supported packed input and arrival order, observable internal slot and transient, readiness, feedback/schedule effect and random draw. Evaluate small transition-equivalent partitions that can preserve these state changes. Isolate table generation from live state. Compare dense tables, bounded memoization, compiled logic and ordinary evaluation under measured load. Experimental Turbo may use settled-output substitutions only as a separate explicit opt-in, with its own cache namespace and per-backend measurements.

## D7. Optimized managed replay and activity

The managed signal arena uses bounded array access. Native alignment is evaluated separately by the ABI probe and aligned storage diagnostic. Each logical pin retains independent state and arrival history. For ordinary frames, an indexed array replays input propagation, builtin dispatch and output propagation in stock order. The tree scheduler remains the authority for first order, structural reorder and dynamic-reorder frames. A changed child order rebuilds the replay program in preallocated storage. A memory-only edit can rebuild layout without requesting a new stock order.

A two-level dirty bitmap covers only side-effect-free builtins. A changed packed value marks the owning builtin dirty whether the arrival targets an input or an output. The first eval after compilation is unconditional. Consuming a clean bit can omit the pure computation and its output assignment because the existing value is already the expected one. Input and output propagation, per-frame reseeds, PCG calls, readiness, builtin state transitions and audio still run. This is gate evaluation gating. All measured frames execute.

The compiler pre-counts active topology to size construction buffers. A topology edit can keep arrival edges to detached slots. Compiler lists retain growth for that case. The runtime replay uses the actual stock-selected order and therefore remains runtime state. Persistent caching will start from immutable graph and compiled layout artifacts, with instance memory, seed-dependent orders and dirty bits initialized per run.

## D8. Native batching boundaries and immutable route artifacts

Native replay shares mutable pin values, arrival records, readiness and dirty words with the managed IR host. A chunk ends before the next managed reorder boundary or the end of the caller's input batch. The host supplies up to 99 seeds using the existing System.Random and the kernel performs exactly one PCG reseed per real frame and one PCG draw for each later arrival. Dynamic feedback order and edit semantics stay with the tree scheduler. Native execution requires known builtin pin shapes and quiescent untimed audio. Unsupported operations route the entire instance through the retained managed interpreter. ABI validation checks the original context and companion layout before use.

Wire compilation appends each source pin's target IDs consecutively in source order. A consecutive pin span therefore maps to one consecutive edge span. The native replay table directly visits those edges and uses a compiled source index for each edge. This removes the empty-source scan while preserving the position of every arrival, including ties and self-arrivals. Reorder passes rebuild the live replay table from current child order with preallocated buffers.

The persistent artifact stores immutable native pin metadata, chip-to-gate indices and source indices by arrival. Structural hashing covers ordered resolved chips, gates, pins, children and targets, with no project names or runtime pin values in the identity. Version, content key, expected lengths and SHA-256 payload are checked before the loaded records are validated against current IR bindings. Cache writes use a same-directory temporary file followed by atomic publication. Graph construction, mutable memory, live order, PRNG state and dirty bits stay outside the artifact. Early measurements favor in-memory compilation. Cache use remains opt-in for evaluation and extension to more expensive artifacts.

Physical slot coalescing requires a storage-ownership proof. The lab variant pooled only disconnected non-root inputs with no arrival writes, retained all logical pin metadata and materialized state for managed handback. The indirection and synchronization costs exceeded its storage savings on RAM-sync. Delivery keeps independent slots for current routes.

## D9. Native builtin state and fault boundaries

The scalar companion carries per-chip memory offsets and lengths, the pinned live arena and the pinned keyboard mask. The base IR context stays at revision 2. The companion is at revision 4. Native PULSE updates all three live words and preserves the disconnected output rule. KEY reads the saved UTF-16 code and atomically samples the mask at each evaluation. Edits are visible through the same memory used by the managed path.

RAM uses the stock 256 data words and the latch at index 256. It retains raw low-16-bit address and data behavior, including address 256, reset precedence and the latch side effects on an address fault. ROM uses the actual saved length and emits the high byte first. A native address fault returns the partially executed frame and PRNG state to the host, which throws the stock exception. RAM and ROM circuits use one native frame per call to avoid consuming any later System.Random seed before a fault. Other eligible circuits retain the existing seed batching.

## Fault-aware seed reservation experiment

The C kernel reports the frame index at fault and the number of completed native frames separately. Its ABI and execution schedule remain unchanged. The candidate uses a second System.Random initialized from the same explicit seed, with a bounded queue of upcoming parameterless draws. It advances the authoritative System.Random only through the frame C actually entered, even when that frame throws. PCG state and the count of its draws come from the native context after the last arrival reached.

Queued samples may also be crossed by normal host draws, including dynamic-order choices and memory initialization after a topology edit. The seeded .NET compatibility implementation consumes one sample for a normal ranged draw, two for a range wider than Int32.MaxValue, and one per output byte. Mixed-operation diagnostics cover queue reuse and exhaustion against the real runtime. Unseeded Random has no reproducible preview from a shared seed and keeps the established single-frame addressed-memory path. [Seeded .NET compatibility implementation](https://github.com/dotnet/runtime/blob/v10.0.0/src/libraries/System.Private.CoreLib/src/System/Random.CompatImpl.cs)


The runtime candidate was reverted after SUBLEQ-16 repeated its throughput regression. The retained scalar backend still uses one call per addressed-memory frame.

## Native reorder and replay ownership

Scalar companion revision 5 (424 bytes on Windows x64) shares live child indices, a compiled array of chip arrival ranges and readiness criteria, and a host callback. The kernel searches for the first ready child during a full order pass. If no child is ready, it makes the stock ranged System.Random call and applies the stock bus preference. Periodic reorder uses the existing PCG call before checking whether the adjacent child is a bus origin. All gate evaluation and ordered arrivals remain in C on eligible frames. The immutable cache format is unchanged.

A partial frame returns the consumed RNG state, mutated child order and completed-frame count. A faulting initial or edit-triggered pass leaves the order pass pending. Any partial periodic swaps still rebuild the native replay schedule from the live child order. Managed replay regenerates its own schedule from shared state only if a later managed fallback needs it.


## Unity audio and presentation ownership

The native kernel emits Buzzer notes in visit order, including any faulting note. The host reuses stock-compatible smoothing and clocks. Pausing routes audio through the active instance without executing a simulation frame. Silent circuits keep the ordinary native path when audio clocks are enabled. The Unity bridge publishes active amplitudes to the existing synthesizer and clears them on mute or replacement. The simulation worker finishes before the native instance is disposed. The renderer releases its own command and compute buffers on player shutdown. These ownership changes avoid applying stock logic solely to synchronize rendering.

## Materialized readiness on fixed-order replay

For a schedule that visits every contributing owner before the end of the frame, the incoming edge at which a pin reaches its ready count is a function of the scheduled route order. The last output reset of each owner determines its terminal readiness. The compiled plan snapshots this terminal value and flags the increment-producing edges. Runtime omits readiness traffic only during that fixed simulation replay. Readiness is eagerly evaluated on a stock order pass, and late increments or resets after a partial address fault are applied by replaying the executed bookkeeping prefix without re-running any gate, delivery, or random operation. A changed schedule invalidates the plan. Circuits with increments into an unreset owner and wrapped frame epochs keep eager behavior.

## Deferred single-arrival metadata

A fixed schedule determines which pins receive exactly one delivery. Native replay computes that delivery normally, but the final frame index, count of one and source ID can be derived from the route without storing the record every frame. The record is materialized before an order pass, a full snapshot or managed execution. A fault reconstructs the previous final frame and the completed prefix of the faulting frame. Multi-driver arrivals remain eager so PCG draws and transient states are preserved. Unity projects already bound source and owner IDs directly for this case, avoiding a full graph walk for visual sync.

## Dirty fixed-order groups

ABI v12 plans up to 64 contiguous groups of 24 to 128 operations. An eligible group contains only pure builtin evaluations and deliveries with deferred single-arrival metadata. Watches cover every route source and destination plus all builtin input and output slots. Initial compilation, reorder and faults invalidate the groups. Any changed watched slot dirties the group immediately, even if the change occurs after the group was visited, so late arrivals are replayed next frame. A clean group has no dirty builtin, changed input, or destination requiring an overwrite. The readiness and single-arrival plans still derive the same metadata for the elided operations. Fault recovery materializes only the completed ordered prefix. Wrapped epochs and unsafe readiness plans use eager replay.

Eight ordinary frames sample elided operations. Below one eighth of the full schedule, replay temporarily drops the group watch overhead. A reorder or fault invalidates the previous group state and begins another sample. Sampling changes only the execution strategy. It has no effect on simulated state or operation order.

## Schedule sizing and desktop pacing

A dirty group can cover up to 128–512 operations, derived from the full order length and the 64-bit watch budget. This lets large schedules cover more eligible operations with the same one-word invalidation masks. The minimum eligible span, writer/reader masks, ordered fault-prefix semantics and adaptive dense guard are preserved.

The desktop worker maintains a monotonic deadline at its configured frequency. It carries forward prior elapsed work when a slow tick exceeds one period. It bounds catch-up debt to a millisecond, then resets the pacing phase on pause, single-step entry and speed changes. Each requested simulation frame still executes through the same core and bridge, including audio, keyboard, visual readback and reorders.

## Ordered NAND fanout lowering

The ordinary fixed-order planner recognizes pure NANDs with adjacent packed inputs and output and only deferred single-arrival routes from that output. It uses the existing schedule kind field to carry the input slot and two flags. It can mark a fanout stable only when the NAND output has no scheduled arrival and targets have no injected root value or builtin output assignment. Since every target has exactly one scheduled arrival, the first real delivery establishes equality. If a later NAND retains the same output, each target remains equal and its deferred arrival metadata still derives from the schedule. Dirty gate accounting remains exact.

The native reorder and eager paths use the existing evaluator and route order. A NAND operation is indivisible with respect to native faults. Planning replaces tags when the order changes. The partial-frame prefix uses the original logical order and routes, including the erased deliveries, to recover readiness and arrival state. No new storage maps, codegen ABI or data-format changes are required.

## Paired NAND replay

Two adjacent stable NANDs in one replay span can share a dirty-word check. Both fanouts need an executed delivery to establish their writer proof. A clean first NAND does not write, so no update can make the second dirty between the shared check and its original position. Active pairs execute in the original order and retain both logical indices for fault-prefix recovery. The eight-row LUT and unconditional longer runs were rejected on representative switching workloads.

## Hot dirty-owner metadata

Dirty marking uses an immutable per-slot map of pure consumer owners. A negative entry means the exact previous pure check would do no work. Pin IDs, parent identity and readiness stay with the original cold metadata. Each topology setup derives the table from current IR and accounts for the added storage. Bumping the scalar companion ABI keeps stale native and managed binaries from mixing. Existing persistent artifacts continue to contain only the original pin, gate and route fields.

## Periodic scheduling proof

The ordinary planner can prove its fixed order is also safe on a periodic scheduling opportunity. Starting from the derived final readiness, it visits each original child in order and simulates ready events and resets. If any child with earlier siblings is unready, keep the recursive visitor. Check readiness even in the bus case because stock consumes PCG before checking whether a swap is allowed. After the dry walk, each modified readiness counter has passed through its normal reset, so the vector again holds the derived final readiness. A current, proved plan can replay a full periodic tick using the same seed and ordered arrivals. Live topology invalidation and partial-frame faults retain their existing guards and recovery.

## Adaptive proof implications

A sole route writer can propagate changes that are fully read later during its own span. The compiler proved that case by checking the earliest read in the ordered schedule and excluding all root or builtin output writers. It kept feedback, same-operation reads, repeated arrivals and watches owned by other spans. Fault recovery and topology invalidation still clear old proof state. Measured work removal was real on active ZHT93 and both loaded SUBLEQ images, yet the release-shaped variants lost representative floors. Selection remains with the previous adaptive masks and proved periodic replay.

A future route or operation worklist must treat gate dirtiness and delivery obligations separately. Every ordered arrival still participates in arrival identity, conflict and random-number semantics. A write to an earlier operation may remain pending at frame end, even when a later operation can consume the same value in the current frame.
