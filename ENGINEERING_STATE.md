# Frontend Optimization V2

The v1.3.0 branch keeps all four v1.2.0 native plugins. See the [engineering handoff](FrontendV2/HANDOFF.md).

# Performance Renaissance update

See the [Performance Renaissance record](Renaissance/HANDOFF.md) for the candidate following v1.1.0. Earlier records below are historical.

# Emergency stabilization update

The current isolated production code is c07d685, based on Campaign 08 (08421bb). The signed-frame native fallback is corrected. See the [current handoff](Emergency/HANDOFF.md), [investigation](Emergency/REPORT.md), [test results and limitations](Emergency/TEST_RESULTS.md), [experiment ledger](Emergency/EXPERIMENT_LEDGER.md) and [external regression kit procedure](Emergency/REPRODUCE.md). Player and evidence files remain separate from this repository.

## Previous record

# Engineering state

**Updated December 6, 2026**

## Environment and provenance

- Windows x64 host and target AMD Ryzen 5 5600 (Zen 3, 6C/12T, AVX2, BMI1/BMI2, POPCNT, 32 MiB L3).
- .NET SDK 10.0.400 and runtime 10.0.11 were used. The SDK installation lacked the .NET Standard 2.1 pack. NuGet was unreachable from the restricted shell, so the official Microsoft NETStandard.Library.Ref 2.1.0 package was downloaded separately and restored from a local feed.
- Prior handoff inventory lists MinGW64 GCC 16.1.0 at `C:/msys64/mingw64/bin/gcc.exe` and MSVC Build Tools 14.44.35207. Native compilation and execution were outside this pass.
- Unity Editor 6000.0.46f1 is unavailable in this environment. Unity import, Editor/Player compilation and Burst AOT remain unverified.
- The pinned upstream baseline is `7aeb66ddff44f916ff7fafb043ab4476ef4409fe`, tagged `upstream-dls-2.1.6`. The original simulator files remain authoritative. The local, gitignored lucasBertola reference checkout at `9f9caa2` remains available for research.

## Current implementation

- Four-project standalone solution. The shared C# 9 core targets .NET Standard 2.1 and the CLI and diagnostic hosts target .NET 10.
- Unity settings, wire arrays and mixed description vector/color call sites were audited and adapted. Serializer error logging is wired in the Unity frontend, and the frontend still uses the upstream simulator.
- The diagnostic host compiles the unchanged upstream sources with controlled input, a seeded random stream and a stopped audio clock. Reference parity corrections include whole-buffer memory updates, saved-key case and the exact operation order of audio gain calculations.
- The managed compiler and interpreter use indexed chips, gate operations, ordered arrivals, per-chip schedules and managed signal storage. Topology edits and snapshots synchronize with an edit graph. Each real frame reseeds PCG from System.Random and processes every arrival in order. Instances use a single simulation writer, with atomic keyboard input.
- Managed x64 ABI revision 2 checks record sizes and offsets. Alignment, fanout beyond 65,535 targets and retained backend payload have developer diagnostics. Native step execution and a runtime ABI handshake remain pending.
- The headless CLI provides stock-vs-reference and stock-vs-IR verification plus a baseline benchmark. Its project reads are read-only. The development suite uses MainTest and synthetic circuits. The original SUBLEQ-16 and TTA32 projects and independent qualification remain protected under AGENTS.md.
- Development diagnostics are green for the recorded coverage. See `TEST_RESULTS.md` for results, failed checks and the rejected slot-access optimization. Unity validation and independent qualification remain outstanding.

## Managed performance phase

- Measured the reference and managed IR on ALU-8, MEM-256, RAM-sync, DISP-7 and BuzzTest. Sampled stacks show traversal and its inlined propagation and evaluation dominate the larger cases. The benchmark now exposes real and logically advanced frames, actual builtin executions, random draws, schedule swaps, stepping and startup allocations, full construction time, IR compile time and memory footprints.
- Retained managed arrays for live pin values, linear replay of the current stock order on normal frames, a two-level dirty bitset for pure builtin evaluation, and pre-sized IR compiler buffers. All propagation and random handling still run each real frame. Reorder passes and every eligible dynamic-reorder frame use the original managed IR tree walk.
- The reference backend, stock oracle sources and existing development comparison fields are preserved. The new developer fixtures exercise output overwrite and repeated self-arrival cases.
- GCC 16.1.0 compiled and executed the draft revision 2 C ABI probe with Zen 3 flags. That probe covered layout only. See the scalar execution milestones below.
- EventPipe stack capture succeeded. WPR hardware-counter attempts returned access denied in both execution contexts. Cache-miss rates are unavailable here. Working-set measurements and scaling across smaller and larger circuits are recorded separately.

## Scalar native execution and compiled artifacts

