# Frontend Optimization V2

Review [memory floors](FrontendV2/FLOORS.md) and obtain publication authorization before any remote changes.

# Performance Renaissance update

See the [Performance Renaissance record](Renaissance/HANDOFF.md) for the candidate following v1.1.0. Earlier records below are historical.

# Engineering task queue

## Completed foundation

1. Established an offline-restorable .NET Standard 2.1 / C# 9 core and .NET 10 hosts.
2. Audited the Unity description boundary. Verified stock JSON round trips and executed the pinned stock simulator alongside the reference port.
3. Added field-by-field differential diagnostics and fixed discrepancies before implementing the full-evaluation managed IR backend.
4. Verified managed IR against stock for the recorded development workload. Checked wide fanout, alignment, managed ABI layout and payload accounting. Recorded baseline measurements and the first optimization experiment.

## Active after the foundation

1. Expand stock differential coverage to longer seeded traces, nested feedback, repeated edits and order-sensitive fanout, keeping diagnostics distinct from independent qualification. Perform genuine Unity 6000.0.46f1 import and compile when available.
2. Profile IR startup and per-frame cost. Introduce one managed optimization per change with per-frame parity and measured before/after results. Start with cheap deterministic metadata/layout changes, then evaluate hierarchical dirty bitsets, sound activity gating and cache-aware layouts. Idle-step folding requires a proof covering every ordered arrival, per-frame System.Random draw, PCG draw, schedule check and visible state transition.
3. Stage native AVX2/BMI1/BMI2/POPCNT and Unity Burst kernels behind the verified managed path. Validate the cross-language ABI version, sizes, offsets, buffer lengths and alignment before calls. Run the same full-state differential traces against each new implementation.

## Cache research and staged implementation

