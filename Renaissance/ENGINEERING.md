# Performance Renaissance engineering notes

## Provenance and scope

The fetched main was 8f05a17. Its only change from v1.1.0 (7ce0eb7) is the README. The production simulator matches c07d685 and evidence checkpoint 4d42a63. The new branch preserves the merge and documentation. Keep Emergency-Stabilization intact. The standalone core and the retained dense/prior DLLs are unchanged.

## Ordered sparse execution

The profile instrumented an isolated copy of the native replay loop. Across the ThermalFlow deployment and run, the 13,542-operation schedule averaged 110 visits through frame 8,257,536. Forty were KEY operations. In active ZHT93, about 240 of 2,686 operations ran per tick, with roughly 127 NAND or fused NAND visits and seven KEYs. These are cumulative logical visits, not cache-miss counters. The C# layer continues to publish an atomic mask. Native code must read it at each keyboard operation in schedule order. Sampling once at the start of a frame would change the publication semantics.

### Removing redundant subscriptions

A watchable builtin evaluates before its own outgoing routes. When no scheduled edge targets its output, that operation is the sole writer and already propagates the new value in the current visit. Waking that same operation on that same output caused another visit the next tick. Omit the self subscription in both watch registration passes, for both the source and output lists. A zero ready_counts entry proves no scheduled arrivals. Negative values identify single deliveries and positive values identify multiple deliveries. Keep subscriptions when either is present. Other readers of that slot retain their subscriptions, as do watched inputs, possible destination overwrites, pulse release and RAM alias rearming. Feedback can rearm an earlier operation for the next frame. Fault and contention ordering are unchanged. A lower number of actual gate evaluations is expected.

### Compiling a stable keyboard delivery

Worklist selection takes the union of required and dirty bits. No required operation has a subscription entry. Initially every operation is dirty. On the first armed visit, leave mandatory operations dirty except KEYs whose output has no other writer and whose outgoing edges are all derived single arrivals from that output to targets with no independent writer. The first visit always performs ordinary evaluation and delivery. Any fault abandons the armed plan. A later selected operation with a clear dirty bit is necessarily required and carries this keyboard proof. Its current key binding is decoded again and sampled atomically, including the original unsupported-character rule. If its value changed, normal ordered invalidation and propagation run. Otherwise each destination still equals its last delivery. Arrival metadata is still derived from the actual frame on observation, exactly as in the inherited sparse evaluator. No scheduling record, shared ABI or gate count convention was added. Rearming after dense execution or a fault rewrites all bits. Structural edits invalidate layout and schedule. Do not reuse the clear bit for another meaning without revisiting this proof.

### Rollover

The bound session still validates spans, advances the signed frame explicitly through INT_MAX and executes the stock signed remainder and division. The transient path still excludes wrap and negative frames from the old compact plugin. The current-step accounting check uses the low word of the elapsed count. The sparse path does not depend on the sign for dispatch. The dense negative path must use the local ordered evaluator. A one-step dispatch experiment removed the session loop overhead for a single step. Ordinary active timing gave no compelling reason to merge that change. Neither the earlier active/idle differences nor this campaign's two initial pairs isolate a statistically established ordinary regression. The earlier native plateau is a separate, reproduced dispatch defect.

## Editor lifecycle

A new bridge instance starts without a runnable root. Binding or successfully applying a structural modification to the real root publishes a volatile reference only when work exists. A child being viewed never decides the status. Even one pin, a disconnected subchip, a builtin or retained internal words disqualify a root from suspension. A legal wire or arrival requires an endpoint. Structural updates drain previous internal edits first and failed updates follow the existing halt path. Structural queues are processed before sleeping. There is no executable memory on a truly empty root. Paused audio servicing handles residual smoothing without a simulation step. Empty-workspace suspension freezes clock phase and RNG. Rendering, editing, keyboard publication and the user's pause preference remain independent.

The initial implementation published the empty root after binding. A sim thread that had already seen a newly selected root could reach the bridge after binding and advance it once. The final design requires a positive runnable-root match before dispatch. The first blank-switch failure is included in the evidence. The thread uses the existing 10 ms pause sleep and clears stale speed history on suspension. The debug main-thread loop uses the same predicate. Empty single-step requests are consumed and do not apply to a future chip.

## Portability

The native changes need only the existing scalar context and ordered IR. No Unity or CPU-specific vector dependency was added. The current loader uses Windows DLLs and the host owns pinned arrays, layout lifetimes, keyboard storage, frame seeds, readiness invalidation, explicit materialization and fault recovery. A different engine would need to implement these contracts, keyboard and display publication, editor synchronization, persistence and audio. Keep the .NET Standard core independent of Unity. No other engine was tested.

## Final layout selection

The first combined DLL cost about 19% on sustained MEM-256. The new selection work and altered generated machine code were visible even outside keyboard workloads. Splitting the replay loop and changing PGO inputs failed to recover the memory floor. A specific microarchitectural cause is unproven. The release retains the exact 7117a47f… signed evaluator as dls_sim_native.dll. Only bound session layouts that have a worklist and at least one KEY probe the separate dls_sim_keyed.dll. The optional DLL checks the scalar and signed session contracts at bind time. Missing or incompatible optional modules leave the original evaluator selected. The managed lease holds the choice for the layout's lifetime, including across signed frames. Native sparse, dense and rearming decisions remain adaptive within the layout. Original transient, forced non-session and small-circuit paths remain available. A structural recompile binds a fresh lease. Key changes re-read live memory at the operation, so no frozen key map needs invalidation. Both session implementations use identical external records, so observation can use the existing materialization call. Future ABI, memory and arithmetic fixes must cover both native source directories.