- The Windows x64 scalar backend is independent of the default managed selector. It runs ordinary intervals through the revision 2 IR context and versioned scalar companion ABI. The host handles initialization and every stock reorder boundary. Eligible ordinary intervals use the original System.Random reseeds and native ordered PCG consuming arrivals. Buzzer and display-memory operations can take the existing managed path. In addition to the four stateful builtins below, the C kernel runs NAND, tristate, clock, bus, merge and split operations plus stock no-ops.
- Flat native arrival ranges are retained. The profiling pass found that propagation and schedule replay dominate MEM-256 despite the reduction in gate evaluations. Physical aliasing over immutable disconnected input cells passed parity in a separate experiment. RAM-sync shared 28 cells and took a throughput and memory hit, so the implementation was removed from the delivered kernel.
- An explicitly configured persistent cache stores the immutable native pin, gate and route-source tables. It checks the structural SHA-256 key, format and payload checksum, then validates semantic binding before publishing buffers to the kernel. It uses atomic file publication and treats corruption as a miss. This is the first cached IR artifact, with graph construction, live schedule and instance state still per instance.
- The portable scalar DLL remains the default native build. The Zen 3 build is independently selectable and checks CPU and OS feature support during the handshake. Burst and a standalone cache for the whole IR remain pending.

## Native RAM, ROM, PULSE and KEY

The December 7 builtin milestone used scalar companion ABI revision 4 (392 bytes). It uses the managed IR instance's live memory and the atomic keyboard mask. Ordinary frames for these four builtins now run in the portable C kernel when the circuit is eligible. At that milestone the host ran startup and reorder frames. The managed fallback remains available for unsupported operations and layouts. Headless benchmarks report completed native and fallback frames separately.

The standalone Release build and full-state development suite passed. See TEST_RESULTS.md for coverage, CPU-copy runs and timings. The protected original projects, pinned oracle and independent qualification rules remain intact.

## Addressed-memory batch trial and retained baseline

A seeded preview of System.Random reduced the three CPU copies from 8,110 to 83 native calls per 8,192 evaluated frames and matched stock and the retained scalar snapshots. The longer SUBLEQ-16 check still ran slower in five of seven paired measurements. The runtime optimization was reverted. Native RAM and ROM therefore retain one C call per ordinary frame. The stock diagnostic adapter and multi-frame address-fault regression check were retained.

## Native reorder frames

The portable scalar backend now executes initial, edit-triggered and periodic reorder frames in C. The host continues supplying the same System.Random frame seed and answers stalled-child selection through the existing ranged call. Circuits with addressed memory still make one native call per frame. Managed execution remains available for ineligible circuits, audio timing and the existing signed frame rollover guard.


## Unity and complete scalar builtin coverage

The December 11 campaign captures the VisualFix baseline separately from the user's working checkout. Native ABI v7 covers all 30 entries through opcodes, wire topology, or presentation. VCC and GND are absent from the pinned stock source. See BUILTIN_COMPATIBILITY.md for coverage and HANDOFF.md for the paths and build recipe. The actual v7 Unity build verified Buzzer output, pause, resume, and mute through a diagnostic peak in the audio callback. Existing DirectIR readback is retained.

## Dirty schedule checkpoint

Portable scalar native ABI v12 adds dirty groups to fixed-order replay. Both portable and profiled DLLs passed the stock differential suite, and a directed two-seed diagnostic compared 470 snapshots including an actual fault after clean-span elision. The headless metrics now include elided schedule operations alongside evaluated gates, actual native calls and frame counts.

## Ordered replay and desktop checkpoint

The ordered NAND-pair variant passed portable and PGO standalone development checks and a fresh ordinary Unity build. Loaded early and late program states matched across the retained engine and prior native player. HANDOFF.md identifies the matching artifacts and TEST_RESULTS.md contains the measured frame, allocation and throughput evidence. Independent qualification remains separate.

ABI v13 adds a four-byte dirty owner index per logical slot and removes the pin metadata and pure flag loads from changed-target marking. The matched ordinary Unity player and exact portable/PGO diagnostic results are in HANDOFF.md and TEST_RESULTS.md. The pinned oracle, reference and managed fallback paths remain the compatibility baseline.

## ZHT93 active gameplay

The isolated original author archive and provenance are recorded in HANDOFF.md. A pinned stock Unity 2.1.6 host and a matching PE host drove active Pong from the original ROM with the same waveform. Development runs matched RGB buffers and measured default-speed and uncapped floors. A separate standalone harness verifies complete state and classifies periodic reorder latency. TEST_RESULTS.md contains results and scope.

The final ordinary ZHT93 player uses ABI v13 and passed a native gameplay smoke on its isolated copy. The ZHT93-specific optimization trials preserved stock state but did not improve the worst measured floors consistently. The established portable and profiled kernels remain selected.

## Proved periodic replay checkpoint

ABI v13 portable and PGO passed the full stock comparison suite and focused native proof checks. The Unity 6000.0.46f1 player VisualFix-PeriodicOrder passed the isolated ZHT93 play and debugger smoke. The previous player remains available. See HANDOFF.md and TEST_RESULTS.md for reproducible diagnostics, workload limits and measured floors.

## Adaptive campaign verified state

The selected player and native library remain VisualFix-PeriodicOrder and its proved periodic ABI v13 kernel. A forward-only watch proof demonstrated work removal and full-state parity, including live edits, reorder faults and activity shifts. None of its binary variants met the full floor gate. Dense probe backoff and first/repeated arrivals also stopped at performance screening. The engine checkout continues to use proved periodic replay. Profile and validation artifacts are indexed by HANDOFF.md and TEST_RESULTS.md.
