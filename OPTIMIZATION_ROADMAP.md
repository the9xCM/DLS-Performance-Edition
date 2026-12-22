# Frontend Optimization V2

ThermalFlow exceeded 400,000 active Unity TPS. The next retention threshold is 422,698 TPS under this comparison. See [results](FrontendV2/RESULTS.md).

# Performance Renaissance update

See the [Performance Renaissance record](Renaissance/HANDOFF.md) for the candidate following v1.1.0. Earlier records below are historical.

# OPTIMIZATION_ROADMAP.md — DLS Performance Edition

> **Note on Targets**: Performance numbers below (`500K`, `3M`, `10M`, `30M` SPS) are engineering aspirations for realistic CPU-scale circuits (such as `SUBLEQ-16` / `TTA32`) on AMD Ryzen 5 5600. Only directly measured benchmark outputs recorded in `TEST_RESULTS.md` constitute established results.

## Hardware Target Profile: AMD Ryzen 5 5600 (Zen 3)
- **Cores / Threads**: 6C / 12T (1 CCX)
- **Caches**: 32 KiB L1D / core, 512 KiB L2 / core, **32 MiB unified L3** shared across all 6 cores
- **ISA**: AVX2 (256-bit), BMI1 (`tzcnt`, `andn`, `blsr`), BMI2 (`pext`, `pdep`, `bzhi`), POPCNT, LZCNT, FMA

---

## Phase 1 — Verified full-evaluation baseline

The standalone core, unchanged oracle host, reference corrections, differential verifier and managed IR evaluator run today. Capture a fresh full-state comparison for each change and record cold startup and steady-state measurements in TEST_RESULTS.md. Unity Editor/Player, C/managed ABI correspondence, Burst and independent qualification remain open. The current managed evaluator intentionally processes every real frame and ordered arrival.

## Phase 2 — First measured acceleration and persistent IR

- Profile activity, scheduling, slot traffic and retained payload. Try one candidate at a time. First-touch slot placement, verified aliasing, hierarchical dirty bitsets and activity gating require proof that pin metadata, randomness and schedule behavior survive. Use BMI1 bit scans and POPCNT when the native path is ready. Cache reusable compiled IR and dependency graphs on disk after content keys and validation pass.
- Add feedback analysis and cache-aware partitions. Share x64 layout only after validating both sides of the ABI. Compare portable managed, Burst and AVX2 implementations with the same workloads and full-state traces. Evaluate BMI2 bit packing and wide memory operations by measured benefit.

## Phase 3 — Persistent partition artifacts, SIMD and code generation

- Introduce versioned feedback/SCC, partition and SIMD-plan artifacts. Compare read-only memory mapping, buffered loading and optional compression, including page faults, load latency, resident memory and CPU overhead. Measure cold build, warm open, cache hits across sessions/projects, disk bytes, invalidation and steady-state SPS. Add configurable limits, eviction, background compilation and progress only where the measurements justify the added costs.
- Test sparse/dense scheduling and AVX2 lanes for proven independent operations. Compare small packed tables, bounded memoization, native straight-line code and ordinary verified gate execution. Start table budgets below a 32 KiB L1D footprint so other hot data fits. Consider L2's 512 KiB budget for larger local groups and the shared 32 MiB L3 for cooler reusable data. A binary 20-bit table already has 1,048,576 rows, and even a single 4-byte row consumes 4 MiB before metadata. Packed tristate values and exact transition data can increase costs.
- Investigate generated native artifacts after the code generator and ABI are verified. Key by structure, compiler/output version, platform, CPU/ISA and ABI. Bound executable cache size and evaluate regeneration, load time and runtime amortization.

## Phase 4 — Parallelism and experimental behavior

- Revisit coarse scheduling parallelism only where ordering is independently proven and the measured activity pays for cross-core synchronization. Keep behavior-changing settled-output tables or other substitutions in an explicitly opt-in Experimental Turbo backend.
- The original 500K, 3M, 10M and 30M SPS milestones are aspirational. Record achieved results with the workload, trace, build, seed, backend and verification method. No benchmark-specific circuit transformations or shortcuts qualify.

## External lookup-table reference

CC Inc. reported roughly 35,000 to nearly 4,000,000 SPS for an isolated ALU, 1,000 to 4,500 SPS for Snake on a CPU and 12 to over 50 SPS for Game of Life. The figures are the creator's video results. They have not been independently reproduced. The video illustrates exponential precompute cost and progress reporting. The PR and source confirm binary lookup, guardrails for tristated inputs, name-scoped in-memory storage cleared on project load and view-mode fallback. Its behavior is a research reference for this project. [Video](https://www.youtube.com/watch?v=pNxz65nHnNM) · [PR #507](https://github.com/SebLague/Digital-Logic-Sim/pull/507) · [Source changes](https://github.com/SebLague/Digital-Logic-Sim/pull/507/files)

## Phase 2 progress — Managed replay and compile cost

Measurements across five MainTest circuits retained array-backed signal storage, contiguous stock-order replay, pure builtin activity gating and compiler capacity sizing. The representative workload matrix separates evaluated frames from gate work skipped inside those frames. All reported timed frames executed and stepping allocated zero managed bytes on the measured thread. See TEST_RESULTS.md for observed medians and the binary layout probe.