## Experiment ledger

All rates in this section are screening data. See results for final release comparisons. The arithmetic averages below use two equal-tick segments to describe a trial, while final aggregate rates divide total work by elapsed time.

| Screen | Active ThermalFlow TPS | Active ZHT93 TPS | Decision |
|---|---:|---:|---|
| Rebuilt signed evaluator | 438,794 | 273,619 | PGO control, earlier Unity build may affect this timing |
| Sole-writer subscriptions | 503,713 | 302,930 | Retain inside keyed implementation |
| Keyboard proof | 488,466 | 264,182 | Combine and retest |
| One-step session fast path | 447,244 | 270,858 | No clear benefit |
| Four-word scalar zero scan | 452,984 | 276,196 | Marginal, no adoption |
| Combined | 555,380 | 294,589 | Reject as universal replacement |
| Split selection loops | 562,456 | 294,159 | MEM-256 373–379k, RAM-sync 28–34k, reject |
| Split with mixed profile training | See thermal-53-dual | See Gameplay-53-dual | MEM-256 360k, RAM-sync 34k, reject |

Run 10 overlapped a Unity build and run 12 was close to the lifecycle check. Exclude these from quantitative release comparisons. First equal-tick suite overlapped compilation. Quiet reruns 0–3 confirmed the universal replacement's memory loss. Repeated standalone combined trials 20–23 showed high active gains but did not erase this rejection. Experimental source generation initially expanded the keyed guard into take_dirty as well. Compilation failed and the generator was narrowed before testing. No failed build shipped.

The explicit SIMD test screened four-word zero detection on the new union of dirty and required bits. This differs from previous whole-file auto-vectorization. The paired scalar controls measured 567k and 572k active ThermalFlow, SSE2 573k and 580k, AVX2 587k and 585k. ZHT93 stayed near 295–298k. These tests used the rejected universal layout. No SIMD variant completed broader floor qualification, and the limited additional gain does not justify a separate ISA-dependent deployment. No new ISA requirement ships.

A two-thread acquire/release ping-pong microbenchmark measured 31–45 ns with adjacent counters and 31–51 ns with separate lines. That is an optimistic synchronization cost alone. Ten serialized handoffs would already cost roughly 0.3–0.5 microseconds of a two-microsecond active tick. Sparse operations interleave ordered deliveries, first-fault memory access, sampled input and possible random draws. The measured visit counts and this budget did not justify a parallel implementation or speculative reordering. No partitioned simulator, exhaustive cache-counter profile, hardware energy reading or production JIT was produced. The experiment does not prove that parallelism can never help.

## Frontend input publication

The cached path still visited every root dev pin on every step, even when no player input had changed. Publish a pending bit after writing PlayerInputState. The simulation thread checks it once per sample. When set, exchange it to zero before reading the array. A write racing the scan is either covered by that scan or sets the bit again for the next one. Repeated writes between samples retain the last value. A changed array, rebind or modification still forces a complete refresh. The disabled-cache path still reads every pin. Keyboard-mask sampling in the ordered evaluator is separate. The protocol assumes one active Unity bridge with a single simulation consumer. A future multi-project host should scope the notification per instance. In-tree code uses a property now, so a separately compiled plugin referencing the former field would require recompilation.

With the existing two-DLL layout, runs 90–93 increased mean rendered active ThermalFlow from 352,716 to 375,091 TPS and Hydro32 from 321,891 to 337,159 TPS. The two Hydro32 one-second minima increased from 294,374 and 297,785 to 314,493 and 302,151. Each pair used the same program and hold/release stimulus. A subsequent trial skipped deadline reads at the maximum rate. Mean rates for input publication alone were 373,600 and 339,264 versus 375,860 and 344,200 with the pacing experiment. The worst ThermalFlow short interval declined from 324,227 to 317,306. Keep the original pacing.

## Additional scheduling trials

These active headless screens used a private training DLL, with two ThermalFlow samples per run and a separate ZHT93 check. All reproduced the application fingerprints. They are excluded from the release.

| Experiment | ThermalFlow run means | ZHT93 100 ms floors | Outcome |
|---|---|---|---|
| Control 80 and 87 | 564,796 / 554,133 | 189,410 / 187,410 | Existing keyed implementation |
| Local chain of unchanged required keys | 558,562 / 568,746 | 187,080 / 193,210 | No repeatable benefit |
| Aligned eight-word SSE2 empty-block test | 560,116 / 573,100 | 190,170 / 187,410 | Mixed |
| Both | 574,771 / 573,876 | 179,900 / 189,390 | Worse low interval |
| Control 120 and 125 | 567,046 / 571,138 | 191,310 / 190,140 | Existing keyed implementation |
| Keep mandatory bits in one mutable selection mask | 515,826 / 586,227 | 182,570 / 192,010 | Unstable |
| Also store direct output slot in positive operation kind | 583,638 / 582,690 | 188,340 / 202,540 | Incompatible with retained dense handoff |

The last two experimental evaluators change the private operation tag while armed. The inherited positive-frame dispatch can pass that schedule to another DLL on a density transition. It would see an unknown tag. Ordinary application hashes do not cover that risk. A future trial could use a separate plan with explicit lifetime and invalidation at the cost of another lookup. Do not install either experimental DLL. The release preserves the existing schedule format.
