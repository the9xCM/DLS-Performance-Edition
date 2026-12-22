# Frontend Optimization V2

See the [matched runs](FrontendV2/RESULTS.md) and [qualification](FrontendV2/QUALIFICATION.md) for v1.3.0.

# Performance Renaissance update

See the [Performance Renaissance record](Renaissance/RESULTS.md) for the candidate following v1.1.0. Earlier records below are historical.

# Emergency stabilization update

The current isolated production code is c07d685, based on Campaign 08 (08421bb). The signed-frame native fallback is corrected. See the [current handoff](Emergency/HANDOFF.md), [investigation](Emergency/REPORT.md), [test results and limitations](Emergency/TEST_RESULTS.md), [experiment ledger](Emergency/EXPERIMENT_LEDGER.md) and [external regression kit procedure](Emergency/REPRODUCE.md). Player and evidence files remain separate from this repository.

## Previous record

# Measured verification and benchmarks

All results are from actual execution on December 6, 2026. These are development diagnostics. Independent qualification was neither authored nor run.

## Standalone and differential checks

- `dotnet build src/DlsPerformanceEdition.sln -c Release` with a local Microsoft targeting-pack feed and serial MSBuild exited 0 with zero warnings and errors. `Dls.Core` compiled for `netstandard2.1` with C# 9 and the three host projects for `net10.0`.
- Running `Dls.Tests` exited 0. Each of the reference and managed IR backends matched unchanged stock across 13,184 full snapshots over 32 synthetic circuits at 2 seeds and 650 over 50 MainTest circuits. Synthetic traces run for 205 real frames after initial capture. MainTest traces run for 12 frames after initial capture.
- Both backends matched short ROM write failure and preserved the destination; the live edit diagnostic passed. A 205-frame agreeing-driver batch consumed 205 PCG draws with zero skipped frames. The comparer detected a deliberately altered PCG count even with matching signal state.
- Managed x64 ABI revision 2 sizes and offsets passed. A developer probe verified 64-byte aligned slot storage and a compiled span with 65,536 ordered arrivals.
- The headless help command ran successfully. `verify-ir TestData/Projects/MainTest ALU-8 205 21` matched 206 snapshots against stock.
- A separate scratch comparison used the pinned stock serializer with minimal Unity type shims and the current DLS serializer. All 53 TestData JSON inputs emitted identical canonical JSON across both serializers, including cross-loads. This is headless codec evidence.

## Observed failures and corrections

- Initial restore failed with NU1801/NU1101. The SDK lacked `NETStandard.Library.Ref` and the shell could not resolve NuGet. The official 2.1.0 targeting package resolved it through a local feed. The unloaded service control manager affected `dotnet --info`. The sandbox required a workspace CLI home for template creation and serial, non-shared MSBuild for the solution build.
- The upstream diagnostic adapter initially failed to compile by treating a stock pin-state method as a constant. The adapter was corrected and the stock source stayed byte-identical.
- Stock comparison stopped at frame 2 on BUZZER gain rounding. Matching the operation order in the pinned helpers fixed the first divergence. Stock then exposed a short ROM write accepted by the reference and a lowercase saved key accepted at frame 1. Both were corrected and retested.
- Unity compilation, Burst, C/managed ABI correspondence and original user workloads were not executed.

## MainTest ALU-8 baseline

`benchmark TestData/Projects/MainTest ALU-8 50000 21` with .NET 10.0.11 Release on this Windows x64 host. Each sample uses 1,024 warm-up steps, 50,000 measured real steps, seed 21 and identical fixed seeded inputs. Benchmark comparisons occur outside the timed interval. All final full-state comparisons passed. The circuit had 396 builtin gates, 2,134 slots and 1,609 IR arrival edges. Retained managed backend payload was estimated at 405,100 bytes, excluding VM headers, caller-owned descriptions and allocator/OS overhead.

| Variant | Reference SPS across three runs | Managed IR SPS across three runs |
| --- | --- | --- |
| Baseline | 75,322 / 73,447 / 72,951 | 47,026 / 47,364 / 47,771 |
| One slot lease and span per batch | 66,883 / 72,481 / 75,155 | 45,666 / 46,535 / 47,726 |

The slot-lease experiment was checked separately against stock and retained full-state parity, including edits and the agreeing-driver batch. The benchmark did not establish a throughput gain. Per-access slot handling was restored. These samples establish a slower but verified managed IR baseline for this workload.

## Managed performance phase

### Method

The host CPU was verified as an AMD Ryzen 5 5600. All timing runs used Release on .NET 10.0.11, seed 21, 2,048 warm-up frames and separate processes for each variant. Tiered compilation was disabled in the repeated timing runs to avoid tier transitions within the measurement. Switching input holds each of 32 seeded patterns for 64 frames. Each throughput comparison uses the median of three runs, with left/right order alternated. Snapshots are outside the timed interval. Create time includes graph construction, IR compilation and instance initialization. Create allocations and stepping allocations are the measured current-thread managed bytes. Process working set is an instantaneous resident byte count after stepping. Retained bytes are an IR payload estimate. The reference implementation supplies no retained payload estimate.

### Throughput by workload

| MainTest circuit and input | Frames per run | Reference SPS | Initial IR SPS | Retained IR SPS | Retained gate evaluations |
| --- | ---: | ---: | ---: | ---: | ---: |
| ALU-8 steady | 80,000 | 75,039 | 39,408 | 60,831 | 160,000 |
| ALU-8 switching | 80,000 | 74,815 | 40,288 | 61,288 | 406,060 |
| MEM-256 switching | 5,000 | 8,518 | 5,334 | 7,706 | 222,679 |
| RAM-sync switching | 700 | 816 | 609 | 855 | 243,740 |
| DISP-7 switching | 100,000 | 434,162 | 232,771 | 351,316 | 163,387 |
| BuzzTest switching | 600,000 | 2,136,075 | 1,999,905 | 2,051,715 | 600,000 |

Reference and initial IR are from the initial array experiment. Retained IR medians are from the control of the final fanout trial. The timings characterize this host and input trace. Every measured frame was a real frame, with zero logically advanced frames and zero managed stepping allocation in all timing samples. Initial IR gate evaluations were 31,680,000 for each ALU-8 sample, 15,160,000 for MEM-256, 18,623,500 for RAM-sync, 7,200,000 for DISP-7 and 600,000 for BuzzTest.

### Isolated changes

| Change | ALU-8 switching SPS before → after | MEM-256 SPS before → after | DISP-7 SPS before → after | Outcome |
| --- | ---: | ---: | ---: | --- |
| Managed slot arrays | 40,288 → 49,599 | 5,334 → 6,271 | 232,771 → 289,463 | Retained |
| Linear schedule replay | 46,200 → 54,135 | 6,307 → 6,813 | 287,106 → 316,365 | Retained |
| Two-level pure-gate activity | 54,081 → 61,942 | 6,769 → 7,564 | 316,764 → 346,752 | Retained |
| Reuse source signal across fanout | 61,288 → 59,730 | 7,706 → 7,656 | 351,316 → 331,440 | Reverted |

Each row is a separate paired experiment. Every candidate passed the development differential suite before timing. The final fanout trial retained parity on the repeated-self-arrival fixture and all existing checks. Its throughput did not improve, so the previous per-arrival signal load was restored. The fixture remains.

### Compilation and memory

Five cold construction samples per case before and after compiler topology pre-sizing. IR compile time is a subset of instance creation. Construction allocates the editable graph and temporary buffers in addition to retained tables.

| Circuit | IR compile ms before → after | Instance create ms before → after | Create bytes before → after | Process working set after stepping before → after | Retained IR payload |
| --- | ---: | ---: | ---: | ---: | ---: |
| ALU-8 | 7.26 → 6.46 | 16.39 → 15.50 | 1,462,864 → 837,496 | 57.3 → 56.9 MB | 427,408 B |
| MEM-256 | 14.35 → 8.39 | 24.57 → 18.49 | 8,209,384 → 5,343,960 | 65.7 → 62.7 MB | 2,713,913 B |
| RAM-sync | 46.55 → 34.79 | 71.06 → 59.31 | 70,169,048 → 47,379,664 | 123.4 → 112.9 MB | 24,033,127 B |

The initial reference run had an approximately 82.3 MB process working set on RAM-sync. Retained IR payload grew for replay and dirty tracking. The observed reduction in the post-warm-up process footprint accompanies lower construction allocation. These measurements do not measure L1, L2 or L3 misses.

### Profile and counters

EventPipe sampled thread stacks on ALU-8, MEM-256 and DISP-7 for both initial engines. The traversal method was the deepest named managed frame in 92%, 92% and 67% of managed IR stepping time respectively, compared with 82%, 88% and 62% for reference traversal. Those frames include JIT-inlined work. Named propagation, receive, aligned slot access and dispatch appeared in both larger and smaller profiles. The paired array and replay experiments isolated throughput costs within that combined traversal time.

All timed MEM-256 and RAM-sync samples retained 255 and 2,040 PCG draws per frame respectively. Each of those frames made the same System.Random reseed call. The representative timed runs observed zero schedule swaps. Dynamic reorders remain exercised by the synthetic feedback tests.