Next, profile the remaining ordered arrival cost and compact source/target metadata without changing read or write timing. Physical slot aliasing needs an exact proof that no reader observes a target before the corresponding arrival and a way to preserve inspection state and contention metadata. Fall back to unique slots when that proof fails. Keep dynamic order in runtime state even when caching compiled topology. Evaluate dense traces and direct RAM/ROM/display mixes before advancing to native or Burst evaluation. Hardware counter access is a separate environment requirement for claims about cache misses.

## Scalar native milestone

The portable scalar kernel and contiguous arrival ranges now have independent throughput and parity results. A guarded Zen 3 variant uses compiler-selected AVX2 and BMI instructions. Dense traces currently submit one input frame per call. Compare batch-oriented dense input ingestion and independent lane candidates before making the tuned DLL a default. No POPCNT work is retained without a measured use.

The first persistent artifact covers the native routing tables. Keep it optional while graph construction and binding still dominate cold opens. Next candidates include versioned compiler output and dependency analysis with validated binding, eviction and measurable cold/warm performance. Physical aliasing of immutable inputs had insufficient density. A future candidate must prove phase availability and improve full-process memory or measured throughput on a representative circuit. Profile exact host/native handbacks and native stateful builtins before adding Burst or broader SIMD.

## Scalar builtin coverage milestone

The portable scalar backend covers eligible RAM, ROM, PULSE and KEY instances with stock memory, input and exception behavior. Native and fallback frame counts accompany throughput. RAM and ROM use one-frame calls so prefetching seeds cannot change the stock state after an address fault. Unity integration, Burst, advanced AVX2, mixed execution and further cache optimization are deferred to the next development session.

## Addressed-memory batch trial outcome

The seeded preview experiment preserved fault, RNG and reorder behavior. It reduced call count by 97.7× on each CPU copy, with a repeatable throughput loss on SUBLEQ-16. The one-frame addressed-memory baseline remains the default and current implementation. Any later batch candidate needs a measured representative throughput check in addition to full-state parity and call accounting.

## Scalar reorder milestone

Eligible circuits can now execute all ordinary and reorder frames through portable scalar C. The host still provides exact random samples. Track completed native frames separately from managed fallback and from native calls. Addressed-memory execution retains its one-frame calls so a fault cannot consume seeds for later frames.


## Loaded campaign milestone

The loaded b6d37fc baseline is 10,710.5 median native SPS on the supplied PrimeSieve768 program. It is separate from the idle desktop sample. Each experiment must compare equivalent external clock stimuli, route ordering, completed frames and fault semantics against the immediately previous measured baseline. Circuit-specific compilation should start from provenance of ordered deliveries, including the materialization cost of nested inspection.

## Schedule-local work after deferred metadata

Eligible fixed schedule routes now carry single-arrival records implicitly. A subsequent dirty-group experiment can use that invariant only when entering a region guarantees unchanged dependencies and no skipped stateful evaluation, arrival merge, fault or feedback side effect. Measure actual visited operations and allocations as well as completed ticks. Keep full observation of internal pins and order transitions.

## Dirty traversal and circuit compilation

ABI v12 skips a clean, side-effect-free span of the actual stock schedule while completing the whole frame. Use the retained dirty traversal and its representative timings as the next baseline. Static specialization can target these resolved ordered spans, retaining slot writes and readback at every observable boundary. Continue to compare this technique against conservative straight-line native code and independent scalar versus SIMD lanes using sparse and dense inputs.

## December 12 architecture trials

Use the matched Unity trace and deadline-paced player for desktop comparisons. Try straight-line kernels first where the fixed schedule proves all reads, writes, dirty marks and fault cuts. A temporal lookup table would need ordered internal updates and feedback values at their original read sites, with observable pins retained. The fused NAND trial specifically preserves each original fanout store. The stable-fanout follow-up needs proven exclusive writers. Treat settled-output caching as a different compatibility contract. [DLS PR #507](https://github.com/SebLague/Digital-Logic-Sim/pull/507) · [Verilator internals](https://github.com/verilator/verilator/blob/master/docs/internals.rst)

## Exact fused fanout milestone

Use the retained ordered NAND lowering as a first circuit-specific execution plan. Restrict future static superoperations to proven ordered effects and compare compact descriptor layouts, active-region dispatch and generated straight-line blocks. A LUT may represent a small transition after testing feedback, floating masks, internal readback, and intermediate state. Full-frame progress and PCG and fault boundaries stay the acceptance criteria.

## Adaptive replay after periodic proof

Workload counters show that stable gate evaluation alone does not explain the remaining cost. Profile ordered operation visits, fanout comparisons and pending work before specializing larger circuit regions. Use the forward-watch isolation results as evidence for reducing the amount of work and the failed release timings as a guard against planner and code layout regressions. Preserve native periodic replay as the current baseline. TEST_RESULTS.md holds the active and clock-stopped ZHT93 measurements, dense transition timings and TTA32 floor results.