4. Use [CC56785's PR #507](https://github.com/SebLague/Digital-Logic-Sim/pull/507) as a technical reference. Analyze eligibility and exact transition effects in our verified backend. Freeze agreed semantic and trace fixtures before prototyping table-based execution.
5. Prototype structural SHA-256 keys and versioned, immutable disk artifacts for compiled IR and dependency graphs. Test cross-project and cross-session reuse, transitive invalidation and equivalent regenerated artifacts. Exercise concurrent publication, truncation, checksum mismatch, recovery and cache-disabled operation against stock.
6. Add feedback analysis, cache-aware partitions and SIMD plans as separately versioned artifact types. Measure cold build/open, warm cache lookup/load, working set and steady-state SPS. Investigate mmap and compression independently. Use configurable size limits, automatic eviction, cancellation-aware background compilation and progress reporting.
7. Compare partitioned LUTs, explicit gate execution and compiled native logic. Use actual input representation, row size and measured residency to size partitions for Zen 3. Add proven transition-equivalent tables to the strict backend only after full-state parity. Evaluate behavioral substitutions solely for an explicitly opt-in Experimental Turbo backend.
8. Investigate locally generated native machine-code artifacts after the native kernel and format checks mature. Include code generator, platform, CPU features, ABI and runtime compatibility in the key. Validate provenance before executable mapping. Compare with shared AVX2 kernels and Burst under matched conditions.

The pinned upstream simulator remains the oracle. Preserve independent qualification authorship and original user projects. Record every observed result in `TEST_RESULTS.md`.

## Managed performance milestone

1. Completed representative baseline sampling and matched per-change measurements for managed array slots, stock-order replay, pure-gate dirty tracking and compiler capacity sizing.
2. Reproduce hardware cache counters under an environment with PMU recording access. Extend profiling to longer dense traces and direct RAM/ROM/display-heavy fixtures. Verify post-optimization performance on any independently supplied workloads only through the established qualification process.
3. Evaluate ordered-propagation record packing and first-touch layout. Require an explicit phase-availability proof for physical slot aliasing. Retain exact pin-level differential coverage, including self-arrivals, late inputs, output overwrites and topology edits.
4. Extract immutable topology and layout for a first persistent cache format. Keep the live schedule, generated RAM contents and arrival/dirty state per instance. Verify cold and warm loads before adding SIMD or code artifacts.
5. Use the executed revision 2 C ABI probe as a starting point for a runtime version and buffer handshake. Add only measured, parity-checked native Zen 3 and Burst kernels. Unity execution remains blocked until the pinned Editor is available.

## Native and persistence follow-up

1. Native scalar proof, host-batched RNG and ordered delivery plans are in place. Preserve the portable library as the baseline and the managed evaluator as fallback. Check platform capability, native frame counts and full snapshots for each new kernel or ISA.
2. Profile a safe batch interface for dense per-frame input patterns when mixed execution work resumes. When extending native audio or display coverage, preserve host observability.
3. Keep target-specific instructions tied to measurements. Benchmark full-width SIMD strategies only on independent work with enough occupancy. Investigate cache counters in a WPR-capable environment with PMU privileges. The current environment provides only sampled stacks, counts and process-memory evidence.
4. Extend persistent immutable artifact coverage only when warm reuse pays for hashing and validation. Add cache budget and eviction, version compatibility and clean invalidation before enabling persistence by default.
5. Revisit physical aliasing with a stronger feasible equivalence class. The disconnected-input experiment was correct but did not pay for projection and shadow storage. Keep independent pin metadata and preserve boundary reads.

## December 7 handoff

1. Completed portable scalar RAM, ROM, PULSE and KEY support, with component-level full-state comparisons and RAM/ROM fault recovery. Keep the managed interpreter and existing scheduler boundaries available. Any follow-up must track native and fallback frame counts.
2. Preserve the stock oracle, original CPU projects and independent qualification restrictions. The development diagnostics and timings in TEST_RESULTS.md use isolated copies and synthetic and repository fixtures.
3. Resume the deferred Unity, Burst, advanced AVX2, mixed execution and cache work in a later session. Profile RAM/ROM call overhead before considering any changes to the per-frame RNG boundary.

## Addressed-memory batch follow-up

1. Closed this trial after the longer SUBLEQ-16 timing confirmed the regression. The batch implementation was reverted. Keep the restored scalar runtime, the stock fault-frame PCG accounting and the multi-frame ROM diagnostic.
2. A future design must preserve the authoritative RNG cursor at a partial fault and improve throughput across the three CPU copies. Use TEST_RESULTS.md for the paired baseline and call counts.

## Native order handoff

1. Retain stock-paired full-state diagnostics over seeded feedback, live edits and startup and periodic address faults.
2. Use the scalar reorder checkpoint as the performance baseline. Preserve the addressed-memory fault boundary and the original CPU projects and qualification restrictions.


## December 11 campaign continuation

1. Retain the independently verified Buzzer and display increments and the tested Unity checkpoint. Run remaining desktop interaction diagnostics on copies, including live display-memory edits and loaded playback.
2. Measure exact route optimizations on the ABI v7 baseline. Retain only changes with complete full-state parity and representative throughput evidence.
3. Continue loaded completion and verify program output against independently derived values. Preserve the stock oracle and qualification policy.

## Readiness checkpoint follow-up

1. Keep the fixed-order readiness proof and eager guards intact alongside exact fault and snapshot comparisons.
2. Use the held-out compiler experiments and the loaded PrimeSieve completion readback as evidence before the next native rollout. There are no mode-specific shortcuts for the supplied circuit.

## Dirty traversal follow-up

1. Start from ABI v12 for further exact route specialization. Use the dense switching and loaded paired runs as separate acceptance workloads.
2. Examine variable group widths and direct specialized delivery inside active groups. Keep the prior candidate on a representative regression and preserve exact fault-prefix and full inspection diagnostics.
3. Continue remaining isolated desktop interaction coverage and independent qualification handoff, with full SHA circuit execution and sustained loaded throughput still tracked separately.

## December 12 continuation

1. Use the deadline-paced player and span-sized native kernel as the next selected baseline. Use the causal timing probe to compare later, denser phases of genuine Factorial69 and PrimeSieve768.
2. Complete portable and profiled fused NAND and stable fanout comparisons. Exercise dense and fault fixtures and keep only representative improvements. Continue toward exact compiled straight-line spans with measured dispatch and locality savings.
3. Measure sustained loaded desktop throughput against the 100K and longer-term targets. Keep independent desktop qualification and full SHA circuit completion separate from development results.

## Ordered replay continuation

1. Resume at the latest verified ordinary Unity player and matching kernel in HANDOFF.md. Keep the paired loaded windows and dense/sparse workload matrix as acceptance evidence for development changes.
2. Measure dirty-group coverage and destination metadata access before choosing the next region encoding. Keep any wide fallback local to affected operations. Preserve the unmodified eager and fault-recovery semantics.
3. Prototype circuit-specific regular blocks with local shape and dispatch proofs. Keep full-state equivalence and actual desktop performance as gates for promotion.

## ZHT93 and latency floors

1. Retain ZHT93 as an external author-attributed fixture. Use the same waveform and clock period on the pinned stock and PE backends.
2. For performance promotion, compare 100 ms and 250 ms floors, P99/P99.9 service and completion gaps, and variance alongside aggregate TPS. Mark stock-stalled seeds separately from active gameplay.
3. Hand off the verified fixture identity and observed evidence to the independent qualification owner. Keep the development harness and external assets out of their acceptance-test definitions.

## Periodic reorder continuation

Keep the focused carried-readiness and bus-exclusion diagnostic with the fixed-order proof. Any future fallback optimization needs a workload with actual changes in periodic order. Use the ZHT93 maintainer handoff in HANDOFF.md for independent registration. Keep the developer-authored diagnostics separate.

## Adaptive replay campaign

Use proved periodic replay as the baseline. Start with measured span occupancy, ordered deliveries, changed routes and per-frame gate density in active and idle CPU cases. Screen forward-only self-watch removal with unchanged span geometry. A sole delivery may omit its writer span's bit only if every read occurs later and the destination has no other writer. Keep the dense guard, all feedback watches and other spans' watches. Record performance and full-state parity before selecting the next approach.

## Adaptive continuation after floor screening

1. Use d5f63f8 and its qualified Unity PGO plugin as the common comparison point. Keep raw 100 ms windows alongside throughput and counts.
2. Investigate ordered sparse worklists with a dense fallback using the measured clean-visit distribution. Separate later-this-tick operations from next-tick operations. Preserve readiness publication, edit and fault reconstruction, and all per-frame reseeds and ordered PCG draws.
3. Forward-only watch removal, dense recheck backoff and classified repeated arrivals remain isolated. Resume any rejected design only with a distinct implementation or new evidence. The same-binary watch test provides a control for compiler-layout effects.