WPR enumerated data-cache access and miss events. Starting a short named PMU trace failed with `0x80070005` in both the sandbox and the escalated command. The host reported no running recording afterward. Hardware cache miss and instruction/cycle counter values remain unavailable. [Microsoft PMU collection method](https://learn.microsoft.com/en-us/windows-hardware/test/wpt/recording-pmu-events)

### Native layout check

MinGW64 GCC 16.1.0 compiled the C11 ABI probe with `-march=znver3 -mavx2 -mbmi -mbmi2 -mpopcnt`, warnings as errors, and the executable exited 0. It reported revision 2 and a 296-byte context. The managed development check agreed on the revision and layout. This probe checks representation. Native and Burst stepping are pending.

### Retained build verification

The retained Release solution built with zero warnings and errors. For each backend the development suite matched 14,008 synthetic and 650 MainTest snapshots against unchanged stock. Live edits, short memory copy failure, wide fanout, aligned storage and agreeing-driver batch checks also passed. Separate retained IR runs matched stock for 206 MEM-256, 26 RAM-sync and 306 CONTROL UNIT snapshots at seed 21.

A separate EventPipe run exercised BuzzTest for 3,000,000 real frames per backend. Both evaluated 3,000,000 buzzer operations and performed 3,000,000 System.Random reseeds with no PCG draws. NotifyAllNotesRegistered accounted for 26.8% of identified managed IR stepping samples and 36.3% of identified reference stepping samples. Buzzer audio work remains active and is not a candidate for pure-logic gating.

## Scalar native and ordered arrival phase

### Bottleneck investigation

The earlier 68.08× reduction in MEM-256 gate evaluations and roughly 1.44× cumulative managed throughput improvement describe different amounts of work. The dirty-gate experiment itself improved paired throughput from 6,769 to 7,564 SPS. The 50,000-frame retained trace still consumed 12,750,000 PCG draws, and 97.6% of named stepping time was attributed to ExecuteSchedule and its inlined work. A separate no-inline diagnostic build attributed 80.5% to Propagate, 17.1% to ExecuteSchedule and about 0.3% to named Evaluate. This second trace perturbs inlining. It does not establish separate uninstrumented cycle costs for PCG, dirty tracking or signal metadata. Windows WPR was present, the prior PMU attempt was denied, and the live session query listed no active PMU sources. xperf and the AMD profiler CLI were unavailable. No hardware cache statistics were recorded.

### Scalar implementation and flat delivery

Median SPS across three Release runs per variant with tiered compilation disabled, seed 21, selected input patterns held for 64 frames and 2,048 warm-up frames. The initial scalar and flat scalar stages were measured separately. Each tested step was real, skipped and logical-only counts were zero, and measured managed stepping allocation was zero.

| MainTest workload | Timed frames | Retained managed | Initial scalar | Flat scalar |
| --- | ---: | ---: | ---: | ---: |
| ALU-8 | 40,000 | 63,178 | 102,088 | 147,814 |
| MEM-256 | 6,000 | 7,804 | 13,245 | 19,598 |
| RAM-sync | 450 | 817 | 1,483 | 2,118 |
| DISP-7 | 60,000 | 350,595 | 646,983 | 859,270 |
| BuzzTest | 300,000 | 2,044,528 | Managed fallback | Managed fallback |

The flat scalar MEM-256 run executed 5,940 frames in 150 native transitions and 60 frames through the managed scheduler. It evaluated 266,464 builtin operations and consumed 6,000 System.Random reseeds and 1,530,000 PCG draws. The initial scalar implementation used the same 150 native calls. The isolated scalar-to-flat MEM-256 comparison was 13,181 to 19,598 SPS. The flat median was about 2.51× the retained managed median in the contemporaneous comparison.

### ISA experiment and dense input

A native Windows objdump confirmed SHLX, SHRX and ANDN in the BMI trial, and AVX2 integer instructions in the Zen 3 build. The standalone BMI trial showed little or mixed gain and is not delivered as a separate variant. No POPCNT-using execution path was established. A CPU-guarded Zen 3 build is available for evaluation. The portable scalar remains the default. The optional compiler-generated SIMD path retained stock parity. There is no unconditional target-specific execution on a portable build.

| Workload | Portable scalar median SPS | BMI-only trial median SPS | Zen 3 median SPS |
| --- | ---: | ---: | ---: |
| MEM-256 switching, 6,500 frames | 20,608 | 20,207 | 20,883 |
| MEM-256 dense, 6,500 frames | 17,681 | 17,774 | 18,488 |
| ALU-8 switching, 50,000 frames | 149,261 | 150,724 | 155,226 |
| ALU-8 dense, 50,000 frames | 113,249 | 115,614 | 118,484 |

The MEM-256 dense trace changed external inputs every frame. It performed 4,992,920 gate evaluations and 6,435 native calls. The corresponding switching trace performed 288,344 gate evaluations and 163 native calls. Each drew 1,657,500 PCG values. The dense and switching throughput difference includes increased gate activity as well as increased calls. In the guarded retest, RAM-sync medians were 2,143 scalar and 2,123 guarded Zen 3 SPS. DISP-7 medians were 877,647 and 885,141 SPS. These differences were small relative to run-to-run variance.

### Physical alias and persistence

The physical-alias trial pooled only non-root input slots whose current state was disconnected and whose slots had no arrival writers. Two such inputs shared one value cell in a synthetic fixture with 205 frames of stock parity. The general development suite also passed. RAM-sync shared 28 cells and measured about 1,870 SPS against 2,118 SPS for flat scalar in the preceding matched workload experiment. Projection and shadow buffers increased retained payload from 27,738,335 to 28,702,839 bytes. MEM-256 and ALU-8 found zero eligible aliases. The alias variant was discarded.

The opt-in native routing artifact passed cross-name reuse, corruption regeneration and wiring invalidation. Separate processes recorded a miss followed by hits. A first cold write and two warm loads took 58.42 / 44.35 / 44.13 ms to create MEM-256 instances and 114.05 / 87.58 / 91.01 ms for RAM-sync. The uncached flat medians were 35.65 ms and 68.61 ms respectively. This artifact enables persistence for further development. It does not improve startup on these measured circuits and remains explicitly off by default.

### Build and parity

Both final DLL configurations passed the revision 2 core ABI and versioned companion checks and completed the full development suite. Each backend matched stock across 14,008 synthetic and 650 MainTest snapshots per run. Native agreeing-driver coverage asserted 202 native frames and three calls in a 205-frame batch crossing three stock boundaries. Live edit, short memory copy, wide fanout and cache recovery diagnostics passed. A temporary benchmark variable collision produced CS0136 and was corrected before execution. The MSYS objdump wrapper failed under the restricted shell. Disassembly used MinGW64's native objdump successfully.

A fixed-input transition probe held the seed and all stimulus constant and compared one outer batch against individual frame calls. ALU-8 over 50,000 frames used 501 versus 49,500 native calls at medians of 153,877 versus 150,909 SPS. MEM-256 over 6,500 frames used 66 versus 6,435 calls at medians of 20,399 versus 20,631 SPS. The count reduction was real, while transition time was a small part of these workloads. Both modes allocated zero managed stepping bytes and matched full final snapshots. Separate final scalar comparisons matched 26 RAM-sync and 306 CONTROL UNIT snapshots against stock.

## December 7 native builtin development checks

The portable Windows x64 scalar DLL and standalone .NET Release solution compiled successfully with zero .NET warnings or errors. With native loading required, Reference, CompactIrManaged and NativeScalar each matched stock across 14,658 full-state snapshots (14,008 synthetic and 650 MainTest). Two focused checkpoints covered PULSE and KEY, then RAM and ROM. Each focused check matched 206 full-state snapshots with 202 native and three managed frames. RAM and ROM additionally matched the partial fault state and next completed frame after an invalid address in a ten-frame request.

The isolated on-disk copies of SUBLEQ-16 Complete, TTA32-DC and TTA32-SC each matched 206 stock snapshots (205 frames at seed 21) using the existing headless verifier. For steady-input smoke timings, the existing benchmark warmed up 2,048 frames and timed 512 frames at seed 21 per backend. Each row is one paired sample. These traces measure simulator execution and are development diagnostics. They do not exercise an independently supplied CPU program or constitute independent qualification.

| Workload | Managed SPS | Native scalar SPS | Evaluated frames | Native frames | Managed fallback frames | Actual gate evaluations (each backend) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| SUBLEQ-16 Complete | 5,166 | 9,945 | 512 | 507 | 5 | 153,088 |
| TTA32-DC | 2,807 | 5,639 | 512 | 507 | 5 | 233,003 |
| TTA32-SC | 4,843 | 7,455 | 512 | 507 | 5 | 175,147 |

Each CPU timing ended with matching full snapshots and zero timed managed stepping allocations, logically advanced frames or skipped frames. The five fallback frames per CPU were managed reorder boundaries. Each completed native frame used one C call because the circuits contain addressed memory.

MainTest control runs used the same warmup and seed, then timed 10,240 evaluated frames per backend with inputs changed every 64 frames. Each sample finished with matching full snapshots, zero timed managed stepping allocations and zero skipped or logically advanced frames. These are single paired measurements collected during the development session and include ordinary machine load variation.

| Workload | Managed SPS | Native scalar SPS | Native frames | Managed fallback frames | Actual gate evaluations (each backend) |
| --- | ---: | ---: | ---: | ---: | ---: |
| RAM-sync | 284 | 1,248 | 10,138 | 102 | 3,657,160 |
| ALU-8 | 40,912 | 114,316 | 10,138 | 102 | 51,970 |

Both MainTest control runs used 256 native calls per timed sample. The CPU-copy timings exercise the addressed-memory one-frame call path separately.

## Fault-aware batching trial

Release build completed with zero warnings and errors. All three backends again matched 14,658 full stock snapshots each. A seeded ROM fault after two successful frames matched stock and scalar stepping, including pending pin arrivals, the PCG draw in the faulting frame and recovery across reorder boundaries. First-frame RAM/ROM fault and recovery also matched. The first mid-batch run exposed a diagnostic issue where the stock adapter omitted draws on an exception. The adapter now counts them without modifying the stock simulator. The seeded Random preview also matched plain System.Random with mixed ranged and byte draws after a partial commit.

Full-state checks on isolated CPU copies ran 522 frames with seven full checkpoints for each binary and workload. Each binary matched stock at every checkpoint, and both produced identical full snapshots. The batched candidate executed 516 native and six fallback frames in 11 native calls, where the retained binary used 516 calls.

Performance used the portable scalar DLL, seed 21, steady input, a 2,048-frame warmup and 8,192 timed frames. Five separate process pairs per circuit alternated the execution order. Each sample evaluated all 8,192 frames, with 8,110 in C and 82 in the managed reorder path. Every sample used zero managed bytes during stepping, advanced zero frames logically and skipped zero frames. The candidate reduced the call count from 8,110 to 83 on every workload.

| Isolated CPU copy | Retained median SPS | Batched median SPS | Gate evaluations per sample |
| --- | ---: | ---: | ---: |
| SUBLEQ-16 Complete | 10,690 | 10,589 | 2,449,408 |
| TTA32-SC | 9,811 | 10,094 | 2,802,347 |
| TTA32-DC | 6,110 | 6,240 | 3,728,043 |


A confirmation run on SUBLEQ-16 used seven alternating pairs of 16,384 timed frames, with the same warmup and affinity mask for both binaries. The retained scalar median was 10,614 SPS and the batched median was 10,534 SPS. Five of seven pairs were slower with batching. Each sample evaluated all frames with 16,220 native frames, 164 fallback frames, 4,898,816 gate evaluations, zero managed stepping bytes, and zero skipped or logically advanced frames. Calls were 16,220 with the retained scalar build and 165 with batching. The runtime change was reverted based on the repeated SUBLEQ-16 regression. The compiled stock diagnostic changes are retained.

## Scalar native reorder execution

The portable Windows x64 C kernel and standalone Release solution compiled with zero .NET warnings or errors. The strengthened native-coverage assertion first failed on revision 4. With revision 5, each backend matched 14,658 general full-state stock snapshots, including synthetic feedback at two seeds. All four targeted builtins matched 206 snapshots per component and executed all 205 frames natively. Directed ROM diagnostics matched stock on startup and periodic address faults and on recovery, with the faulting call excluded from the completed native frame count.

On isolated copies of all three CPU projects, the candidate and retained e88e9d1 each matched stock at seven full checkpoints across 522 frames (seed 21). Their full snapshots matched each other. The candidate used 522 native calls and zero fallback frames. The retained binary used 516 native calls and six managed frames.

Five alternating process pairs per circuit used seed 21, steady input, a 2,048-frame warmup and 8,192 timed frames. In every timed sample the candidate ran 8,192 native frames in 8,192 calls with zero fallback, versus 8,110 native frames in 8,110 calls plus 82 managed frames at e88e9d1. Both runs evaluated every frame and recorded zero skipped frames, logically advanced frames and managed stepping bytes.

| Isolated CPU copy | Retained median SPS | Native reorder median SPS | Gate evaluations in either run |
| --- | ---: | ---: | ---: |
| SUBLEQ-16 Complete | 10,516 | 10,654 | 2,449,408 |
| TTA32-SC | 9,103 | 10,416 | 2,802,347 |
| TTA32-DC | 6,148 | 6,206 | 3,728,043 |

Throughput fluctuated between pairs, particularly on TTA32-SC. The series established full native frame coverage with no meaningful representative throughput regression. Estimated retained payload increased by 225,728 bytes for SUBLEQ-16, 241,184 bytes for TTA32-SC and 414,656 bytes for TTA32-DC from the new per-chip metadata.


## December 11 desktop and loaded CPU baseline

The VisualFix player and the clean Unity source reproduction matched the original bundled ABI v5 DLL hash. The preserved copy matched all 131 original files. The original source rebuilt with Unity 6000.0.46f1 Mono after a sandboxed licensing IPC timeout. The successful reproduction used an isolated project and a fresh output location. Source checkpoint 5e2d258 captures the VisualFix delta. Inspection source d613037 added isolated save data and 5b612dc closed the renderer's standalone buffer lifetime.

Runtime desktop observations were RAM-sync buses and seven-segment displays, nested register inspection, pause/single-step/resume, and switching from MainTest to the complete SUBLEQ project. The desktop preferences panel showed 9,717 SPS at a 10,000 SPS idle cap. DirectIR SUBLEQ readback sampled about 0.015–0.025 ms per visual frame with 100 bindings. The renderer shutdown warning reproduced 17 times in the baseline and zero times in the fixed build after opening RAM-sync. No link to simulation throughput was established.

Native Buzzer ABI v6 and DOT/RGB ABI v7 each built cleanly and passed the standalone suite with 14,658 full snapshots per backend. The display diagnostics each ran 201 native frames with four ordered fault attempts. The Buzzer diagnostics covered mixed pitches, first-frame silence, invalid pitch, resume, fading and native frame counts. The follow-on audio lifecycle change also passed the suite. Against the actual Unity v7 player (source 1d5bb63), a BuzzTest note produced nonzero AudioUnity sample peaks. A pitch change changed peak from 0.022640 to about 0.013246, pause faded to zero at fixed frame 2489, resume restored the note, and clearing volume faded to zero while simulation advanced. Reported native steps and total steps were equal.

Three paired b6d37fc runs of actual loaded PrimeSieve768 timed 81,920 evaluated frames and 228 retired instructions per sample after 2,000 warm-up frames. Native SPS samples were 10,710.5, 11,003.5 and 10,664.4 (median 10,710.5). Compact managed samples were 5,476.8, 5,487.8 and 5,800.5 (median 5,487.8). This is a 1.95x native-to-managed ratio for that trace. Both allocated zero managed stepping bytes and evaluated 31,706,670 gates. Every native frame used one call. There were zero native fallback frames, skipped frames and logical advances. The no-timing runner checked six full stock/native states for each available program and verified the entire 1,024-word preload.

Program-only instruction research in the separate scratch interpreter found that the supplied SHA256-16 Fast BIN and HEX each reach the stable loop at 0192 after 13,646,345 instructions, and produce AD23218553F8DDD9B9C6839F3788FA389819119269B638497025B6C624420314. PrimeSieve768 reached 00CF after 20,313 instructions with independently checked count 135, last prime 761 and completion status 1. This is separate from execution of those programs in DLS.

## Native propagation work profile and first candidates

A separate counter-instrumented ABI v7 DLL observed 40,960 loaded PrimeSieve768 frames. It recorded 767,754,240 deliveries, 5,908,109 actual signal changes (0.77%), 1,966,080 deliveries after the first arrival of a frame, 680,099,840 readiness increments, 288,890,880 readiness resets, 287,621,120 resets of nonzero state, and 409 reorder frames. There were 317,149,371 flat replay operations, including 7,380,282 without routes and 4,055,100 builtin operations without routes. The evaluator considered 257,474,560 builtins and evaluated 15,853,229. Counter instrumentation is excluded from the throughput table.

Three alternating runs per variant used the identical ABI v7 engine baseline and stimuli. The loaded trace was 40,960 timed frames after 2,000 warm-up frames. Each native sample evaluated and called C for all 40,960 frames, retired 114 instructions, evaluated 15,853,229 gates, and allocated zero managed stepping bytes. There were no fallback, logically advanced or skipped frames. The headless development suite passed for each variant against 14,658 stock snapshots per backend and the directed live-edit, ordering, builtin, audio and fault checks.

| Workload | v7 baseline SPS | Elide unchanged slot store | V8 single-driver counter | V9 single-driver counter plus fixed identity |
| --- | ---: | ---: | ---: | ---: |
| Loaded PrimeSieve768 | 11,176 | 11,587 | 11,535 | 11,614 |
| TTA32-DC | 6,563 | 6,872 | 6,841 | 6,840 |
| TTA32-SC | 10,937 | 11,282 | 11,306 | 11,459 |
| RAM-sync | 2,184 | 2,132 | 2,301 | 2,241 |
| MEM-256 | 20,312 | 20,898 | 21,416 | 20,555 |
| ALU-8 | 148,507 | 154,478 | 156,962 | 158,610 |
| DISP-7 | 833,940 | 882,018 | 725,066 | 875,410 |

Eliding unchanged values preserved every ordered delivery, arrival record, readiness event and RNG call. The median paired gains were 3.81% on the loaded CPU and 3.15% to 5.77% on TTA, MEM-256, ALU-8 and DISP-7. RAM-sync was noisy with a +0.45% median paired change despite a lower median across separate samples. The store change was retained. V8 was rejected as delivered after a 12.37% paired median regression on DISP-7. V9 eliminated repeated single-driver identity writes and entered a follow-on comparison against the retained store change.

## Fixed-order readiness replay

The portable ABI v10 readiness candidate and the ABI v7 direct L0 dirty candidate both compiled and passed full-state stock parity (14,658 per backend), the existing timed audio diagnostics, and address-fault and topology-edit checks. The timing matrix below uses three alternating batches per workload and the same untimed setup and inputs as the previous series. All timed calls used the native evaluator with zero fallback, skipped or logically advanced frames, and zero managed stepping allocations. The loaded runs evaluated all 40,960 frames in 40,960 native calls, retired 114 instructions and evaluated 15,853,229 gates. The six full stock/native checkpoints also matched on the loaded readiness candidate.

| Workload | Retained unchanged-store SPS | V9 identity SPS | V10 readiness replay SPS | Direct L0 dirty check SPS |
| --- | ---: | ---: | ---: | ---: |
| Loaded PrimeSieve768 | 11,511 | 11,538 | 15,963 | 11,621 |
| TTA32-DC | 6,876 | 6,885 | 9,416 | 6,843 |
| TTA32-SC | 11,307 | 11,463 | 15,252 | 11,292 |
| RAM-sync | 2,279 | 2,196 | 2,958 | 2,297 |
| MEM-256 | 20,828 | 21,313 | 27,130 | 21,313 |
| ALU-8 | 153,025 | 156,296 | 210,765 | 154,361 |
| DISP-7 | 877,876 | 878,840 | 1,143,951 | 874,291 |

Readiness replay was retained. Its median paired gains were 38.93% loaded, 36.94% TTA32-DC, 34.29% TTA32-SC, and 29.23% to 36.54% across the remaining workloads. V9 was rejected after inconsistent position in the follow-on comparison, including a -2.92% paired RAM-sync result. The direct dirty-word path was also left out. At +0.96% loaded, its gains were small and the TTA and DISP cases mixed. It preserved the bitmap invariant and can be revisited only on stronger evidence.

## Deferred single-arrival records

Portable ABI v11 passed 14,658 full-state stock snapshots per backend and the directed diagnostics, including partial frames, reorder failures, live edits, rebooted audio and addressed displays. Loaded PrimeSieve768 matched all six stock/native checkpoints. The staged desktop projection also received an independent source review of observer correctness.

Three paired rounds at matching stimuli compared the baseline ABI v10 to v11. All 40,960 loaded frames per sample ran in C, using 40,960 calls, retiring 114 instructions and evaluating 15,853,229 gates with no stepping allocations, fallback, skips or logical advances.

| Workload | ABI v10 portable median SPS | ABI v11 portable median SPS | Median paired increase |
| --- | ---: | ---: | ---: |
| Loaded PrimeSieve768 | 15,873.5 | 27,229.2 | 71.78% |
| TTA32-DC | 9,298 | 17,219 | 83.94% |
| TTA32-SC | 15,456 | 29,492 | 90.65% |
| RAM-sync | 2,969 | 5,524 | 85.62% |
| MEM-256 | 26,626 | 55,422 | 108.20% |
| ALU-8 | 206,877 | 367,669 | 75.91% |
| DISP-7 | 1,123,486 | 1,981,735 | 76.39% |

The retained optimization only defers derivable single-arrival records. It delivers all signals and retains ordered multi-driver contention, PCG and other updates. The entire target record is published before stock reordering, snapshots and managed execution. Fault handling publishes the preceding complete frame and the exact current prefix. Staged DirectIR readback projects only the bound source and owner IDs.

## Compiler-only ABI v10 comparison

GCC 16.1 portable PGO trained on separate TTA32-DC, ALU-8 and BuzzTest runs. Its held-out loaded PrimeSieve768 median was 19,001.8 SPS versus 15,878.2 for plain portable (+19.67% median paired). Held-out TTA32-SC, RAM-sync, MEM-256 and DISP-7 gained 15.17%, 15.26%, 15.17% and 23.33%. The Zen 3 instruction build was mixed, at +3.16% loaded and -1.82% held-out TTA32-SC, with +2.72% to +7.63% elsewhere. Both compiler variants passed the full-state suite. The default stays portable. AVX2, BMI1, BMI2, FMA and POPCNT were detected on the host. WPR listed cache and branch PMU sources. This campaign has no measured hardware counter values.

## Retained optional ABI v11 profile build

The reproducible build script used GCC 16.1.0 with the same portable O3, x86-64 and znver3 tuning flags. It generated profiles on TTA32-DC, ALU-8 and BuzzTest with seed 113, then rebuilt the same source with profile use and correction. The held-out matrix used seed 21. PGO passed the standalone full-state development suite and retained all native frame, call, allocation and work counters.

| Held-out workload | Portable median SPS | Portable PGO median SPS | Median paired increase |
| --- | ---: | ---: | ---: |
| Loaded PrimeSieve768 | 26,622.9 | 33,036.3 | 24.09% |
| TTA32-SC | 27,143 | 34,566 | 18.52% |
| RAM-sync | 5,481 | 6,286 | 14.83% |
| MEM-256 | 55,122 | 61,889 | 11.47% |
| DISP-7 | 2,003,787 | 2,310,251 | 17.09% |

The loaded comparison used 40,960 measured native frames per sample, 114 retired instructions and zero managed stepping allocations. The PGO DLL SHA-256 was 3229B0C6478C52BE89BF97CAA4F50B3E3EC65CDF9E444A300216F4C90C997792. Default builds keep the unprofiled portable scalar path.

## Optimized desktop and completed PrimeSieve768

Unity 6000.0.46f1 rebuilt the player from the isolated DirectIR source. The bundled ABI v11 PGO DLL matched the verified SHA-256. The actual player opened RAM-sync and a nested REGISTER-8, displayed live buses and seven-segment readback, and kept running natively while a temporary NAND and input connection were added. The new wire changed with its input and disappeared on undo. Visual readback and native counters continued, with no simulation errors or ComputeBuffer warnings on shutdown. This smoke ran at the fixture's configured speed during the long readback. It was excluded from desktop throughput measurements.

The long loaded PrimeSieve768 run used the same 10-frame master half-period, exact original circuit copy and genuine 223-word image. It verified all 1,024 words at load and 7,500,000 evaluated frames after sending the programmer's R command. Final readback was frame 7,500,320, PC 00D1, and 20,833 retired instructions. RAM 00FA was 0087 (135 primes), 00FB was 02F9 (761), and 00FC was 0001 (success). The stable instruction-level loop begins at 00CF, with fetch words at 00CF–00D1. The terminal result agrees with independently computed trial division and the separate instruction interpreter. This long diagnostic was excluded from TPS measurements.

A structural probe after a verified loaded checkpoint counted 7,821 ordinary replay operations and 18,744 deliveries. Of those, 7,458 operations and 18,330 deliveries were in consecutive pure or delivery-only spans containing only deferred single-driver routes. There were 198 candidate spans, with 6,684 operations in runs of at least eight and a maximum run of 2,212 operations. These are candidates for a dirty-group proof, with dynamic dependency and fault coverage still required.

## ABI v12 schedule elision and dense guard

The prototype without the guard increased portable loaded PrimeSieve768 from 26,746.1 to 70,884.7 SPS in three 40,960-frame pairs, but its PGO variant lost roughly 15% on dense ALU inputs. The adaptive version switches to ungrouped fixed-order replay if the first eight ordinary frames elide less than one eighth of the whole schedule. Reorders and faults invalidate the watches. This recovered most of the dense cost.

Three held-out paired rounds used the same Ryzen 5 5600, seeds and stimuli. Loaded runs measured 81,920 evaluated frames each.

| Workload | ABI v11 PGO median SPS | Adaptive ABI v12 PGO median SPS | Median paired change |
| --- | ---: | ---: | ---: |
| Loaded PrimeSieve768 | 32,608.8 | 81,775.7 | +150.00% |
| TTA32-DC | 20,634 | 41,068 | +96.71% |
| TTA32-SC | 34,177 | 138,968 | +306.61% |
| RAM-sync | 6,427 | 6,521 | +1.46% |
| MEM-256 | 62,676 | 80,580 | +27.64% |
| ALU-8 switching | 445,220 | 2,098,845 | +368.98% |
| ALU-8 dense | 199,160 | 194,535 | −2.58% |
| DISP-7 | 2,297,542 | 11,151,473 | +378.98% |
| BuzzTest | 1,390,340 | 1,413,610 | +0.80% |

Each loaded sample ran 81,920 native and evaluated frames in 81,920 calls, retired 228 instructions, evaluated 31,706,670 gates and elided 446,552,786 schedule operations. Timed stepping allocated zero managed bytes. No frames fell back, skipped or logically advanced. In the second TTA32-DC pair, retained backend payload grew from 11,752,679 to 12,319,199 bytes, with process working set of 81,428,480 and 81,133,568 bytes respectively. Compile times for that pair were 25.53 and 26.93 ms. Process working set includes the host and varied between runs. No PMU statistics were collected.

The adaptive build passed the 14,658 full-state stock comparisons per backend, the additional 470 directed two-seed comparisons including a fault after clean-span elision, and the loaded six-checkpoint development trace. The dense ALU-8 development comparison used the managed evaluator and matched full final state. The verified profiled DLL SHA-256 is 7C815D3AD7CDD11CEA85012DF58AB5911B35976274C86607058F4DB52C080A03.

## December 12 matched desktop and headless profiling

The ABI v12 PGO DLL was identical in .NET 10 and Unity 6000.0.46f1 Mono. Seed 21, the real 1,024-word RAM initialization and readback, programmer INIT/R, the internal clock period of three, and the ten-frame external master half-period were held constant. Each sample timed 409,600 evaluated native frames after 2,000 running warm-up frames. Every sample retired 1,138 instructions with 409,600 native calls and zero fallback, skips, logical advances or timed thread allocations. Desktop had full running player visualization. All 24 desktop final states matched their corresponding headless full snapshots across three paired rounds.

| Mode | PrimeSieve768 median SPS | Factorial69 median SPS |
| --- | ---: | ---: |
| Current desktop, 100K cap | 60,111.6 | 61,496.9 |
| Desktop uncapped | 66,908.4 | 67,833.4 |
| Desktop uncapped, audio timing disabled for diagnosis | 68,809.4 | 69,634.9 |
| Desktop uncapped, 10 frames per Unity bridge call | 72,307.7 | 73,101.2 |
| Headless, audio timing enabled | 77,809.0 | 78,586.8 |

Capped PrimeSieve medians were 6,814 ms wall, 5,702 ms inside the managed core call including native evaluation, 823 ms pacing, 39 ms visual synchronization, and 12 ms waiting for the bridge lock. Capped Factorial69 medians were 6,660, 5,530, 843, 35 and 12 ms respectively. The capped trace exceeded the user-observed 49K plateau on this matched input, and the cap accounted for a reproducible portion of the gap. The instrumentation does not split managed core time from native C time. The diagnostic 10-frame bridge option kept the existing one native call per addressed-memory frame. Audio-disable and bridge batching were measurement controls.

The independent machine-code interpreter reached the stable loop at 029D after 123,190 instructions for the genuine Factorial69 image with SHA-256 27E20B2BB7CFDA7210FA37B4CD62F5F7666A3AD08A8D2C0F365635E128118EAC. RAM 02A0–02A3 was 0001, 0045, 0019 and E996, matching the user-reported desktop result. The 25 base-10,000 words at 03E7–03FF reconstructed the independent BigInteger result of 69!. These are development measurements and independent program-output calculations.

## Deadline pacing and native group geometry

Three alternating pairs used the same 409,600-frame loaded desktop traces and stage timers. Only the pacing strategy differed within each pair.

| Workload | Per-tick wait SPS | Deadline SPS | Median paired gain |
| --- | ---: | ---: | ---: |
| PrimeSieve768 | 60,725.0 | 71,438.7 | 17.64% |
| Factorial69 | 61,811.1 | 69,715.8 | 12.90% |

PrimeSieve pacing time fell from 842 to 24 ms and Factorial69 from 869 to 24 ms. Both programs matched all six paired full final states. The separate 10,000 SPS cap delivered 10,000.5 SPS with deadline pacing over 50,000 frames, compared with 9,727.8 previously. The deadline calculation includes work spent on other parts of the loop, with a bounded catch-up window after stalls. The timed core, audio and input behavior stayed enabled.

Adaptive span sizing uses ceil(schedule operations / 64), bounded to 128–512 operations. It changed only C plan construction. In the separate 3-round PGO matrix it raised isolated TTA32-DC from 38,792 to 53,910 SPS (+38.88% paired), RAM-sync by 5.74%, and PrimeSieve768 from 79,677.4 to 81,926.2 SPS (+2.26% paired). Factorial69 was flat (−0.29% paired). Dense ALU-8 and BuzzTest varied by −1.26% and −1.98%. The portable comparison also gained 41.54% on TTA32-DC. Constant 64, 256 and 512 widths and the earlier single-arrival-only span loop remain scratch alternatives. In the prior direct pairs, the span loop improved loaded throughput but regressed RAM-sync by 5.36%.

Geometry PGO passed 14,658 stock full-state snapshots per backend, the 470-snapshot fault/dirty diagnostic, and six full stock Factorial69 checkpoints. The ordinary Unity 6000.0.46f1 player selected native scalar, displayed the complete CPU buses and seven-segment readback, paused at step zero, advanced to one, resumed, and exited without a simulation or renderer shutdown error. The smoke did not run a loaded timing sample.

The unmodified historical desktop log also showed workload dependence. Among 284 consecutive five-second samples with at least 90 view bindings, windows below 440 gate evaluations per frame had median 73,451 SPS. Samples at 440–499 had 60,746 SPS, while 500–599 had 53,142 SPS. The log did not identify the loaded image for each window. This motivates a separate later-program test under identical inputs.

The agreeing-driver PCG candidate preserved exact words and advances in its focused 50,000-arrival diagnostic. In the representative PGO matrix it gained only 2.71% on loaded PrimeSieve, lost 2.87% on MEM-256 and lost 0.64% on the contention-heavy RAM-sync. It remains in scratch. The fused NAND and stable fanout candidates are being evaluated separately.

## Fused NAND and stable ordered fanout

The first fusion avoids generic NAND dispatch and shares a single value across all deferred single arrivals from its output. Portable fusion improved PrimeSieve768 by 10.50% and Factorial69 by 8.79% against portable ABI v12, but the same PGO trial regressed dense ALU-8 by 5.33% and RAM-sync by 3.64%. Adding a dense held-out-style training fixture improved the dense case, but cost 6.71% on TTA32-DC against the first fusion profile. Neither was selected in isolation.

The stable-fanout extension retains complete first delivery, then avoids traversal when compile-time exclusive-writer checks and current output prove an unchanged value at every destination. Compared with portable fusion, it gained 17.31% on PrimeSieve768 and 19.30% on Factorial69. In the corresponding PGO comparison the paired gains were 11.19% and 8.82%. The combined profile below also uses the retained schedule-dependent group sizing.

| Workload | Geometry PGO median SPS | Combined PGO median SPS | Median paired change |
| --- | ---: | ---: | ---: |
| Loaded PrimeSieve768 | 81,821.3 | 101,785.6 | +24.32% |
| Loaded Factorial69 | 80,744.2 | 101,391.9 | +25.34% |
| TTA32-DC steady | 53,429 | 75,316 | +42.76% |
| TTA32-SC steady | 140,678 | 155,328 | +11.27% |
| RAM-sync switching | 6,854 | 8,569 | +24.54% |
| MEM-256 switching | 77,976 | 95,246 | +16.67% |
| ALU-8 dense | 194,488 | 193,582 | −1.23% |
| ALU-8 switching | 2,124,121 | 2,206,531 | +3.38% |
| BuzzTest switching | 1,339,377 | 1,328,004 | +0.15% |

Three alternating rounds used the same real programs and stimulus. Each loaded run evaluated every one of 81,920 frames in C with one native call per frame. There were zero allocations, fallback frames, skipped frames or logically advanced frames, and 228 instructions retired. PrimeSieve768 evaluated 31,706,670 gates and elided 446,552,786 schedule operations. Factorial69 evaluated 31,841,533 gates and elided 446,241,785 schedule operations. The extra NAND fanout elision does not count as eliding a complete schedule operation.

Portable and PGO builds passed 14,658 stock snapshots per backend and the 470-snapshot directed fault test. Both genuine program images matched the six stock full-state checkpoints. The local C probe also matched generic replay across readiness, dirtiness, feedback, contention, a partial ROM fault, eager fallback, replanning and the three possible competing-writer exclusions. Run it from the repo root with gcc -std=c11 -O2 -Wall -Wextra -Werror native/dls_stable_fanout_probe.c -o build/native/dls_stable_fanout_probe.exe.

The express direct-store variant used the same proof to bypass destination reads when the NAND output changed. It lost 4.16% on TTA32-DC versus the selected combined kernel, with PrimeSieve essentially flat (+0.12%). The extra lowering remains in scratch.

## Stable fanout in actual Unity

The traced Unity player used the same graphics and audio timing on both sides, an absolute deadline, a 130K cap, and the untouched native ABI. Each timed window executed 819,200 native frames and retired 2,276 instructions. All frames used one native call each, with zero skips, fallback frames, logical advances or stepping allocations. Full final states matched the geometry player for all three pairs. The later Factorial69 case also matched the full standalone snapshot using the selected DLL.

| Loaded program and window | Geometry desktop SPS | Stable fanout desktop SPS |
| --- | ---: | ---: |
| PrimeSieve768, after 2,000 warm-up frames | 71,022.7 | 89,039.1 |
| Factorial69, after 2,000 warm-up frames | 70,937.1 | 87,156.2 |
| Factorial69, after 3,000,000 warm-up frames | 71,452.0 | 84,282.4 |

The later Factorial69 headless sample reached 100,752.6 SPS with the same native DLL and matched audio timing and stimuli. The program RAM and full final simulation state matched the Unity trace. The timing instrument separates core and bridge time from pacing and visual synchronization. The later case evaluated 319,397,282 gates in both versions. The new kernel's later desktop sample spent 9,148 ms inside the core call including native evaluation, 26 ms waiting for the bridge lock, 48 ms pacing, and 45 ms on visualization synchronization out of 9,720 ms wall time. These are single long paired desktop windows and independent headless comparisons, with the original three-run desktop baseline tables above.

## Native time and replay memory access

The boundary-instrumented DLL ran 819,200 real frames per loaded Unity trace and matched the uninstrumented full final snapshots. It counted 8,192 native reorder calls. PrimeSieve used 8,254 ms inside C out of 9,256 ms wall time, and Factorial69 used 8,497 out of 9,508 ms. Total throughput with instrumentation was 88,506 and 86,163 TPS, respectively. C time includes both instruction and memory work.

A separate portable probe sampled 632 ordinary native frames on each matched headless trace. PrimeSieve touched a mean of 588 distinct schedule lines, 632 signal lines, 727 combined replay/source and target lines, 109 pin lines and 62 watch lines at the instrumented replay sites. The observed addresses span about 146 KiB per sampled frame across the nine measured buffers. Factorial69 was similar. The probe includes neither hardware cache misses nor all accesses outside replay. Use the separately measured throughput runs for comparisons.

Per-operation packing of a fused NAND's single route embedded target and owner directly in its otherwise redundant count field. It preserved eager fallback and fault repair, passed focused and directed development checks, and gained 2.69% on loaded PrimeSieve and 1.09% on Factorial69 in three paired rounds. TTA32-DC lost 2.41%, so the sampled implementation remains in scratch. Earlier global packing lost 5.78% on TTA32-DC. Moving that format choice to frame dispatch flattened the loaded gains and lost 7.11% on TTA32-DC.

The prior Unity input-publication trial trimmed 16–26 ms of bridge overhead per 409,600 frames. PrimeSieve had effectively flat median paired throughput, and Factorial69 was faster in two of three pairs. The ordinary host remains unchanged. Earlier tuned GCC trials left the portable default intact.

## Ordered NAND superoperation, LUT and hot-schedule trials

The live structural probe found 2,638 disjoint eligible pairs among 7,821 loaded PrimeSieve operations and 4,981 among 13,110 TTA32-DC operations. It found 1,219 and 2,809 adjacent sole-link LUT candidates, respectively. Those are plan counts, not runtime skip totals.

| Workload | Stable fanout PGO SPS | Ordered pair PGO SPS | Median paired change |
| --- | ---: | ---: | ---: |
| PrimeSieve768 | 100,250.7 | 107,532.9 | +8.04% |
| Factorial69 | 100,152.8 | 107,527.2 | +7.07% |
| TTA32-DC steady | 75,775 | 78,862 | +4.20% |
| TTA32-SC steady | 154,761 | 154,647 | −0.07% |
| MEM-256 switching | 92,776 | 105,785 | +12.98% |
| RAM-sync switching | 8,281 | 8,871 | +7.85% |
| ALU-8 dense | 191,782 | 208,621 | +8.14% |
| ALU-8 switching | 2,178,355 | 2,151,966 | −1.64% |

The eight-row LUT matched its focused and directed stock comparisons. It fills the first NAND's output and delivers the intervening input before testing the second NAND's dirty state. It gained 0.70% on loaded PrimeSieve and lost 7.87% on switching ALU-8 and 4.85% on steady TTA32-SC, so it stays in scratch. An eight-byte hot/cold schedule split also passed directed checks, but was 1.08% slower on both loaded programs and 4.13% slower on MEM-256.

Portable and PGO pairs both matched 14,658 stock snapshots per backend and the 470-snapshot dirty/fault extension. The C probe matched original-order replay across a fault after a paired prefix and the sole-writer exclusions. Both real images matched the six complete stock checkpoints after verified load and real instruction progress. A separate Unity pair measured 92,585 vs 85,943 TPS for PrimeSieve and 94,311 vs 86,659 for Factorial69. All 819,200 frames in each window ran natively in 819,200 calls, retired 2,276 instructions, and had zero fallback, skipped or logically advanced frames and zero timed-thread allocations. Both full final states matched.

## Ordered-pair ordinary Unity build and further replay trials

The licensed Unity editor built the ordinary Windows player successfully. The player executable hashes to 6EB993483ACB1E0B63BC377F884CF1B7417C2F0F9726EE47296485BCB1B8D02E. Its bundled native DLL hashes to B52BEEE172E5E50CBAC771B35D6ABB6DE1AAE0FF4E09FB5144F9559D3D33A2B7, matching the loaded paired traces. On an isolated copy the normal player compiled SUBLEQ-16 Complete as NativeScalar, rendered 100 bound chips through DirectIR, advanced the debugger counter from 0 to 1, resumed, and shut down without an exception or a ComputeBuffer warning. The smoke log is ordered-nand-dec12-player.log in the campaign folder. This UI smoke used an unprogrammed circuit. The two loaded comparisons above supply program throughput and state checks.

Further three-round paired headless results on Zen 3 follow. Percentages are median paired changes. All workloads kept native execution without fallback, advances, skipped frames or step allocations. Timing smoke digests and counters were stable. Directed and focused development checks are recorded separately from performance.

| Scratch candidate | PrimeSieve768 | Factorial69 | TTA32-DC | ALU-8 dense | MEM-256 | Decision |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| Four-byte hot tags vs StableFanout | +0.85% | −2.11% | +3.88% | −3.36% | +1.25% | Reject. Switching ALU-8 also lost 5.35%. |
| Clean NAND runs vs ordered pairs | +3.70% | +3.75% | +8.88% | −4.85% | −2.21% | Reject the common path. |
| Pair-first runs vs ordered pairs | +3.04% | +5.18% | +10.35% | −9.87% | +8.67% | Reject the common path. |
| Proven delivery-only fanout vs ordered pairs | −0.33% | +0.86% | +0.91% | +0.39% | −2.99% | Reject. |
| Direct writes to proved single-writer NAND targets | −0.24% | −1.34% | −1.38% | −1.92% | −10.98% | Reject at throughput screen. |
| Consult exact dirty word first and update summary on zero transitions | +1.93% | −0.82% | −2.36% | +2.79% | +0.64% | Reject at throughput screen. |

The four-byte tag, both run candidates, and delivery-only shortcut passed focused or directed stock development diagnostics before rejection. The write and dirty-word candidates stopped at the performance screen. Raw runs and isolated artifacts are under work/dls-dec12-cold-and-runs*, work/dls-dec12-adaptive-runs-delivery*, work/dls-dec12-proven-write*, and work/dls-dec12-dirty-word*. Instruction and modeled memory work both changed across these trials. The throughput figures do not isolate a physical cache-miss cost.

An additional adaptive build kept the packed run decoder in a separate replay loop and selected it after the first eight frames when group sampling elided at least half the schedule. The first instrumented training run crashed because a no-swap reorder reset the selector while leaving packed schedule entries in place. Keeping the selector when the schedule survives fixed training. The repaired build passed the focused run/fault probe and gained 8.48% on TTA32-DC, but lost 2.78% on PrimeSieve, 2.32% on Factorial69, and 15.22% on dense ALU-8. It remains in work/dls-dec12-separated-runs-source. It stopped before full-suite qualification.

A post-warm-up Factorial69 desktop pair ran 819,200 frames after 3,000,000 warm-up frames and matched full final state. StableFanout reached 87,478.9 TPS and ordered NAND pairs reached 90,618.4 TPS. Each variant made 819,200 native calls, evaluated 319,397,282 gates, retired 2,276 instructions, and recorded zero fallback, skipped or logically advanced frames and zero timed allocations. Raw evidence is in DesktopTrace-Dec12-Results/native-PairLateCheck-desktop.log.

The matching headless late sample ran at 106,575.3 SPS and matched the full Unity snapshot. Two earlier attempts to start the standalone diagnostic suite for the subsequent experiment failed to locate MainTest from the out-of-tree artifact directory. Passing the fixture path and requiring the native backend resolved the runner error.

### Hot route destination ownership

ABI v13 separates immutable dirty-owner indexes from cold pin identity and ready-count information. A table entry is the pure destination chip index or −1. The 4-byte per-slot table is rebuilt with topology and accounted for in retained bytes. Ordered arrival metadata, the eager readiness path, the stock simulator and the compiler cache payload are unchanged.

| Workload | Ordered pair SPS | Hot owner SPS | Median paired change |
| --- | ---: | ---: | ---: |
| PrimeSieve768 | 108,681.5 | 113,226.2 | +3.81% |
| Factorial69 | 108,616.8 | 110,784.2 | +2.00% |
| TTA32-DC steady | 80,509 | 81,469 | +1.43% |
| TTA32-SC steady | 154,698 | 160,527 | +4.43% |
| RAM-sync switching | 9,112 | 9,095 | +0.24% |
| MEM-256 switching | 109,351 | 111,869 | +1.91% |
| ALU-8 dense | 210,232 | 228,096 | +9.48% |
| ALU-8 switching | 2,137,432 | 2,219,941 | +5.06% |
| BuzzTest switching | 1,296,231 | 1,332,626 | +2.74% |

All candidate samples executed entirely natively with zero skipped or advanced frames and zero timed threading allocations. A single baseline Factorial69 sample recorded 7,952 bytes. Gate and RNG counters matched. Dense ALU retained payload increased by 8,536 bytes for 2,134 slots. The 25,836-slot complete SUBLEQ instance needs 103,344 additional bytes. A replay visit that marks a destination can now use a one-word owner index without loading the pin record and then the pure-gate flag. Throughput and retained payload results do not establish hardware cache-miss rates.

The standalone tools built with zero warnings and errors. Portable and PGO builds each passed 14,658 full stock snapshots per backend and the 470 dirty/fault snapshots. The C replay probe passed and both programmed SUBLEQ images each matched six full stock checkpoints. Timed cases and logs use the isolated data copies listed in HANDOFF.md.

#### Unity desktop comparison and ordinary build

The trace host was built with and without the hot owner ABI on the same UI revision. Both had graphics and audio timing enabled and the optional input cache disabled. The 130,000 target rate and deadline pacer were identical. All four pairs matched full state. Each run executed 819,200 native frames in 819,200 calls, retired 2,276 instructions, and recorded zero fallback, logically advanced or skipped frames and zero timed allocations. PrimeSieve evaluated 317,381,918 gates per window, and Factorial69 evaluated 319,089,554.

| Loaded image | Ordered pair TPS, runs 1 / 2 | Hot owner TPS, runs 1 / 2 |
| --- | ---: | ---: |
| PrimeSieve768 | 88,150.5 / 94,490.8 | 95,300.0 / 97,911.9 |
| Factorial69 | 93,157.8 / 93,425.8 | 95,836.4 / 96,216.7 |

A separate licensed build produced the ordinary VisualFix-HotOwner-Dec12 player with the same verified PGO DLL. The player opened an isolated complete SUBLEQ circuit as NativeScalar, rendered 100 bound chips through DirectIR, paused, stepped from 0 to 1, resumed, rendered an inserted NAND as the 101st bound chip in the isolated copy, and shut down. The player log had no exception or ComputeBuffer warning. An unrelated Windows dialog from the rejected run-decoder diagnostic was visible during this smoke.

#### Dirty-span coverage probe

The existing planner covered 6,402 of 7,821 logical operations on PrimeSieve. TTA32-DC used all 64 bits and left 3,242 eligible operations after the last watched span. RAM-sync also used all 64 bits and left 27,373 eligible operations after its last watched span. PrimeSieve had 17,711 slots watched by one group, 2,839 watched by two, and 5,286 watched by none. These are compile-time membership counts under the ordered-pair plan. They do not measure runtime slot changes or cache behavior.

## ZHT93 Pong development qualification

Zhatt's own ZHT93 follow-up distributed the archive through Google Drive. The preserved 468,976-byte ZIP has SHA-256 7CEF44B88829CDFCCD0627ECE85D19F83D759ACB9A762760BA41C722A6DD9EF2. The 157-file manifest matched the preserved extraction and all five development copies after initial use. Itch.io's post and the archive cover public acquisition. The archive has no license file, and Zhatt's invitation to use the work addresses Sebastian Lague. The project stays out of distributed builds and Git. [Author's release](https://itch.io/post/13006409) · [Author's community posts](https://itch.io/profile/zhatt)

The saved project specifies DLS 2.1.6, 10,000 target ticks per second, and three ticks per clock transition. Open the ZHT93 chip from the ZHT93 project, tap R to reset, and tap C to start or stop the circuit clock. X advances the clock while stopped. W/S move player 1 up/down and I/K move player 2 up/down. Stock and PE displayed active Pong from the embedded ROM with their original graphics. The pinout and program, microinstruction and palette ROMs were not edited.

### Matched active gameplay

Measured three pairs per setting at seed 21 with 4,096 warm-up frames and 100,000 timed frames each. Unity 6000.0.46f1 ran with the original board, live visualization and audio. The stock development host contains isolated storage, the fixed test seed, and the external input and timing hooks. The pinned stock simulator in the engineering checkout remains untouched. The standalone timing host steps the pinned stock simulator directly and measures separately from snapshots. Floors are the minimum throughput in complete fixed windows and latency percentiles cover the time spent in one simulation step.

| Run type | Stock / PE median TPS | Stock / PE median 100 ms floor | Stock / PE P99 service, µs | Stock / PE P99.9 service, µs |
| --- | ---: | ---: | ---: | ---: |
| Unity at saved 10K target | 9,145 / 10,000 | 8,320 / 9,990 | 185.1 / 54.6 | 296.8 / 100.9 |
| Unity uncapped | 9,181 / 135,529 | 8,530 / 123,600 | 194.9 / 49.5 | 296.3 / 102.9 |
| Standalone uncapped | 18,576 / 155,817 | 16,410 / 121,490 | 67.4 / 46.6 | 124.1 / 68.9 |

At the saved target, the worst 100 ms floor across three trials was 7,730 stock and 9,990 PE. Uncapped Unity runs ranged from 9,011–9,538 stock and 129,864–136,566 PE, with TPS sample CVs of 2.91% and 2.69%. The worst uncapped 100 ms floors were 8,420 and 108,320. Uncapped P99/P99.9 completion gaps were 196.2/296.7 µs stock and 49.8/105.2 µs PE. The longest uncapped individual service tick across the three desktop trials was 829.2 µs stock and 391.4 µs PE. The standalone sample duration was about 0.63–0.64 seconds on PE and 5.37–5.44 seconds on stock. Its worst single PE pause reached 1.46 ms.

All six Unity pairs matched 99 complete RGB front buffers. One pair had 51 distinct screens, white ball at 11 pixel positions, paddle movement on both sides, and scoring and win-screen frames. At the saved target the PE audio callback logged nonzero peaks on all three trials. Each PE timed run executed all 100,000 frames in 100,000 native calls, with zero fallback, skips, logical advances or allocations, and 12,994,839 evaluated gates. Standalone traces recorded 128 timed bytes on both backends. The stock standalone workload evaluated 241,700,000 builtin operations per sample from its unconditionally evaluated builtin count.

An initial Unity Mono diagnostic could not replace the stock readonly RNG using reflection. Moving seed selection to initialization fixed the pilot. A second PGO-player pilot let main-thread keyboard publication overwrite held input. Exact RGB comparison identified the error. Its timings are invalid. The corrected diagnostic exclusively owns the keyboard input during the waveform and has no production changes.

Periodic reorder is the current tail lead. In uncapped PE Unity, median ordinary-tick P99 was 15.8 µs. At the scheduled reorder positions the median P50/P99 were 51.3/144.2 µs. This is software timing grouped by frame index. There are no hardware cache-counter measurements. The compared recordings and raw latencies are in work/zht93-acquisition/desktop-matched-input-owned.

The standalone baseline matched 572 full snapshots through 104,096 ticks for each of seeds 21, 113, and −71237. Seeds 21 and 113 produced 53 and 51 distinct sampled front buffers with six sampled nonzero note registrations apiece. Seed −71237 stayed black on both stock and PE under the same startup waveform. It remains a stock parity case and is excluded from the active-play timing cohort.

### First ZHT93 optimization screen

The deferred-overwrite candidate drops the old-arrival scan on a successful periodic reorder. A fault still materializes untouched prior arrivals. The focused C diagnostic and 572 full snapshots per active seed and the stalled seed agreed with stock. Five paired standalone gameplay windows improved median P99/P99.9 from 45.5/51.4 to 40.1/46.3 µs. The lowest 100 ms floor fell from 125,740 to 112,610 TPS and its sample CV rose from 2.74% to 5.19%. Three repeated uncapped Unity pairs also matched RGB while the median 100 ms floor fell from 127,150 to 124,600 and the lowest fell from 121,590 to 117,130. The candidate stayed out of release. The median uncapped Unity service P99 improved from 49.8 to 45.3 µs.

The adaptive overflow-span planner matched the same stock gameplay snapshots. It gained 34.96% paired on TTA32-DC and 6.20% on RAM-sync, but lost 2.53% on MEM-256. Its worst five-run ZHT93 100 ms floor was 123,670 TPS versus 125,740 on the retained owner kernel. It remains a separate trial. Headless samples, the deferred candidate Unity results, and raw timing arrays are under work/zht93-acquisition.

### Release decision and build

The static single-arrival plan moved route multiplicity classification to topology setup and removed a traversal from post-reorder planning. ABI v14 portable and PGO compiled cleanly. The focused replay probe, the 470-snapshot fault diagnostic and 572 full stock snapshots per active ZHT93 seed passed. Five headless pairs gained 1.12% in median throughput and reduced median reorder P99 from 70.2 to 65.3 µs. The median 100 ms floor increased from 127,190 to 128,200, but the worst fell from 122,390 to 115,190 and the floor CV increased from 2.06% to 4.68%. The change remains isolated.

The last PGO trial added active ZHT93 at seed 113 to the existing profile training. It gained no consistent floor improvement in five held-out pairs using seeds 21 and 1234. For seed 21, the lowest 100 ms floor fell from 126,050 to 125,350, and all three paired aggregate TPS values declined. The established ABI v13 PGO remains selected.

Unity 6000.0.46f1 built the final VisualFix-ZHT93-Dec12 ordinary player. Of 131 packaged files, 130 matched VisualFix-HotOwner-Dec12 byte for byte. The only difference was the Unity build GUID in boot.config. The final player saw an initial blank startup, then successfully rendered active Pong after reopening the ZHT93 chip and pressing R and C. NativeScalar, 49 DirectIR bindings, and clean shutdown are in zht93-final-player.log. The 157-file working game copy still matched Zhatt's manifest after play. The stock desktop had its existing ComputeBuffer cleanup warnings on exit. The final PE player had none. The retained .NET Release solution, including Dls.Zht93Diagnostics, built with zero warnings and errors.

## Periodic reorder phase and trigger measurements

The uninstrumented ZHT93 Unity captures from the previous checkpoint showed 6.97–7.20 ms of periodic-step service inside the three lowest complete uncapped 100 ms windows. Their following ordinary ticks used 1.27–1.37 ms. The window totals include the whole service time at those positions. They measure observed wall-clock composition and do not predict throughput if the periodic work changes.

Two isolated native probes separate phase timing from scheduling-draw counts. The timing probe placed QueryPerformanceCounter at old arrival publication, recursive execution, and schedule rebuilding. Trigger counting instrumented the readiness check before the PCG draw. Timed intervals below exclude warm-up. Frequencies are one periodic opportunity per 100 engine frames. The full initial or edit-triggered order pass is separate.

| Workload | Periodic calls | Scheduling draws / swaps | Arrival PCG draws per periodic frame | Median native periodic µs | Median publication / visit µs | Rebuilt plans during sample |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| ZHT93 active | 1,000 | 0 / 0 | 44 | 47.5 | 7.1 / 40.4 | 0 |
| PrimeSieve768 loaded | 819 | 0 / 0 | 48 | 147.0 | 22.5 / 124.4 | 0 |
| Factorial69 loaded | 819 | 0 / 0 | 48 | 147.1 | 22.5 / 124.6 | 0 |
| MEM-256 switching | 122 | 0 / 0 | 255 | 82.6 | 10.4 / 72.1 | 1 initial |
| RAM-sync switching | 40 | 0 / 0 | 2,040 | 1,071.0 | 126.6 / 943.2 | 1 initial |
| TTA32-DC steady | 122 | 0 / 0 | 0 | 235.4 | 32.1 / 203.0 | 1 initial |

Native execution uses existing buffers and the measured Unity ZHT93 windows recorded zero stepping allocations. Standalone ZHT93 timed windows recorded 128 bytes for the whole window on both versions. The phase probe and trigger-only data are in work/periodic-reorder-profile-pgo and work/periodic-reorder-causes. These diagnostic builds use extra counters and their phase timings are separate from paired throughput.

### Ordered replay on proved periodic boundaries

The planner dry-runs the stock readiness visits using the derived end-of-frame readiness and the ordered ready events. It records whether any child with earlier siblings could need the stock scheduling draw, including the case where a bus would block a swap after the draw. The completed dry walk restores the same readiness vector. If the proof holds and readiness is current, a periodic tick takes the ordinary ordered replay path and uses the same frame seed. Contending and agreeing drivers still consume their original PCG draws. The path maintains dirty masks when watches were active and invalidates them before resampling if watches were disabled. Full, changed-order and unsafe readiness paths still use the recursive visitor. No frames are skipped or advanced logically.

Portable and PGO builds passed the existing full-state suite and the C ready-vector proof checks. PGO matched 14,658 full stock snapshots per backend in the suite, 470 dirty/fault snapshots, 572 complete ZHT93 snapshots on each of three seeds, and six programmed stock checkpoints for each loaded SUBLEQ image. The pre-existing directed initial and periodic fault recovery and the live editing cases passed.

Three matched headless throughput rounds versus hot-owner PGO measured paired median gains of 16.74% PrimeSieve768, 12.69% Factorial69, 12.91% MEM-256, 9.16% RAM-sync, 25.68% TTA32-DC, and 32.35% TTA32-SC. Dense ALU-8 gained 1.38%, switching ALU-8 gained 39.05%, ADDER-8 gained 1.79%, and BuzzTest paired medians varied by +0.92%.

### Paired 100 ms floors and Unity packaging

Five alternating standalone pairs used 200,000 ZHT93 gameplay frames, 409,600 loaded frames per SUBLEQ image, 131,072 MEM-256 frames and 16,384 RAM-sync frames. Floors count completed ticks in each complete 100 ms window. The loaded runner samples completions every 10 ticks and the generic runner every 64. ZHT93 records each tick.

| Workload | Median SPS, hot owner → proved replay | Median 100 ms floor | Lowest 100 ms floor across trials |
| --- | ---: | ---: | ---: |
| ZHT93 active | 172,563 → 182,225 | 127,000 → 132,390 | 125,450 → 129,330 |
| PrimeSieve768 | 113,444 → 134,305 | 102,800 → 126,200 | 88,800 → 99,900 |
| Factorial69 | 113,104 → 132,739 | 102,800 → 120,000 | 95,500 → 112,200 |
| MEM-256 | 111,162 → 123,111 | 109,440 → 121,600 | 108,160 → 120,320 |
| RAM-sync | 9,271 → 9,939 | 8,960 → 9,600 | 8,320 → 8,960 |

The five uncapped Unity gameplay pairs improved median throughput from 139,542 to 149,591 TPS, median 100 ms floor from 129,780 to 139,000 and lowest 100 ms floor from 115,890 to 122,810. Median service P99/P99.9 went from 49.9/91.1 to 14.1/88.2 µs. The standalone worst 250 ms floor slipped from 136,108 to 135,544 although its median improved. The two saved-cap pairs sustained 10K. Each uncapped pair matched all 197 RGB buffers and each saved-cap pair matched all 99. Every timed Unity tick used the native backend, with one native call per tick and zero fallback, skipped or logically advanced ticks. Zero timed managed bytes were recorded. Gate counts matched at 25,935,070 per 200,000 active ticks and 12,994,839 per 100,000.

The 819,200-frame instrumented desktop runs at a 130K target exceeded 100K TPS for both loaded CPU images. PrimeSieve improved from 95,073 to 110,906 TPS, and Factorial69 from 94,345 to 108,355. Each pair matched the complete final state. Each run used 819,200 native calls and zero timed allocations, fallback, skips or logical advances. This is one desktop pair per image and does not measure the 100 ms floors for those images.

Unity 6000.0.46f1 built a fresh ordinary player with the measured PGO DLL. Actual play rendered a ball and both paddles, used NativeScalar and 49 DirectIR bindings, paused, single-stepped and resumed. Shutdown was clean. The isolated play copy only changed creation/save timestamp serialization in ProjectDescription.json. All 156 other files matched the original, including circuits and ROMs. The previous qualified player remains available. Matrices are in work/periodic-reorder-floor-build/paired.log and work/zht93-acquisition/desktop-periodic-fixed-*. Loaded full-state traces are in dls-campaign/DesktopTrace-Dec12-Results/native-PeriodicFixed-desktop.log and adjacent state files.

## Adaptive execution activity profile

The baseline is the proved periodic replay checkpoint d5f63f8. Instrumented builds counted submitted schedule operations, grouped-away operations, entirely clean NAND pairs, visited routes and changed delivery destinations. Pure gate evaluation counts come from uninstrumented diagnostics. Profile figures below are per tick after warm-up. Route visits include ordered and single-driver arrivals. They describe algorithmic work, not physical memory accesses or hardware cache events.

| Workload | Planned / visited ops | Clean paired ops inside visits | Routes / ordered | Changed route targets | Gates evaluated per timed tick |
| --- | ---: | ---: | ---: | ---: | ---: |
| ZHT93 active | 2,686 / 1,472 | 837 | 1,593 / 69 | 161 | 129.7 |
| ZHT93 reset, clock stopped | 2,686 / 325 | 133 | 599 / 69 | 4.3 | 27.3 |
| PrimeSieve768 | 7,821 / 2,312 | 1,020 | 4,094 / 64 | 144 | 387.3 |
| Factorial69 | 7,821 / 2,317 | 1,022 | 4,102 / 64 | 151 | 389.2 |
| MEM-256 switching | 5,653 / 4,441 | 1,894 | 4,726 / 272 | 64.6 | 44.5 |
| TTA32-DC steady | 13,110 / 4,245 | 2,737 | 4,746 / 0 | 0.1 | 455.1 |
| RAM-sync switching | 50,784 / 43,991 | 16,614 | 52,547 / 2,176 | 511 | 357.1 |
| ALU-8 dense | 953 / 952 | 3 | 1,379 / 4 | 738 | 234.3 |
| ALU-8 steady | 953 / 60 | 0 | 121 / 4 | 2.0 | 2.0 |
| 24 three-NAND feedback rings | 73 / 73 | 0 | 168 / 0 | 96 | 72.0 |

Active ZHT93 changed about as many route targets as either SUBLEQ image, with less than one third as many gates actually evaluated. Clock-stopped ZHT93 still evaluated nonpure built-ins and consumed ordered arrivals. MEM-256 had few actual gate evaluations but many visited operations and comparisons. The dense ALU and NAND rings spent 92% of frames in the existing ungrouped mode. RAM-sync spent 6.3%. These are distinct regimes and call for separate sparse and dense paths. Instrumented profile timings are excluded from throughput decisions. Logs and the counting script are work/adaptive-activity/activity-complete.log and work/summarize-adaptive-activity.py. The first profiling run used an invalid frame count for the SUBLEQ clock half-period. A 65,540-frame run supplied the complete measurements.

### Forward-only self-watch screening

The compiler removed a writer span's own watch for a single-driver route destination when the route is its only writer and every read, including builtin pin reads, is strictly later in the schedule. Other spans still watch that slot. Keeping reads at and before the write preserves feedback, partial visits and pending events. Setup used existing scratch and added no resident tables. An independent code review covered direct host writes, single-arrival publication and fault invalidation.

The initial PGO binary passed 14,658 full stock snapshots per backend, the 470 dirty/fault cases, 572 ZHT93 snapshots per seed (21, 113 and the stock-stalled −71237), and six loaded stock checkpoints per SUBLEQ image. All five timing pairs per case completed natively. The instrumented variant removed about 305 visited operations and 281 route checks per active ZHT93 tick. It removed roughly 74 operations and 133 route checks per PrimeSieve tick, with identical changed-delivery counts. Idle ZHT93, dense ALU and oscillating rings performed the same replay work as the baseline.

| Workload | Baseline → self-watch trial median SPS | Lowest complete 100 ms floor |
| --- | ---: | ---: |
| ZHT93 active | 185,523 → 209,263 | 121,740 → 89,940 |
| ZHT93 clock stopped | 655,390 → 659,481 | 387,290 → 497,380 |
| PrimeSieve768 | 130,573 → 137,790 | 113,300 → 118,100 |
| Factorial69 | 128,073 → 135,422 | 94,800 → 99,700 |
| MEM-256 | 121,043 → 120,477 | 97,920 → 114,560 |
| RAM-sync | 9,790 → 9,984 | 8,320 → 6,400 |
| TTA32-DC | 103,500 → 100,274 | 94,080 → 87,680 |
| ALU-8 dense | 222,937 → 210,629 | Not captured |
| ALU-8 steady | 4,690,835 → 4,610,995 | Not captured |
| NAND rings | 2,456,119 → 1,861,851 | 2,328,320 → 1,485,440 |

The first binary is rejected. It improved some medians but lost representative floors and dense and oscillating throughput. Equal replay work on the oscillating workload motivates a separate identical-binary toggle experiment to distinguish the planner transformation from a code-generation effect. The first matrix and logs are in work/adaptive-forward-floor/paired.log and work/adaptive-forward-watch-pgo. No adaptive trial was installed in the ordinary player.

### Cold planner isolation

Moving the proof pass into a cold out-of-line function kept dispatch and resident memory unchanged. The PGO candidate is 196FAAFC0FB96EF3345D2FB38909254ACDEC61E2D201DB64DCEA5F4A1790ADAD. A separate same-binary diagnostic toggled only the planning pass in three matched rounds. Active ZHT93 gained 10.93% median paired throughput and 7.01% in the paired 100 ms floor. The lowest floor rose from 130,020 to 143,990. The paired dense ALU and NAND rings changed by +0.13% and −0.10% respectively. PrimeSieve throughput improved 2.22% with a 4.81% paired floor loss in this diagnostic. Throughput in TTA32-DC was −1.04%. Reports preserve those results alongside the release-shaped cold binary data.

| Workload | Baseline → cold median SPS | Median 100 ms floor | Lowest 100 ms floor |
| --- | ---: | ---: | ---: |
| ZHT93 active | 187,188 → 209,019 | 135,370 → 147,100 | 134,090 → 142,310 |
| ZHT93 clock stopped | 669,314 → 662,313 | 532,130 → 531,930 | 531,710 → 449,220 |
| PrimeSieve768 | 132,186 → 136,029 | 104,200 → 128,100 | 94,300 → 105,500 |
| Factorial69 | 132,749 → 135,740 | 122,900 → 123,800 | 122,700 → 121,900 |
| MEM-256 | 121,071 → 122,930 | 110,080 → 121,600 | 110,080 → 120,960 |
| TTA32-DC steady | 103,153 → 105,536 | 94,720 → 98,560 | 94,720 → 90,880 |
| RAM-sync | 10,010 → 10,060 | 9,600 → 9,600 | 8,960 → 9,600 |
| ALU-8 dense | 227,792 → 230,268 | — | — |
| ALU-8 steady | 4,796,652 → 4,798,493 | — | — |
| NAND rings | 2,489,736 → 2,500,859 | 2,488,960 → 2,499,200 | 1,485,440 → 1,729,280 |
| BuzzTest dense | 1,085,211 → 1,078,696 | — | — |

The cold headless matrices used three matched pairs. They made identical native-call and gate-evaluation counts per workload, without fallback, skipped or logical-only frames. Loaded CPU and generic timed allocations were zero. Both ZHT93 timing modes recorded 128 bytes per standalone window on both versions. The outlying clock-stopped, TTA32 and Factorial minima require follow-through with longer windows and actual Unity. Tables source work/adaptive-forward-cold-floor/paired.log and work/adaptive-forward-toggle-floor/paired.log.

The cold candidate passed the focused native proof probe and the full portable and PGO development suites, including live edits, startup and periodic fault recovery, and 470 directed dirty/fault snapshots. It matched 572 complete ZHT93 snapshots per active and stalled seed, 506 more with the clock stopped, 306 each on MEM-256 and TTA32-DC, six loaded snapshots per SUBLEQ image, and 4,274 more across dense/held/isolated/dense transitions over two seeds. The transition harness built with zero warnings or errors.

Five repeated 200,000-frame active Unity pairs raised the median 100 ms floor from 140,340 to 154,860 TPS and the lowest from 135,500 to 138,920. Median sustained TPS rose from 149,317 to 164,355, P99/P99.9 were 14.3/95.1 to 13.9/91.9 µs, and sample TPS CV was 2.18% to 2.41%. Each pair matched 197 complete RGB buffers. Four 300,000-frame clock-stopped pairs matched 294 buffers each. Their median throughput was 509,304 to 515,178 and median 100 ms floor 486,915 to 485,525. The minimum was 471,220 to 449,450 and motivated the longer follow-up series.

The loaded diagnostic Unity players again matched full final state after 819,200 timed frames per program and 2,276 retired instructions. PrimeSieve rose from 106,908.8 to 113,444.1 TPS and Factorial from 108,805.6 to 111,846.1. This is one desktop pair per image. Each timed desktop frame executed natively with one call, no managed stepping allocations, no fallback and no skipped or logical-only steps. Logs and raw arrays are in work/zht93-acquisition/desktop-adaptive-forward-* and dls-campaign/DesktopTrace-Dec12-Results/native-AdaptiveForward-desktop.log.

The long idle comparison contained five 1,000,000-frame Unity pairs. Exact RGB matched 978 buffers per pair. Median TPS was 523,699 to 516,182, median 100 ms floor 493,470 to 482,590 and lowest 406,920 to 463,590. Follow-up standalone idle gained 1.03% paired TPS and 1.56% paired floor. Five 262,144-frame TTA32-DC pairs measured a 0.82% paired throughput loss and a 4.65% paired floor loss. Its worst floor was 82,560 to 78,720. The 524,288-frame ring follow-up varied by −1.08% paired throughput and −0.74% paired floor. The cold release-shaped binary stays isolated while the repeated TTA32 floor change is investigated. It is not installed in the ordinary player.

### Adaptive follow-up screens

Two further source trials built as ABI v13 PGO and each ran three matched rounds against proved periodic replay. Native frame, call and actual gate counts matched in all compared workloads. Neither advanced frames logically or fell back. Performance screening stopped before full qualification.

- Dense probe backoff keeps an already selected ungrouped replay for up to four proved periodic boundaries when at least half the built-ins evaluate in the boundary frame. It re-arms immediately on a sparse boundary and invalidates watches before use. Dense ALU gained 4.20% paired sustained throughput, and TTA32-DC gained 2.84% throughput and 4.58% floor. The lowest PrimeSieve floor fell from 121,400 to 102,900 TPS and MEM-256 fell from 116,480 to 104,960. Rings gained 3.74% paired floor with a lower worst sample (2,405,760 to 2,172,160). The broad candidate stays isolated. Source and raw pairs are work/adaptive-dense-probe-source and work/adaptive-dense-probe-floor/paired.log.
- Repeated-arrival classification records the first delivery at plan time and leaves RNG draw order, count and identity updates on every ordered arrival. Exact ordinal tags avoid repeated frame-tag reads and writes on the established order. MEM-256 lost 10.83% paired sustained and 10.16% floor. RAM-sync lost 5.05% and 6.67%, and both loaded CPU images lost throughput and floor. Reject. Work/adaptive-fixed-arrivals-source and work/adaptive-fixed-arrivals-floor/paired.log retain the experiment.


The last forward-watch variant moved all readiness planning out of the hot step function and used the same proof. Three matched PGO rounds gained 13.08% paired active-ZHT93 throughput and 8.10% paired floor. Factorial69's paired floor fell 5.13%, MEM-256's 2.66%, and TTA32-DC's 4.49%. The lowest TTA32 floor fell from 91,520 to 69,120 TPS. The result closes this release screen. The tested binary and raw matrix are work/adaptive-forward-separated-pgo and work/adaptive-forward-separated-floor/paired.log. No forward-watch, dense-backoff or repeated-arrival variant entered the production branch.

The mode-transition diagnostic alternated dense input updates, held inputs and an isolated update over 500 epochs, totaling 361,500 native frames and 43,556,349 gate evaluations in every run. All three trials per binary recorded zero timed bytes. The retained sampler first elided scheduled work 45 frames after the hold started at the median and 94 frames at P99. Dense probe backoff moved these to 50 and 101 frames. Forward-watch alone kept 45 and 94. The backoff reduced the median run's mean dense step service from 5.270 to 5.131 µs while increasing held service from 0.650 to 0.665 µs. This did not offset the broader performance losses. Raw results are in work/adaptive-mode-timing/paired.log.

# DLS-PE schedule compression V2 test results

## Tested build

The native candidate comes from `c5fb51d` and the direct retained managed ABI from `f5302c9`. The Windows Unity editor is 6000.0.46f1. GCC 16.1.0 uses the portable x86-64 target tuned for Zen 3. Standalone tests use .NET SDK 10.0.400 and the netstandard2.1/C# 9 core. The benchmark host uses an AMD Ryzen 5 5600. The Windows player has two native plugins in its x86-64 directory.

| File | SHA-256 |
| --- | --- |
| `dls_sim_native.dll` | `09E67182E2C3FA19E102E6C8EE13C1C317A70CF1BFA88F84359C8D34D0931D18` |
| `dls_sim_dense.dll` | `38C34FD59AE9809E10F4283E7F2B69AE8DF4269B0CAEFC526390810F40EEB921` |

The dense plugin is the exact DLL in the previously qualified `VisualFix-PeriodicOrder` player. Qualification verified both DLL hashes in all three fresh Unity builds and checked that the ABI 14 loader bound the ABI 13 sibling. Standalone controls use the original qualified player DLL. The original `3234360` checkout, engine `d5f63f8`, pinned stock tag and community circuit files were read in place. All tests used existing locked fixtures or isolated writable copies.

## Correctness

| Check | Result |
| --- | --- |
| Native proof and standalone build | Passed. The Release solution compiled with zero warnings and errors. The native proof covers agreeing drivers, carried arrivals, stable NAND fanout, fault prefix reconstruction and periodic ordering. |
| Portable build without retained DLL | The development parity suite and native proof passed with portable DLL SHA-256 `C150517BA7E8AFDB96A186B1AEFC7E06282491FAC3261A004FEB072881E3462A`. Logs are in `work/direct-portable-dev`. |
| Stock synthetic and MainTest comparisons | 14,008 and 650 full-state snapshots per backend. Includes reference, compact managed and native scalar. |
| Directed native dirty and fault cases | 470 snapshots across two seeds. Includes faults after elision and recovery. Separate diagnostics covered keyboard, pulse, RAM, ROM, Buzzer, audio, RGB and dot displays, cache invalidation, topology changes and startup/reorder faults. |
| Active/stalled ZHT93 | 572 complete snapshots each through 104,096 ticks for seeds 21, 113 and −71237. The stalled seed produced identical stock state. |
| Clock-stopped ZHT93 | 506 complete snapshots matched through 104,096 ticks. |
| MEM-256, RAM-sync, TTA32-DC and TTA32-SC | 306 complete stock/native snapshots for each workload. |
| Programmed PrimeSieve768 and Factorial69 | Six full stock checkpoints each, verified loads and instruction progress. |
| Dense, held, isolated and renewed dense updates | 4,274 full-state stock comparisons matched. |
| Automatic, disabled and forced worklist | 105 full-state comparisons in each mode with the retained dense DLL present. Covers explicit NAND output overwrites, unobserved native batches, feedback, live edits and directed faults on ordinary and periodic frames. |
| Selector liveness | The `c5fb51d` selector made no probes during 4,096 dense ADDER-8 ticks. `f5302c9` directly selects retained replay for that 422-operation schedule. Sparse elision resumed on the fourth held tick in each of three directed cooldown tests. |
| Ordinary Windows player | `f5302c9` opened isolated ZHT93, rendered the moving Pong board and accepted reset, clock pause and manual step. Runtime log showed `NativeScalar`, zero idle skips and 49 DirectIR visual bindings. The interactive gameplay session reached its process time limit during the resume check. A separate launch of the same build exited with code 0. The earlier `c5fb51d` ordinary player also completed the full clock-control sequence. |

Full logs are in `work/direct-stock-parity`, `work/direct-audit` and `work/direct-ordinary-play.log`. Timings run serially. Test runners alternate reference and candidate order. Each compares ticks, native calls, gate evaluations and reported fallback, skipped and logical-only frames. Headless generic window tests sample every 64 ticks. The main suite uses the established 2,048-tick warm-up and dedicated dense controls use 65,536 ticks. The loaded Unity control uses the same rebuilt diagnostic and managed code with only the native plugin replaced by the retained DLL. It writes each complete 100 ms window and final snapshot.

## Timing and release status

These figures are from the packaged `f5302c9` managed bridge and its two native DLLs. Median floor means the median of each trial's lowest complete 100 ms window. Lowest floor is the minimum across all trials. Paired change is the median of the individual trial changes.

| Unity workload | Pairs | Median TPS | Paired TPS | Median 100 ms floor | Lowest 100 ms floor | Paired floor |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| ZHT93 active, uncapped | 5 | 142,861 to 167,588 | +17.11% | 126,100 to 152,080 | 107,120 to 136,640 | +14.92% |
| ZHT93 clock stopped, uncapped | 5 | 501,416 to 519,499 | +2.79% | 443,470 to 458,820 | 389,600 to 430,970 | +2.05% |
| ZHT93 active, saved cap | 2 | 10,000 to 10,000 | 0.00% | 10,000 to 10,000 | 10,000 to 10,000 | 0.00% |
| PrimeSieve768, uncapped | 3 | 110,684 to 149,663 | +34.53% | 96,000 to 132,480 | 88,320 to 129,280 | +35.29% |
| Factorial69, uncapped | 3 | 108,846 to 151,606 | +39.89% | 94,720 to 133,120 | 90,240 to 132,480 | +39.86% |

Each active uncapped ZHT93 pair matched 197 complete RGB buffers. The idle and saved-cap pairs matched 978 and 99 buffers respectively. Both loaded programs matched full final state in every accepted pair, retired 2,276 instructions and evaluated 819,200 native ticks per arm. Gameplay and loaded traces recorded zero fallback, skip and timed allocation counts. The old native DLL control once exited with `0xC000041D` after writing a complete PrimeSieve report. The runner preserved and repeated that trial and accepted its clean rerun. The earlier candidate also hit this Windows shutdown status on the retained control. Failed and successful attempts remain together under `work/direct-unity-loaded` and `work/final-unity-loaded`.

### Standalone suite

| Workload | Pairs | Median TPS | Paired TPS | Median 100 ms floor | Lowest 100 ms floor | Paired floor |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| ZHT93 | 3 | 188,333 to 231,297 | +23.43% | 135,640 to 159,970 | 134,250 to 153,910 | +17.21% |
| ZHT93 idle | 3 | 748,376 to 836,059 | +11.49% | 512,870 to 548,720 | 495,850 to 543,510 | +8.48% |
| PrimeSieve768 | 3 | 134,509 to 205,290 | +53.55% | 117,300 to 180,400 | 116,200 to 179,700 | +53.20% |
| Factorial69 | 3 | 133,775 to 200,705 | +50.64% | 125,400 to 175,600 | 90,500 to 166,200 | +39.34% |
| MEM-256 | 3 | 122,240 to 282,771 | +131.32% | 117,120 to 273,280 | 109,440 to 270,080 | +133.33% |
| RAM-sync | 3 | 9,993 to 28,679 | +187.00% | 9,600 to 27,520 | 9,600 to 27,520 | +186.67% |
| TTA32-DC | 3 | 105,620 to 281,648 | +168.10% | 96,640 to 252,160 | 94,080 to 250,880 | +161.59% |
| TTA32-SC | 3 | 225,023 to 371,764 | +66.63% | 205,440 to 315,520 | 184,960 to 312,320 | +59.19% |
| ALU-8 dense | 3 | 234,522 to 232,413 | −1.16% | 200,960 to 199,040 | 200,320 to 193,920 | −0.64% |
| ALU-8 steady | 3 | 4,831,727 to 9,796,311 | +105.24% | 4,247,040 to 8,709,120 | 4,161,920 to 8,477,440 | +103.99% |
| ALU-8 switching | 3 | 3,003,997 to 4,171,453 | +39.76% | 2,938,880 to 3,856,640 | 2,714,880 to 3,856,000 | +33.34% |
| ADDER-8 dense | 3 | 658,522 to 656,953 | −0.24% | 508,800 to 488,320 | 485,120 to 467,840 | −0.25% |
| Feedback rings | 3 | 2,633,455 to 2,612,263 | −0.75% | 2,441,600 to 2,388,480 | 2,220,160 to 2,029,440 | −4.77% |
| BuzzTest | 3 | 1,456,150 to 1,476,272 | +3.62% | 305,920 to 309,760 | 289,280 to 295,040 | +1.26% |

The 500-epoch transition timing run matched 361,500 native ticks and 43,556,349 gate evaluations per arm. It reached first elision in 3 held ticks at both median and P99, from 45 and 94. Median held-tick mean service improved from 0.63 to 0.33 µs. Median dense-tick mean service was 5.17 to 5.19 µs. The three directed cooldown cases remained below the 24-sample retry budget and resumed elision in four ticks. No run advanced state logically, skipped simulation ticks or fell back from native execution. The complete raw matrix and allocation counts are in `work/direct-final-headless`.

MEM-256's stable 5,653-operation plan drops from about 4,441 visited operations per tick to 334, with the same 44.5 gate evaluations per tick. All ordered deliveries remain mandatory. TTA32-DC's 100 ms floor now exceeds twice the retained floor in each of the final pairs.

### Dense controls

| Control | Pairs | Paired TPS | Paired 100 ms floor | Lowest floor |
| --- | ---: | ---: | ---: | ---: |
| Dense ALU, tiering disabled | 5 | −0.67% | +0.28% | 202,240 to 220,800 |
| Dense ADDER, tiering disabled | 5 | −0.79% | −0.57% | 678,400 to 666,880 |
| BuzzTest, tiering disabled | 5 | +0.04% | +0.10% | 1,785,600 to 1,841,280 |
| Feedback rings, tiering disabled | 5 | −2.24% | −4.08% | 1,868,160 to 2,166,400 |
| Feedback rings, same managed host, 12.6 million ticks per arm | 5 | +0.91% | −2.19% | 2,202,240 to 1,944,960 |
| Feedback rings, identical DLL and managed host, 12.6 million ticks per arm | 6 | +1.58% | −1.91% | 1,956,480 to 1,630,720 |

There were zero timed managed allocations in the tiering-disabled and same-managed ring controls. The default standalone suite recorded 7,952 bytes in the first candidate run of each programmed image and 6,192 bytes in the first candidate ring run. Remaining runs for those cases recorded zero. Standalone ZHT93 recorded its established 128 bytes per timing window in both arms. Unity reported zero timed allocations.

### Release decision

Package `f5302c9` for local use. It passed stock-state, live-edit and fault checks, the complete timed standalone suite and Unity traces of active and clock-stopped ZHT93 and both SUBLEQ programs. The direct retained ABI closes the reproducible dense ADDER and BuzzTest regressions from the earlier candidates. The noisy feedback-ring trough remains visible in the matrix. Its long same-managed comparison returned +0.91% throughput with −2.19% paired floor. The byte-identical control returned +1.58% and −1.91%, with a lower absolute minimum. The measured candidate variation is comparable to the control, and individual windows remain sensitive to host scheduling. The previous qualified player remains available as the release control and recovery build.

Raw standalone and Windows data are in `work/direct-final-headless`, `work/direct-no-tier-floor`, `work/direct-rings-long`, `work/direct-rings-identical-control`, and `work/direct-unity-*`. `EXPERIMENT_LEDGER.md` records rejected binaries and the condition that ruled out each one.

---

# Native Simulation Core Consolidation test results

The control is Schedule Compression V2 at `097dd79`. The candidate implementation is `5528c45`. Unity Windows builds use editor 6000.0.46f1. The standalone solution uses .NET SDK 10.0.400 for its netstandard2.1/C# 9 core. The host is an AMD Ryzen 5 5600.

| Plugin | SHA-256 |
| --- | --- |
| Adaptive native plugin | `04DDD3A03A664A8B84E553A722AB955F90C10776845B54D7B22099695B06817A` |
| Byte-identical retained dense plugin | `38C34FD59AE9809E10F4283E7F2B69AE8DF4269B0CAEFC526390810F40EEB921` |

## Correctness

| Verification | Result |
| --- | --- |
| Native proof and .NET Release | Passed. Zero build warnings and errors. Native proof covers stable NAND delivery, carried arrivals, ready-order certification, and fault prefixes. |
| Stock synthetic and MainTest | 14,008 and 650 full-state snapshots per backend. The development suite includes clock, keyboard, memory, audio, fault recovery, reset and live editing. |
| Directed dirty and fault cases | 470 stock snapshots across two seeds. |
| ZHT93 active, stalled, and clock stopped | 572 stock snapshots each for seeds 21, 113 and −71237. Clock-stopped play matched 506 more snapshots. |
| MEM-256, RAM-sync, TTA32-DC, TTA32-SC | 306 stock snapshots per workload. |
| PrimeSieve768 and Factorial69 | Six programmed stock checkpoints per image, with verified memory loads and instruction progress. |
| Dense, held, isolated, and renewed dense modes | 4,274 full-state comparisons matched stock. |
| Automatic, disabled, and forced policies | 105 full-state comparisons each, including direct output overwrites, unobserved native batches, ordinary and periodic faults, and live topology edits. |
| Ordinary Windows smoke | Isolated ZHT93 rendered live Pong through DirectIR. The simulation pause screen showed 0, advanced to 1 from a single Space press, and resumed. Shutdown returned exit code 0. |

See `work/native-core-full-parity`, `work/native-core-audit`, and `work/native-core-ordinary-smoke.log`.

## Actual Windows Unity

The control and candidate run the same waveforms and program images on the same host. Median floor uses the lowest complete 100 ms interval from each trial. The lowest floor is the minimum across trials. Paired change is the median of per-pair changes.

| Workload | Pairs | Median TPS | Paired TPS | Median 100 ms floor | Lowest 100 ms floor | Paired floor |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| ZHT93 active, uncapped | 5 | 165,976 to 181,618 | +9.62% | 153,190 to 162,200 | 144,520 to 152,880 | +5.54% |
| ZHT93 stopped, uncapped | 5 | 500,736 to 685,517 | +38.40% | 453,830 to 630,920 | 349,800 to 600,840 | +41.31% |
| ZHT93 active, capped at 10,000 TPS | 2 | 10,000 to 10,000 | Flat | 9,995 to 10,000 | 9,990 to 10,000 | +0.05% |
| PrimeSieve768, uncapped | 3 | 154,380 to 164,210 | +6.23% | 138,880 to 151,680 | 124,160 to 137,600 | +11.52% |
| Factorial69, uncapped | 3 | 151,385 to 159,499 | +5.36% | 132,480 to 142,720 | 128,000 to 140,800 | +7.73% |

Each active, stopped and capped pair matched 197, 978 and 99 complete RGB buffers, respectively. The loaded pairs matched full final state and retired 2,276 instructions per arm. Each evaluated 819,200 native ticks. Unity gameplay and both loaded programs continue to use one native command per interactive tick. Median recorded core time per tick fell from 5.845 to 5.449 µs on PrimeSieve768 and from 5.947 to 5.613 µs on Factorial69. The historical V2 medians were 167,588, 149,663 and 151,606 TPS for the three active workloads. The table uses fresh controls measured alongside the candidate.

## Standalone headless

Five pairs used the qualified V2 managed core and both V2 DLLs as the control. Each round alternated arm order. Rate and window statistics below are headless measurements.

| Workload | Median TPS | Paired TPS | Median 100 ms floor | Lowest 100 ms floor | Paired floor |
| --- | ---: | ---: | ---: | ---: | ---: |
| ZHT93 active | 230,336 to 238,931 | +3.59% | 158,110 to 170,130 | 156,350 to 169,160 | +8.10% |
| ZHT93 stopped | 830,764 to 940,130 | +12.37% | 557,930 to 755,580 | 546,700 to 716,900 | +34.24% |
| PrimeSieve768 | 204,369 to 208,659 | +2.11% | 185,300 to 192,800 | 178,800 to 190,100 | +5.72% |
| Factorial69 | 198,550 to 203,622 | +2.39% | 176,600 to 189,800 | 175,400 to 173,200 | +7.84% |
| MEM-256 | 282,972 to 284,035 | +0.16% | 277,760 to 280,320 | 265,600 to 264,960 | +0.69% |
| RAM-sync | 28,297 to 28,143 | −0.54% | 26,240 to 27,520 | 25,600 to 26,880 | +4.88% |
| TTA32-DC | 287,429 to 296,400 | +3.19% | 257,920 to 282,880 | 240,640 to 247,040 | +9.68% |
| TTA32-SC | 374,410 to 398,562 | +6.45% | 325,120 to 369,920 | 307,200 to 355,840 | +16.96% |
| Dense ALU-8 | 229,984 to 238,817 | +3.84% | 196,480 to 215,040 | 190,080 to 207,360 | +11.36% |
| Steady ALU-8 | 10,002,465 to 11,356,898 | +13.54% | 8,907,520 to 10,690,560 | 8,798,080 to 10,432,000 | +18.57% |
| Switching ALU-8 | 4,195,719 to 4,484,112 | +7.01% | 3,875,200 to 4,267,520 | 3,660,800 to 4,207,360 | +11.41% |
| Dense ADDER-8 | 634,860 to 654,515 | +0.26% | 460,160 to 497,280 | 440,320 to 476,800 | +3.62% |
| ADD-OSC feedback rings, initial | 2,625,673 to 2,533,982 | −3.46% | 2,428,800 to 2,032,000 | 2,288,000 to 1,582,720 | −15.92% |
| BuzzTest | 1,475,430 to 1,471,867 | +0.10% | 310,400 to 308,480 | 295,040 to 304,640 | +2.06% |

MEM-256 used 4,096 native calls for 262,144 ticks compared with 9,174. RAM-sync used 512 compared with 1,148. Switching ALU used 16,384 compared with 36,701. Gate evaluations and schedule elisions matched. The repeated dense-to-held case recovered at exactly three ticks at P50 and P99 on both arms. Its paired dense and held mean tick times improved by 4.19% and 37.21%. Factorial69 showed intermittent 7,952-byte allocation measurements on both arms. The initial short feedback-ring result triggered longer matched comparisons.

### Feedback-ring follow-up

Each long trial evaluated 12,582,912 ticks, 440,404 native calls and 905,969,664 gate evaluations. The 24 compact rings used the same byte-identical dense evaluator. No trial fell back. Two of the seven full release controls reported 6,192 allocation bytes. All other long trials reported zero.

| Comparison | Pairs | Paired TPS | Median 100 ms floor | Lowest 100 ms floor | Paired floor |
| --- | ---: | ---: | ---: | ---: | ---: |
| Qualified V2 to candidate, both complete releases | 7 | +1.08% | 2,343,680 to 2,322,560 | 2,092,160 to 1,728,000 | +0.64% |
| V2 to candidate primary DLL, same managed and dense binaries | 5 | +0.20% | 2,133,120 to 2,008,320 | 303,360 to 1,717,120 | +5.98% |
| Byte-identical candidate binaries, toggle inert on this path | 5 | −0.42% | 2,420,480 to 2,386,560 | 2,081,920 to 1,950,720 | +0.49% |

The initial 15.92% paired floor loss did not recur. The full release comparison still recorded a lower single worst interval on the candidate, and per-arm minimums moved in both directions across the controlled runs. The release gate uses the matched paired result alongside the retained dense path and the unchanged work counts. Absolute ring troughs remain a measurement uncertainty. Raw paired logs and summaries are in `work/native-core-rings-release`, `work/native-core-rings-long`, and `work/native-core-rings-identical`.

---

# Feedback Ring Floor Stabilization test results

The release control is Native Simulation Core Consolidation at `a0be07ca2202bfe4a64e07fcaead60ad7ee6dabe`. The candidate source checkpoint is `6f791448b31cea3a130dc89f2628e74e94336431`. The experiment holds the adaptive DLL and managed core byte-identical to the release. The changed ABI 13 dense plugin has SHA-256 `9D0879E2169463C7217D666400752729ABB3FDAF334AE8472502FB36FA33B192`. The source-checkpoint rebuild matched the measured plugin's `.text`, `.rdata`, `.pdata`, and `.xdata` section hashes. The entire file checksums differ between builds.

## Attribution

Byte-identical controls alternated run order with identical seeds and work. Five short-ring A/A pairs varied by +0.36% paired throughput and −1.43% paired floor. Long-ring A/A floor varied by −1.19% and p05 by −5.47%. A large mixed case varied by +6.32% on its paired floor in the short trials. No data points were trimmed.

Default .NET tiering caused a reproducible startup throughput ramp in the controls. Turning it off raised paired floors by 17.12% on compact rings, 12.90% on long rings, and 144.91% on the small single ring. It lowered the absolute worst compact window from 2,060,160 to 1,873,920 TPS, so this control left residual variation. The 100 ms diagnostics capture completed ticks, QPC boundaries, OS thread time, and CPU cycle counts. CPU cycles are used as relative work and scheduling evidence, with no conversion to wall time. [Microsoft GetThreadTimes](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getthreadtimes) · [Microsoft QueryThreadCycleTime](https://learn.microsoft.com/en-us/windows/win32/api/realtimeapiset/nf-realtimeapiset-querythreadcycletime)

With tiering off, instruction-pointer sampling placed 98.1% of compact-ring samples, 99.8% of the large independent and linked samples, and 98.9% of mixed samples in the retained dense DLL. Disassembly showed hot dirty-bit tests, summary updates, and target loads. The offset distribution concentrated within native replay while adaptive dispatch accounted for only a few samples on the large cases. The sampling traces were excluded from throughput comparisons because the sampler interrupts the execution thread. Windows denied the requested system profiling privilege, leaving hardware cache and branch-miss attribution unverified. Raw records are in `work/feedback-ring-baseline`, `work/feedback-ring-tiered`, `work/feedback-ring-ip`, and `work/feedback-ring-etw`.

## Stock correctness

| Verification | Result |
| --- | --- |
| Native proof and full development suite | Passed. The L0 lookup preserves L1 summaries when the last dirty bit is consumed. Stock checks cover propagation, memory, clocks, keyboard, RNG, audio, and display. |
| Synthetic and MainTest | 14,008 synthetic and 650 MainTest full snapshots per backend. |
| Dirty schedule, fault prefix, and live editing | 470 directed dirty/fault snapshots. Startup and periodic faults, live editing, and recovery passed. |
| ZHT93 | 572 full snapshots for each seed 21, 113, and −71237. A further 506 snapshots matched while the clock was stopped. |
| MEM-256, RAM-sync, TTA32-DC, and TTA32-SC | 306 stock snapshots per workload. |
| PrimeSieve768 and Factorial69 | Six full stock checkpoints per image, including verified program loads and instruction progress. |
| Dense, held, isolated, and renewed dense execution | 4,274 full-state comparisons. |
| Feedback topology and execution-mode matrix | 11,610 full snapshots across six topologies, three seeds, and automatic, disabled, and forced worklist policies. The initial per-tick captures observed sustained output changes, and later comparisons included unobserved batches and input transitions. |
| Directed audit across policies | 105 full-state snapshots per policy, including pending arrivals, direct overwrites, topology edits, and recoverable faults. |

The complete logs are in `work/feedback-ring-full-parity`.

## Established Windows Unity workloads

The release arms used the same Windows diagnostic executable and managed assemblies. Only the dense DLL changed. Paired floor is the median relative change of each pair's lowest complete 100 ms window. The lowest floor is the minimum across all accepted trials in that arm.

| Workload | Pairs | Median TPS | Paired TPS | Median 100 ms floor | Lowest 100 ms floor | Paired floor |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| ZHT93 active | 5 | 184,465 to 190,279 | −0.25% | 168,300 to 170,040 | 156,520 to 160,480 | −0.34% |
| ZHT93 stopped | 5 | 690,656 to 708,279 | +1.39% | 616,700 to 663,630 | 593,350 to 593,960 | +3.21% |
| ZHT93 active, 10,000 TPS cap | 2 | 10,000 to 10,000 | Flat | 10,000 to 9,995 | 10,000 to 9,990 | −0.05% |
| PrimeSieve768, first comparison | 3 | 169,674 to 170,937 | −1.24% | 154,880 to 151,040 | 149,120 to 147,200 | −2.48% |
| Factorial69, first comparison | 3 | 167,135 to 165,245 | +0.08% | 149,760 to 154,880 | 146,560 to 145,280 | +5.68% |

Each active, stopped, and capped pair matched 197, 978, and 99 complete RGB buffers, respectively. Both programmed workloads matched the full final state and 2,276 retired instructions per arm over 819,200 evaluated native ticks. The PrimeSieve768 floor prompted a fresh paired comparison. Raw evidence is in `work/feedback-final-unity-active`, `work/feedback-final-unity-idle`, `work/feedback-final-unity-cap`, and `work/feedback-final-unity-loaded`.

## Established standalone matrix

Each row used five interleaved release pairs. Both arms had the same managed and adaptive binaries and the default runtime settings.

| Workload | Median TPS | Paired TPS | Median 100 ms floor | Lowest 100 ms floor | Paired floor |
| --- | ---: | ---: | ---: | ---: | ---: |
| ZHT93 active | 237,412 to 236,543 | −0.05% | 169,100 to 169,920 | 163,530 to 167,340 | +0.87% |
| ZHT93 stopped | 947,836 to 951,778 | +0.07% | 768,100 to 760,370 | 703,180 to 754,340 | −0.24% |
| PrimeSieve768 | 209,145 to 210,883 | +0.70% | 199,000 to 198,700 | 187,600 to 194,500 | +0.15% |
| Factorial69 | 201,566 to 205,108 | +1.02% | 188,400 to 191,200 | 164,000 to 184,100 | +0.64% |
| MEM-256 | 284,477 to 283,591 | +0.21% | 277,760 to 279,680 | 270,080 to 272,000 | +0.23% |
| RAM-sync | 28,753 to 28,842 | +0.69% | 27,520 to 27,520 | 26,880 to 26,240 | +2.33% |
| TTA32-DC | 299,273 to 298,334 | +0.29% | 276,480 to 268,160 | 248,960 to 259,840 | −5.32% |
| TTA32-SC | 397,533 to 397,177 | −0.90% | 371,840 to 366,720 | 368,640 to 340,480 | −2.72% |
| Dense ALU-8 | 236,886 to 249,164 | +6.02% | 209,280 to 225,920 | 176,640 to 219,520 | +11.31% |
| Steady ALU-8 | 11,363,243 to 11,300,514 | +0.38% | 10,789,760 to 10,836,480 | 10,586,880 to 10,739,200 | +0.57% |
| Switching ALU-8 | 4,481,441 to 4,466,521 | −0.33% | 4,265,600 to 4,281,600 | 4,087,680 to 4,183,040 | +0.98% |
| Dense ADDER-8 | 654,491 to 688,509 | +5.20% | 505,600 to 529,920 | 499,840 to 522,240 | +5.21% |
| ADD-OSC | 2,591,389 to 2,864,817 | +9.04% | 2,430,080 to 2,651,520 | 2,421,120 to 2,103,680 | +7.45% |
| BuzzTest | 1,463,266 to 1,453,688 | −0.58% | 313,600 to 309,760 | 304,000 to 305,920 | −0.81% |

Dense-to-held recovery stayed at exactly three ticks at P50 and P99 with identical native tick and gate counts. Its paired dense mean time improved 4.49%, and held mean time moved by +0.47%. The TTA32 floor losses prompted longer release and byte-identical comparisons. Raw data is in `work/feedback-final-full-headless`.

## Feedback on the Windows Unity simulation worker

Five alternating-order pairs per topology used uncapped one-tick Unity advances with the normal live project, visual sync, and simulation worker. Each of the 30 output traces showed oscillation and matched its paired reference exactly. The workload was validated at 4,194,304 ticks for the single ring, 2,097,152 for compact rings, 1,048,576 for long and mixed networks, and 524,288 for independent and linked networks. These generated projects supplement the established gameplay and programmed routes above. The p05 column is the paired change in each trial's fifth percentile of complete 100 ms throughput windows. CV is the population coefficient of variation of trial-average TPS.

| Topology | Median TPS | Paired TPS | Paired p05 | Median 100 ms floor | Lowest 100 ms floor | Paired floor | TPS CV |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Compact ADD-OSC | 853,472 to 927,665 | +4.92% | +10.06% | 689,380 to 787,990 | 675,470 to 611,260 | +16.66% | 2.82% to 2.72% |
| Single short ring | 1,407,427 to 1,432,288 | +1.77% | +0.89% | 1,222,750 to 1,225,920 | 1,097,350 to 1,182,030 | +0.26% | 1.95% to 0.44% |
| Long rings | 530,831 to 562,774 | +6.59% | +8.35% | 457,640 to 480,100 | 418,830 to 470,770 | +8.35% | 1.03% to 1.78% |
| Large independent rings | 204,359 to 222,750 | +7.60% | +12.53% | 173,660 to 195,110 | 155,980 to 191,140 | +10.24% | 3.60% to 2.85% |
| Linked feedback networks | 183,435 to 201,539 | +9.25% | +12.08% | 159,880 to 175,710 | 144,070 to 164,820 | +10.63% | 5.51% to 3.36% |
| Mixed feedback and quiet logic | 577,467 to 621,873 | +7.35% | +10.01% | 498,920 to 555,920 | 419,230 to 473,720 | +10.01% | 2.39% to 3.28% |

The lowest compact candidate window was the first interval of its trial. It was charged 78.125 ms of thread CPU time, with a similar measured thread-cycle count to that trial's median window. The other paired and lower-percentile values improved. This isolated trough remains included. Raw traces, thread accounting, and exact output comparisons are in `work/feedback-final-unity-rings-verified`.

Five Windows player A/A trials per network used identical binaries, with the same output and instrumentation. The compact A/A comparison moved −2.22% in throughput, −7.06% at p05, and −4.49% on the paired floor. Absolute lowest intervals were 673,220 and 674,420 TPS. Long-ring A/A moved +0.72% in throughput and +1.83% at p05 and the paired floor. Its absolute lowest intervals were 386,450 and 459,570 TPS. These traces are in `work/feedback-final-unity-aa-verified`.

## Guard-load follow-up on the shared replacement

The short TTA32-DC minimum occurred in the first three windows of every trial on each arm. The within-run median window throughput was 301,440 to 304,320 TPS. Five 1,048,576-tick pairs with a 131,072-tick warm-up and tiering disabled measured a −0.65% DC paired floor. Its long byte-identical comparison moved +0.65%. The corresponding SC floors were +0.00% for the release comparison and +2.12% for the byte-identical control. The short TTA32 floor reductions were not reproduced. Both original minima and long comparisons are retained.

| Actual Windows Unity repeat | Pairs | Median TPS | Paired TPS | Median 100 ms floor | Lowest 100 ms floor | Paired floor |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| PrimeSieve768 | 5 | 172,083 to 170,324 | −0.36% | 157,440 to 151,680 | 149,120 to 145,920 | −3.12% |
| Factorial69 | 5 | 167,806 to 167,919 | +0.07% | 150,400 to 155,520 | 135,040 to 140,160 | +3.40% |

Every PrimeSieve768 pair in both series had a lower candidate floor, even though its mean throughput and core time varied in both directions. That reproducible regression withheld the shared replacement from release. The split candidate keeps the previous dense peer for adaptive fallback and uses direct lookup on the existing compact path.

## Split candidate guard loads

The refined implementation is `e6dec50c1eae1888a8ef042d62fd8d751d11d90e`. Its primary DLL SHA-256 is `E1894CFEF4B24BB04B84A54450575F7EA3ADFE89B62B91DFA430F0EBA32779DC`. It still uses the screened compact plugin. `dls_sim_prior.dll` is the byte-identical old dense plugin with SHA-256 `38C34FD59AE9809E10F4283E7F2B69AE8DF4269B0CAEFC526390810F40EEB921`. The native loader probe verified both adaptive exports bind to the prior DLL when present and to the shared dense DLL in the two-plugin layout.

| Actual Windows Unity, split candidate | Pairs | Median TPS | Paired TPS | Median 100 ms floor | Lowest 100 ms floor | Paired floor |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| PrimeSieve768 | 5 | 168,550 to 173,428 | +1.11% | 146,560 to 155,520 | 131,200 to 154,240 | +8.48% |
| Factorial69 | 5 | 168,670 to 166,374 | −1.48% | 151,040 to 151,680 | 148,480 to 147,840 | +0.85% |

The matched full program states included 2,276 retired instructions per image and arm over 819,200 native ticks. The shared replacement's PrimeSieve768 floor regression did not recur. The control in this run had one unusually low interval, which is included. Raw data is in `work/feedback-split-unity-loaded`.

## Split Windows Unity qualification

These trials used the exact three-DLL split package. Every one of the 18 feedback pairs matched its oscillating output trace. The gains from the earlier shared replacement are recorded above for comparison.

| Topology | Pairs | Median TPS, control to split | Paired TPS | Paired p05 | Median 100 ms floor | Lowest 100 ms floor | Paired floor | TPS CV |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Compact ADD-OSC | 3 | 859,244 to 866,800 | +1.80% | −1.30% | 748,450 to 741,420 | 690,210 to 633,670 | +2.98% | 1.32% to 3.01% |
| Single short ring | 3 | 1,434,157 to 1,419,452 | −1.48% | +0.14% | 1,254,870 to 1,234,190 | 1,234,900 to 1,215,640 | −1.56% | 1.51% to 1.42% |
| Long rings | 3 | 528,723 to 565,678 | +5.53% | +7.28% | 433,140 to 479,890 | 431,460 to 464,680 | +7.28% | 2.05% to 2.16% |
| Large independent rings | 3 | 205,758 to 212,092 | +4.27% | +3.18% | 183,160 to 191,550 | 175,980 to 178,930 | +2.44% | 1.10% to 1.28% |
| Linked feedback networks | 3 | 187,145 to 188,832 | −0.83% | +2.75% | 159,680 to 166,760 | 157,030 to 153,700 | +1.81% | 1.14% to 6.99% |
| Mixed feedback and quiet logic | 3 | 559,057 to 587,957 | +4.34% | +19.62% | 424,170 to 511,770 | 408,780 to 507,410 | +19.62% | 8.87% to 0.78% |

Compact ADD-OSC earned a longer follow-up because the short paired gain coincided with a lower p05 and absolute low. The linked gains were smaller than in the shared replacement. The mixed control included a low-throughput trial. Raw results are in `work/feedback-split-unity-rings`.

| ZHT93, split candidate | Pairs | Median TPS | Paired TPS | Median 100 ms floor | Lowest 100 ms floor | Paired floor |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Active | 5 | 188,698 to 185,267 | −1.29% | 177,370 to 172,410 | 173,420 to 158,150 | −3.69% |
| Stopped | 5 | 691,647 to 698,813 | +1.98% | 621,080 to 656,590 | 489,030 to 598,930 | −2.00% |
| Active, 10,000 TPS cap | 2 | 10,000 to 10,000 | Flat | 10,000 to 10,000 | 10,000 to 10,000 | Flat |

All ZHT93 pairs matched complete RGB buffers. Active ZHT93 was lower on the 100 ms floor in all five pairs, with a much smaller −0.62% paired change in the 250 ms floor. A targeted repeat and byte-identical Windows control are required before release selection.

## Split standalone matrix

Five interleaved pairs ran each workload. The staging audit verified the prior DLL in every candidate host and its absence in the controls. These are standalone measurements.

| Workload | Median TPS, control to split | Paired TPS | Median 100 ms floor | Lowest 100 ms floor | Paired floor |
| --- | ---: | ---: | ---: | ---: | ---: |
| ZHT93 active | 235,786 to 232,930 | −1.47% | 169,050 to 167,770 | 167,820 to 167,170 | −0.76% |
| ZHT93 stopped | 937,461 to 943,662 | +0.65% | 751,740 to 757,950 | 750,010 to 746,450 | +0.99% |
| PrimeSieve768 | 211,205 to 208,268 | +0.60% | 201,600 to 200,500 | 187,400 to 181,100 | −0.20% |
| Factorial69 | 201,400 to 203,369 | +1.16% | 191,000 to 196,200 | 188,400 to 193,000 | +2.39% |
| MEM-256 | 283,467 to 281,441 | −0.57% | 278,400 to 275,200 | 254,080 to 264,320 | −1.59% |
| RAM-sync | 28,491 to 28,800 | +1.10% | 27,520 to 27,520 | 26,880 to 26,240 | −2.22% |
| TTA32-DC | 301,048 to 295,026 | −2.00% | 280,960 to 286,080 | 279,040 to 241,920 | +0.23% |
| TTA32-SC | 401,162 to 390,983 | −2.10% | 381,440 to 371,200 | 368,000 to 366,720 | −1.53% |
| Dense ALU-8 | 237,072 to 239,047 | +0.47% | 215,040 to 220,800 | 211,200 to 218,880 | +2.68% |
| Steady ALU-8 | 11,319,691 to 11,341,175 | +0.01% | 10,768,000 to 10,812,800 | 7,715,840 to 9,992,320 | +0.87% |
| Switching ALU-8 | 4,447,223 to 4,493,104 | +0.44% | 4,176,000 to 4,230,400 | 4,128,640 to 3,536,000 | −1.13% |
| Dense ADDER-8 | 654,134 to 690,958 | +5.41% | 504,320 to 525,440 | 494,720 to 517,120 | +3.79% |
| ADD-OSC | 2,632,494 to 2,752,926 | +4.91% | 2,469,760 to 2,624,000 | 2,416,640 to 2,026,240 | +7.00% |
| BuzzTest | 1,481,401 to 1,463,461 | −1.73% | 316,160 to 317,440 | 315,520 to 311,040 | −0.20% |

Dense-to-held recovery matched the control at three ticks at P50 and P99. Work counts matched and there were zero no-elision epochs. The raw matrix is in `work/feedback-split-headless`.

### Standalone feedback topologies

Five more pairs per topology exercised the split path with default tiering and measured all windows after the same warm-up in both arms. These controls complement the Windows Unity trials.

| Topology | Median TPS | Paired TPS | Paired p05 | Median 100 ms floor | Lowest 100 ms floor | Paired floor | TPS CV |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Compact ADD-OSC | 2,544,097 to 2,742,766 | +6.95% | +8.40% | 2,058,880 to 2,240,640 | 2,027,520 to 2,024,320 | +4.64% | 2.13% to 1.44% |
| Single short ring | 33,708,739 to 34,725,269 | +3.27% | +2.56% | 15,881,600 to 16,355,200 | 15,018,240 to 15,304,320 | +2.56% | 1.19% to 1.21% |
| Long rings | 1,003,207 to 1,074,322 | +6.10% | +4.80% | 884,480 to 935,680 | 780,800 to 796,160 | +4.80% | 1.18% to 2.20% |
| Large independent rings | 310,854 to 309,446 | +0.13% | −1.25% | 267,520 to 265,600 | 241,280 to 204,160 | −1.19% | 4.73% to 2.58% |
| Linked feedback networks | 266,823 to 271,470 | +0.89% | +0.96% | 264,320 to 264,960 | 210,560 to 204,800 | +0.96% | 8.87% to 9.91% |
| Mixed feedback and quiet logic | 1,081,163 to 1,089,602 | +0.14% | +1.75% | 951,040 to 967,680 | 890,880 to 948,480 | +1.75% | 2.21% to 0.94% |

Raw windows and binary identities are in `work/feedback-split-rings`. Compact and long improvements persist on the standalone host. Larger networks kept their qualified adaptive fallback. Absolute troughs still varied.

## Ordinary Windows player smoke

The fresh ordinary player verified all three DLL hashes. On a copied ZHT93 project, the stock frontend rendered the circuit, paused at 0, advanced to exactly 1 with Space, and resumed with Ctrl+Space. Pressing C started the circuit clock and displayed the moving Pong state. The log shows DirectIR readback with 49 bound chips. Alt+F4 closed the process with exit code 0. See `work/feedback-ring-split-ordinary-smoke-resumed.log` and `work/feedback-ring-split-ordinary-smoke-exit.txt`.

## Exact split-package stock parity

The corrected general stock run used the verified three-DLL layout in all six hosts. Each backend matched 14,008 synthetic and 650 MainTest snapshots. The remaining parity checks included 470 dirty and fault snapshots, the three ZHT93 active seeds and stopped clock, six programmed checkpoints for each program, four memory and TTA workloads, and 4,274 mode-transition snapshots. Propagation, live editing, pending arrivals, and fault recovery matched stock. The existing exact-package policy runs also passed 11,610 feedback snapshots across 54 cases and three 105-snapshot directed audits. Raw logs are in `work/feedback-split-stock-package` and `work/feedback-split-policy-stock-run.log`.

## Split ZHT93 floor follow-up

| Active Unity comparison | Pairs | Median TPS | Paired TPS | Median 100 ms floor | Lowest 100 ms floor | Paired floor |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Qualified control to split, repeat | 5 | 182,529 to 187,813 | +2.89% | 164,300 to 174,090 | 137,220 to 154,480 | +3.01% |
| Byte-identical qualified control | 5 | 178,492 to 184,640 | +2.07% | 160,980 to 160,040 | 145,550 to 155,050 | +1.26% |

Across all ten release pairs, paired changes were +0.33% TPS, −1.13% at the 100 ms floor, and −0.03% at the 250 ms floor. The initial 100 ms loss reversed on the repeat, and the magnitude of the pooled shift falls within the byte-identical trials, which ranged from −3.68% to +9.96%. The initial and repeat comparisons both matched all RGB data. Raw evidence is in `work/feedback-split-unity-active-repeat` and `work/feedback-split-unity-active-aa`.

## Longer compact-ring Unity comparison and release decision

Five additional interleaved pairs evaluated 4,194,304 interactive native ticks per arm. Every pair matched oscillating output exactly. Native calls, evaluated ticks, and fallback counts matched.

| Topology | Median TPS | Paired TPS | Paired p05 | Median 100 ms floor | Lowest 100 ms floor | Paired floor | TPS CV |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Compact ADD-OSC, longer runs | 851,467 to 915,399 | +10.73% | +8.86% | 698,500 to 765,750 | 585,850 to 707,000 | +9.06% | 2.03% to 4.84% |

The longer Unity pairs confirm the short paired compact gain and show an improvement in both p05 and the absolute low. The original short-run candidate low of 633,670 TPS remains in the record. The split configuration qualifies with sustained compact and long-ring gains, the recovered PrimeSieve768 floor, exact stock semantics through mode transitions, and the verified Windows smoke. Individual troughs still vary by series, and some hardware-level causes remain unresolved. Raw intervals and output checks are in `work/feedback-split-unity-compact-long`. The campaign-wide gate results are in `work/feedback-ring-qualification-status.log`.

# Native Replay Kernel Optimization test results

The qualification control is the Feedback Ring Floor Stabilization release at `5b7d181b2a86513cf3628652447a964bef321972`. Tests run on the existing Ryzen 5 5600 Windows host. The CPU profile uses .NET standalone diagnostics. Actual Windows Unity results are recorded separately. The target of 200,000 TPS on active ZHT93 is a stretch goal.

| Qualified DLL | SHA-256 |
| --- | --- |
| `dls_sim_native.dll` | `E1894CFEF4B24BB04B84A54450575F7EA3ADFE89B62B91DFA430F0EBA32779DC` |
| `dls_sim_dense.dll` | `9D0879E2169463C7217D666400752729ABB3FDAF334AE8472502FB36FA33B192` |
| `dls_sim_prior.dll` | `38C34FD59AE9809E10F4283E7F2B69AE8DF4269B0CAEFC526390810F40EEB921` |

## Warmed selection screen

Three interleaved standalone pairs per arm used the qualified compact and fallback DLLs. These results are from .NET with tiering disabled. The paired floor is the median of each pair's relative change in its lowest complete 100 ms interval. Absolute lows retain every trial. Full logs are in `work/native-replay-aa`, `work/native-replay-screen-arrival`, and `work/native-replay-screen-rom`.

| Workload | Byte-identical paired floor | Ordered-arrival paired TPS | Ordered-arrival paired floor | ROM paired floor |
| --- | ---: | ---: | ---: | ---: |
| ZHT93 active | −2.33% | +6.66% | +6.46% | +1.23% |
| ZHT93 stopped | −3.50% | +18.91% | +19.15% | −2.43% |
| PrimeSieve768 | −0.29% | +3.85% | +3.51% | +0.63% |
| Factorial69 |  | +1.98% | −0.94% | +0.25% |
| MEM-256 | +2.06% | +38.57% | +36.49% | +9.07% |
| TTA32-DC | +8.84% | −0.04% | −0.43% | +0.43% |
| Dense ALU | +5.73% | −1.98% | +0.00% | +1.12% |

The ordered-arrival screen's MEM-256 median rose from 277,244 to 384,216 TPS. Its worst interval moved from 226,560 to 136,960 TPS. Final qualification includes fresh trials with all complete windows and a matched thread-cycle comparison.

## Stock parity and ordinary player

The exact three-DLL candidate passed the full stock suite. Each backend matched 14,008 synthetic and 650 MainTest full snapshots. The remaining checks included 470 directed dirty and fault snapshots, three active ZHT93 seeds and stopped-clock ZHT93, six programmed checkpoints per image, MEM-256, RAM-sync, TTA32-DC and TTA32-SC, and 4,274 mode-transition comparisons. The suite included live editing, pending arrivals, PRNG and keyboard state, startup and periodic reorder faults, and recovery. The native readiness proof also passed. Logs are in `work/native-replay-final-stock`.

The ordinary Windows 6000.0.46f1 player used the exact candidate primary DLL and both verified peers. It rendered the copied ZHT93 project, paused at zero, advanced to one with Space, resumed, accepted the circuit's clock input, and rendered Pong. Alt+F4 exited with code 0. DirectIR reported 49 bound chips. See `work/native-replay-ordinary-smoke.log` and `work/native-replay-ordinary-exit.txt`.

Separate automatic, disabled, and forced policy runs passed 11,610 full snapshots across 54 feedback and mixed-activity cases and 315 directed snapshots. See `work/native-replay-final-policy-run.log`.

## Actual Windows Unity

The candidate and qualified control used the same Unity executable and managed assemblies with matching dense DLLs. The candidate primary is `210FC4B4F7EBA61094CF7C2E0AEE68A1C58284F6418D0B112CFE6DA6F52CE13C`. Percentile and floor rates use complete 100 ms windows. CV is the coefficient of variation of trial-average throughput.

| Workload | Pairs | Median TPS | Paired TPS | Paired p05 | Median 100 ms floor | Absolute lowest intervals | Paired floor | TPS CV |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| ZHT93 active | 5 | 181,652 to 192,292 | +3.94% | +1.98% | 161,540 to 179,440 | 128,310 to 154,660 | +1.98% | 3.18% to 3.71% |
| ZHT93 stopped | 5 | 679,261 to 757,801 | +12.44% | +11.92% | 628,260 to 697,900 | 562,040 to 688,940 | +11.92% | 2.26% to 0.90% |
| ZHT93 active, cap 10,000 TPS | 2 | 10,000 to 10,000 | Flat | Flat | 10,000 to 10,000 | 10,000 to 10,000 | Flat | 0.00% to 0.00% |
| PrimeSieve768 | 3 | 164,298 to 171,228 | +4.22% | +5.24% | 146,560 to 145,920 | 144,000 to 144,640 | −1.31% | 2.18% to 1.02% |
| Factorial69 | 3 | 162,072 to 165,685 | +2.87% | +4.39% | 136,320 to 146,560 | 136,320 to 145,280 | +6.57% | 2.78% to 2.52% |

Each active, stopped, and capped ZHT93 pair matched 197, 978, and 99 complete RGB buffers, respectively. The paired active 250 ms floor improved 4.12%. The fastest active candidate run was 197,572 TPS. The 200,000 TPS stretch goal was not reached. Raw results are in `work/native-replay-final-unity-active`, `work/native-replay-final-unity-idle`, and `work/native-replay-final-unity-cap`.

PrimeSieve768 and Factorial69 matched full final states, including 2,276 retired instructions over 819,200 native ticks in each arm. PrimeSieve768's paired 100 ms minimum moved −1.31%, and its fifth percentile, absolute minimum, and throughput improved. The raw programmed checks are in `work/native-replay-final-unity-loaded`.

### Windows Unity feedback and mixed activity

All 18 paired traces matched complete oscillating outputs and physical work counts. Each topology used three interleaved pairs. The dense DLLs were byte-identical between releases. Raw intervals and output checks are in `work/native-replay-final-unity-rings`.

| Workload | Median TPS | Paired TPS | Paired p05 | Median 100 ms floor | Absolute lowest intervals | Paired floor | TPS CV |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Compact ADD-OSC | 869,662 to 911,249 | +3.72% | +2.99% | 794,060 to 797,150 | 703,250 to 768,940 | −1.03% | 3.64% to 1.85% |
| Single short ring | 1,429,406 to 1,426,081 | −0.23% | +3.81% | 1,221,040 to 1,245,600 | 1,216,430 to 1,186,160 | +1.22% | 1.55% to 1.32% |
| Long rings | 536,502 to 544,272 | +5.59% | +4.68% | 472,060 to 494,140 | 453,210 to 481,480 | +4.68% | 2.90% to 4.29% |
| Large independent rings | 209,729 to 202,599 | −1.53% | +3.47% | 179,820 to 186,040 | 165,780 to 165,000 | −0.47% | 3.73% to 3.58% |
| Linked feedback | 170,227 to 181,361 | +6.54% | +8.61% | 157,890 to 157,710 | 141,140 to 153,610 | +8.43% | 9.67% to 1.42% |
| Mixed feedback and quiet logic | 566,797 to 567,790 | +0.25% | −1.71% | 508,990 to 500,290 | 507,560 to 487,700 | −1.71% | 0.59% to 0.69% |

The candidate had a lower minimum in each of the first three mixed pairs. Two follow-up series ran 2,621,440 ticks per trial and compared 2,569 output snapshots per pair. All ten pairs matched the complete oscillating trace and work counts and shut down cleanly. The byte-identical series measured −1.48% paired TPS, −2.01% p05, and −1.51% paired floor. The candidate series measured 575,515 to 586,849 TPS median, +3.30% paired TPS, −1.35% p05, and +5.24% paired floor. Absolute lows rose from 444,720 to 460,970 TPS. Trial TPS CV was 1.67% to 1.96%. The short-series floor drop did not reproduce. The small p05 difference remains within the observed A/A difference. Logs are in `work/native-replay-final-unity-mixed-aa` and `work/native-replay-final-unity-mixed-long`.

## Standalone .NET performance

Five interleaved pairs ran with tiered compilation disabled. All logged work counts matched. CV describes the distribution of trial-average TPS. A dash indicates that the older standalone diagnostic did not save complete window samples for p05. See the preceding Unity table for ZHT93 and the programmed workloads, and the compact feedback follow-up below.

| Workload | Median TPS | Paired TPS | Paired p05 | Absolute lowest 100 ms interval | Paired 100 ms floor | TPS CV |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| ZHT93 active | 269,521 to 280,308 | +4.17% | – | 260,220 to 267,440 | +4.35% | 0.42% to 0.88% |
| ZHT93 stopped | 1,026,822 to 1,172,009 | +13.21% | – | 1,007,770 to 1,117,240 | +12.83% | 0.55% to 2.88% |
| PrimeSieve768 | 212,381 to 221,043 | +4.08% | – | 156,600 to 170,400 | +3.07% | 0.59% to 1.96% |
| Factorial69 | 208,695 to 215,923 | +3.47% | – | 201,700 to 194,000 | +3.80% | 0.46% to 1.13% |
| MEM-256 | 284,670 to 396,431 | +39.14% | +39.18% | 277,120 to 364,800 | +39.18% | 0.24% to 1.85% |
| RAM-sync | 28,676 to 34,865 | +21.40% | +22.73% | 26,880 to 31,360 | +22.73% | 0.70% to 1.36% |
| TTA32-DC | 305,201 to 308,206 | +0.71% | +0.85% | 295,680 to 297,600 | +0.85% | 0.81% to 0.94% |
| TTA32-SC | 409,049 to 406,989 | +0.53% | +0.16% | 373,760 to 393,600 | +0.16% | 3.68% to 0.82% |
| ALU-8 dense | 239,316 to 240,583 | +0.76% | +0.83% | 226,560 to 225,280 | −0.82% | 0.77% to 1.08% |
| ALU-8 steady | 13,847,260 to 15,145,347 | +9.84% | +9.30% | 13,591,680 to 14,822,400 | +9.30% | 0.62% to 1.20% |
| ALU-8 switching | 5,090,427 to 5,375,921 | +4.82% | +6.17% | 4,989,440 to 5,300,480 | +6.17% | 0.98% to 1.18% |
| ADDER-8 dense | 740,947 to 735,451 | −1.33% | −1.22% | 618,240 to 694,400 | −1.22% | 1.41% to 1.99% |
| Compact ADD-OSC, original host paths | 2,917,297 to 2,217,061 | −24.23% | – | 2,542,080 to 2,120,320 | −23.27% | 1.13% to 0.50% |
| BuzzTest | 1,895,921 to 1,894,030 | −0.02% | +0.14% | 1,688,960 to 1,638,400 | +0.14% | 3.12% to 2.99% |

Dense-to-held recovery remained 3 ticks at median and P99 with identical work counts. Three extra interleaved thread-cycle comparisons, covering the diagnostics' initialization, warmup, and measured execution, showed −3.40% for active ZHT93, −3.06% for PrimeSieve768, and −23.71% for MEM-256. See `work/native-replay-thread-cost` and `work/native-replay-final-headless`.

### Compact feedback attribution

All original observations are preserved. Both sampled versions spent about 98% of sampled execution in the same SHA-verified compact evaluator. The original host pair repeated the gap with the qualified primary DLL on both sides. A separate one-directory crossover changed only the primary DLL and did not repeat the gap. The suite records both the A/A and A/B results, including the lowest individual intervals.

Three paired trials per arrangement on the exact original paths established that the slow rate follows the host location. With the qualified primary installed in both paths, the original `fixed` path lost 24.31% TPS and 23.90% paired floor. With the primaries reversed, `fixed` still lost 24.69% TPS and 23.91% floor while running the qualified DLL. Module addresses and all trial timings are in `work/native-replay-add-osc-exact-paths`. After the crossover both original DLL hashes were restored. Five longer A/B pairs through the same host location measured +0.64% TPS and +0.32% paired floor. The lowest individual windows were 763,520 TPS for the control and 2,388,480 TPS for the candidate. An extra three-pair cycle comparison there measured +0.65% candidate thread cycles with the same tick and gate counts. The reproduction establishes a host-dependent effect. The exact driver of that effect remains unresolved.

An independent warmed five-pair test using distinct copied host paths measured −1.36% TPS, −2.72% p05, and −10.97% paired floor. The lowest intervals were 2,597,760 and 2,254,720 TPS. The worst candidate interval showed 22.9% higher thread cycles per tick than its median. This run is in `work/native-replay-compact-warmed`.

The subsequent warmed same-path test interleaved five A/A pairs and five A/B pairs after 131,072 warmup ticks. Each arm measured 12,582,912 ticks. With the scheduler free to move the worker, the identical A/A floor differed by +10.27%. The A/B candidate had +0.01% paired TPS, −3.38% p05, and −1.85% paired floor. The A/B absolute lows were 2,634,240 and 2,200,960 TPS. All trial and window logs are in `work/native-replay-compact-warmed-crossover`. A pinned-worker diagnostic checks the residual p05 and absolute minimum difference.

The five-pair same-path repeat on logical CPU 6 measured +0.81% paired TPS, +2.40% p05, and +2.63% paired floor. The pinned A/A floor varied +0.87%. The lowest pinned windows in the A/B series were 765,440 and 780,160 TPS. Trial average TPS CV was 5.01% to 2.50%. Paired thread cycles per tick changed +0.03% unpinned and −0.54% pinned. The warmed p05 and absolute minimum drops did not reproduce under affinity control or in the Windows Unity compact test. Both releases still encountered isolated compact troughs. See `work/native-replay-compact-warmed-cpu6` for every window.

## Release decision

The branchless ordered-arrival change qualified on the full stock, standalone, and actual Windows player matrix. The compact and adaptive fallback DLLs remain byte-identical to Feedback Ring Floor Stabilization. The original standalone host-path effect and unpinned tail differences are retained in the results above. The experiment did not determine the low-level cause of every trough. The ROM variant remained experimental because its targeted workloads showed little floor benefit and lower median throughput. The selected implementation is `436799d24e2ba04fceb77b92ae1002cde035cdcc`, with the full release checkpoint at `campaign/native-replay-optimization`.
