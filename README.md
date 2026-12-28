# DLS Performance Edition

A performance-focused fork of [Digital Logic Sim](https://github.com/SebLague/Digital-Logic-Sim) by Sebastian Lague.

DLS Performance Edition (DLS-PE) retains the original editor and improves simulation performance through an optimized native execution engine.

**Latest release: [v1.4 — ENDGAME](https://github.com/the9xCM/DLS-Performance-Edition/releases/tag/v1.4)**

## Design Philosophy

**Floor first. Ceiling second.**

Optimize the simulator, not the circuit.

Performance improvements must preserve stock simulation behavior, including ordered signal propagation, feedback, memory operations, clock transitions and pending events.

We evaluate optimizations across multiple workloads rather than selecting them solely for peak throughput.

A slow and stable program always beats a fast yet faulty program.

## Performance

### v1.4 — ENDGAME

**Suite-wide Bronze.** All four TTA32-SC programs sustained more than 500,000 simulation steps per second (SPS) in the active, rendered Windows player. Each cleared that mark in both extended runs.

| Workload | Native Core V6 | v1.4 ENDGAME | Change |
|---|---:|---:|---:|
| ThermalFlow, heat and airflow | 507,492 SPS | 541,930 SPS | +6.79% |
| Hydro32, fluid flow | 462,221 SPS | 505,560 SPS | +9.38% |
| Psi32, quantum wave propagation | 447,238 SPS | 509,002 SPS | +13.81% |
| DoubleSlit32, wave interference | 525,810 SPS | 572,159 SPS | +8.81% |

The geometric mean gain was **9.67%**. We ran each program twice per build for 12.6 million active steps, reversing the order for the second pair. Hydro32 had the narrowest margin at 500,294 SPS in one run. Individual intervals can fall below 500,000. No program reached sustained Silver (750,000) or Gold (1,000,000).

The lowest rolling 100 ms and one-second rates improved in **12 of 12** matched comparisons, including a separate 4.5-million-step pair per program. A standalone .NET comparison over 4.5 million steps gained 14.61% geometrically. Only active rendered runs count toward Bronze. Peak windows, idle circuits and suspended workspaces are separate measurements.

The original DLS editor, wires, project format and input model stay in place. This release includes Frontend Optimization V2, previously available in source, and three generations of the native backend.

- **V5 — Limit Break** compiled sparse schedules and guarded memory operations. The four-program rendered geometric mean improved 19.36% against the frontend checkpoint.
- **V6 — The Age of Experts** grouped eligible hierarchy connections and retained compact execution for narrower circuits. Fresh rendered comparisons against V5 gained 5.32%.
- **V8 — ENDGAME** places RAM and grouped connection operands directly in sparse instructions. The NAND loop keeps nearby pending events in a local mask and uses AVX2 to skip empty scheduling spans on eligible hardware.

Each campaign measured its own controls. The three percentages cannot be multiplied into a measured release-to-release speedup.

[Engineering notes](Endgame/ENGINEERING.md) include per-program floors, packet rates, hardware selection and compatibility checks. See the [changelog](CHANGELOG.md) and [release notes](Endgame/RELEASE_NOTES.md).

### v1.3 — Frontend Optimization V2 (included in v1.4)

The editor now resolves visible pin addresses when the layout changes. Every visual refresh still reads the current signals and colours. The simulation thread also reuses the timestamps it already takes for pacing, and the live memory queue uses the bridge lock already held by both threads. The two native evaluators are unchanged.

We measured the same number of ticks on the same circuit state in each host. The processor programs ran on TTA32-SC. ZHT93 ran Pong with timed paddle inputs. The Unity results below come from rendered benchmark players with the same input driver in both versions.

| Workload | v1.2.0 rendered | v1.3 rendered | Change | Matched headless | Retained |
|---|---:|---:|---:|---:|---:|
| ThermalFlow heat transfer | 359,435 TPS | 418,153 TPS | +16.3% | 528,372 TPS | 79.14% |
| Hydro32 airfoil simulation | 328,778 TPS | 363,695 TPS | +10.6% | 482,141 TPS | 75.43% |
| ZHT93 Pong | 181,348 TPS | 189,468 TPS | +4.5% | 309,604 TPS | 61.20% |

ThermalFlow retired 22,286 packets per second, up from 19,156. It crossed 400,000 active Unity TPS in both runs. Its lowest one-second interval was 386,230 TPS. Hydro32 improved from 18,265 to 20,205 packets per second. Short intervals on memory circuits still vary substantially. See the [measurements](FrontendV2/RESULTS.md), [floor analysis](FrontendV2/FLOORS.md), [profiling notes](FrontendV2/PROFILING.md) and [qualification](FrontendV2/QUALIFICATION.md).

The v1.2.0 figures below used different time windows. We kept them for reference. Use the two rendered columns above to compare the frontend changes.

### v1.2.0 — Performance Renaissance

ThermalFlow and Hydro32 run on TTA32-SC, a 32-bit processor built inside DLS. ThermalFlow simulates heat transfer. Hydro32 computes fluid flow around an airfoil and draws the result on a simulated RGB display.

| Workload | v1.1.0 | v1.2.0 | Improvement |
|---|---:|---:|---:|
| ThermalFlow, active Unity | 291,974 TPS | 372,589 TPS | +27.6% |
| Hydro32, active Unity | 264,771 TPS | 338,655 TPS | +27.9% |
| ThermalFlow, headless | 448,334 TPS | 536,805 TPS | +19.7% |
| Memory programming | 842 words/s | 1,065 words/s | +26.4% |
| Scalar processor transports | 17,706/s | 21,515/s | +21.5% |
| Parallel processor transports | 25,749/s | 30,375/s | +18.0% |

We ran the rendered comparisons on Windows x64 with a Ryzen 5 5600 and RTX 3060 at 1280 × 720, with VSync off. Separate benchmark builds supplied the same keyboard sequence to each version. Each version ran twice, with the order reversed for the second pair. The active measurement lasted 18 seconds for ThermalFlow and 44 seconds for Hydro32.

The processor also completed more work. ThermalFlow went from 15,585 to 19,895 retired packets per second and Hydro32 from 14,710 to 18,815. At v1.2.0 the 400,000 active Unity TPS milestone remained unreached.

In the longer MEM-256 test, the first percentile was 401,020 TPS against 378,334 and 398,556 TPS in two runs of the same control build. Isolated low intervals remain unexplained.

| Lowest one-second interval | v1.1.0 | v1.2.0 |
|---|---:|---:|
| ThermalFlow, active Unity | 274,614 TPS | 350,794 TPS |
| Hydro32, active Unity | 248,875 TPS | 306,198 TPS |

Hydro32's lowest 100 ms interval improved from 228,982 to 247,621 TPS across the final paired runs. Short intervals still vary considerably.

See the [full benchmark report](Renaissance/RESULTS.md), [performance floor investigation](Renaissance/FLOORS.md) and [release notes](Renaissance/RELEASE_NOTES.md).

### Historical Performance Milestones

The following measurements predate the v1.1.0 stabilization. They use different controls from the v1.2.0 comparisons above.

| Execution condition | Recorded throughput |
|---|---:|
| Active computation in Unity | 326,032 TPS |
| Active headless computation | 437,387 TPS |
| Idle memory-heavy circuit | 1,083,182 TPS |
| Active ZHT93 Pong computer | 283,121 TPS |

TPS denotes simulation ticks per second, also referred to as simulation steps per second (SPS). It does not represent the clock frequency or instruction throughput of a simulated processor.

Headless, active and idle results are reported separately because their execution costs differ.

### Historical Hierarchical Execution Results

That campaign focused on hierarchical circuit execution and reducing redundant evaluation in memory-heavy circuits.

We ran these benchmarks using digital computers built entirely inside DLS, including processors running computational workloads and circuits containing large memory banks.

| Workload | Previous Build | Optimized Build | Improvement |
|---|---:|---:|---:|
| Active computation (Unity) | 149,582 TPS | 326,032 TPS | +118.0% |
| Active computation (Headless) | 174,879 TPS | 437,387 TPS | +150.1% |
| Idle memory-heavy circuit | 246,750 TPS | 1,083,182 TPS | +339.0% |
| Memory programming | 227 words/s | 814 words/s | +258.6% |
| Scalar processor transports | 8,650/s | 18,237/s | +110.8% |
| Parallel processor transports | 13,267/s | 26,227/s | +97.7% |
| ZHT93 active | 272,050 TPS | 283,121 TPS | +4.1% |

The control is the preceding qualified DLS-PE build, not vanilla DLS or the original public v1.0.0 release.

### Relative Performance

Previous build = 1.00x.

```text
Active computation (Unity)
Before  █████                     1.00x
After   ███████████               2.18x

Active computation (Headless)
Before  █████                     1.00x
After   ████████████▌             2.50x

Idle memory-heavy circuit
Before  █████                     1.00x
After   ██████████████████████    4.39x

Memory programming
Before  █████                     1.00x
After   ██████████████████        3.59x

Scalar processor transports
Before  █████                     1.00x
After   ██████████▌               2.11x

Parallel processor transports
Before  █████                     1.00x
After   ██████████                1.98x

ZHT93 active
Before  █████                     1.00x
After   █████▏                    1.04x
```

Memory-heavy circuits benefited the most from these changes. ZHT93 saw a smaller improvement, as the preceding backend was already handling much of its execution efficiently.

### Final v1.1.0 Stabilization

The preceding results were recorded before the signed 32-bit counter fix.

We ran another set of matched benchmarks after fixing the counter issue to measure its impact on ordinary simulation performance.

| Workload | Median Throughput Change |
|---|---:|
| Active computational fluid simulation | -1.90% |
| Active computational thermal simulation | +1.08% |
| Idle memory-heavy circuit | -2.92% |
| ZHT93 headless | +0.72% |

```text
                         Slower │ Faster
                                │
Fluid simulation            ████│        -1.90%
Thermal simulation              │██      +1.08%
Idle memory-heavy circuit ██████│        -2.92%
ZHT93 headless                  │█▌      +0.72%
                                │
                               0%
```

Some of these differences may come from normal benchmark variability. A small regression remains possible.

The counter fix has largely preserved the preceding optimization gains. The subsequent v1.2.0 comparison used fresh v1.1.0 measurements.

The earlier performance records should not be interpreted as exact final v1.1.0 measurements. A complete matched comparison between the original public v1.0.0 release and v1.1.0 has not yet been published.

## Performance Evolution

DLS-PE has gone through several generations of simulation backend development.

```text
Original simulation engine
          |
          v
Native scalar execution
          |
          v
Readiness and metadata optimization
          |
          v
Dirty-aware schedule traversal
          |
          v
Adaptive execution
          |
          v
Periodic native replay
          |
          v
Schedule compression
          |
          v
Native core consolidation
          |
          v
Feedback-ring optimization
          |
          v
Native replay kernel optimization
          |
          v
Hierarchical activity-aware execution
          |
          v
Signed-frame rollover stabilization
          |
          v
Layout-based evaluator selection
```

Early development focused on reducing the cost of individual simulation operations. Later campaigns increasingly focused on reducing the number of operations the simulator needed to execute.

Schedule compression and hierarchical activity tracking have been particularly effective in circuits containing large numbers of repeated or inactive components.

### Historical Native Replay Benchmarks

Checkpoint: [`9137051`](https://github.com/the9xCM/DLS-Performance-Edition/commit/913705136ff9a66b2d57af1af73813fc4c67917a).

Measured on an AMD Ryzen 5 5600 (Zen 3, 6 cores / 12 threads), Windows x64, using Release builds. Unity measurements use the Windows player built with Unity 6000.0.46f1.

| Workload | Environment | Control Median TPS | Final Median TPS | Paired 100 ms Floor Change |
|---|---|---:|---:|---:|
| [ZHT93](https://itch.io/t/4920753/pong-8-bit-computer#post-13006409), active | Unity | 181,652 | 192,292 | +1.98% |
| [ZHT93](https://itch.io/t/4920753/pong-8-bit-computer#post-13006409), stopped | Unity | 679,261 | 757,801 | +11.92% |
| PrimeSieve768 | Unity | 164,298 | 171,228 | -1.31% |
| Factorial69 | Unity | 162,072 | 165,685 | +6.57% |
| MEM-256 | Headless | 284,670 | 396,431 | +39.18% |

These are historical measurements from the native replay optimization campaign.

See [TEST_RESULTS.md](TEST_RESULTS.md) for methodology, control comparisons, verification results and rejected experiments.

## Simulation Architecture

The original DLS frontend remains intact. Most performance work takes place in the simulation backend.

### Evaluator Selection

The [v1.4 keyed evaluator](Endgame/ENGINEERING.md) selects compact or regional execution at the session boundary. The tuned regional path targets eligible Zen 3 processors.

The simulator keeps the v1.1.0 native evaluator for general use. When compiling an eligible circuit with keyboard components and an ordered worklist, it can select a separate optimized evaluator. Each key still samples live input in circuit order. If the value is unchanged and no other writer can affect its destinations, the simulator can avoid sending the same signal again.

An earlier implementation applied the changes to every circuit. Sustained performance on the MEM-256 memory circuit fell by about 19%, so we rejected it. The final build uses the original evaluator for MEM-256.

[Engineering notes](Renaissance/ENGINEERING.md) cover the scheduling rules and fallback paths.

### Silent Empty-Workspace Suspension

An empty workspace now suspends simulation ticks without displaying the pause banner. Adding the first component resumes simulation unless you paused it manually. Removing the last component suspends it again.

The clean Windows player rendered 21,226 frames in seven seconds on an empty workspace and executed zero simulation ticks. Process CPU usage fell from 3.13 to 2.01 core equivalents with rendering uncapped.

### Native Execution

The backend moves eligible simulation work into an optimized native execution engine.

- Indexed intermediate representation.
- Compiled execution schedules.
- Ordered signal arrivals.
- Native simulation dispatch.
- Native ownership of schedule readiness and pending arrivals.
- Branchless ordered-arrival processing.
- Specialized feedback handling.

Moving simulation work into native code reduces execution overhead and provides greater control over memory layout, scheduling and low-level optimization.

### Activity-Aware Scheduling

Large digital circuits often contain components that remain inactive for extended periods.

Repeatedly traversing those components consumes CPU time even when their inputs and outputs have not changed.

DLS-PE uses dirty-aware scheduling, schedule compression and adaptive execution paths to reduce this overhead while accounting for pending events and internal state changes.

### Native Replay

Eligible simulation intervals can execute through native replay paths.

This reduces repeated dispatch and scheduling costs while preserving the execution ordering needed by feedback loops, clocked circuits and other stateful components.

Managed and stock reference paths remain available for differential verification.

### Hierarchical Activity-Aware Execution

Profiling showed that the backend was re-checking hundreds of nested memory blocks even when their inputs hadn't changed.

In one test circuit, the scheduler was repeatedly visiting 255 RAM components and 62 ROM components during otherwise inactive periods.

Most of that work was redundant.

The backend now tracks activity within eligible nested memory components and evaluates them when necessary.

Input changes, internal state dependencies, clock transitions and directly editable memory are still handled according to vanilla DLS simulation rules.

This optimization is general-purpose. It does not depend on recognizing specific user-created RAM chips, processors or programs by name.

Additional improvements include linear-time editable exclusion planning and more efficient handling of inactive primitive signal paths.

## Beyond 2³¹

During extended simulation testing, performance suddenly dropped to approximately 1,500 TPS.

Rendering continued normally. Native simulation execution had stopped progressing.

The original session log showed that native execution stopped at exactly `2,147,483,647` simulation steps, the maximum value of a signed 32-bit integer.

We reproduced the issue in a Windows Unity build and confirmed that the defect also existed in earlier DLS-PE versions.

As the simulator became faster, reaching the counter limit became much more practical.

| Sustained Throughput | Time to Reach the Counter Limit |
|---:|---:|
| 4,000 TPS | 6.21 days |
| 60,000 TPS | 9.94 hours |
| 150,000 TPS | 3.98 hours |
| 300,000 TPS | 1.99 hours |
| 500,000 TPS | 1.19 hours |
| 1,000,000 TPS | 35.79 minutes |

### The Fix

Simply changing the counter to a larger integer could interfere with the original simulator's frame-dependent behavior.

The backend now handles the signed frame transition while preserving the expected clock behavior and execution ordering.

The changes cover native frame handling, ordered native replay and affected transient execution paths.

There are no periodic simulator resets or watchdog workarounds.

### Post-Rollover Performance

```text
Previous implementation
▏                            1,370 TPS

Corrected implementation
█████████████████████████  220,745 TPS
```

| Metric | Result |
|---|---:|
| Previous post-rollover throughput | 1,370 TPS |
| Corrected post-rollover throughput | 220,745 TPS |
| Relative improvement | 161.1x |
| Corrected 180-second active median | 277,294 TPS |
| Lowest sustained interval during that run | 186,383 TPS |

We ran these tests using a computational fluid simulation on a 32-bit processor built entirely within DLS.

Stabilized source checkpoint: [`4d42a63`](https://github.com/the9xCM/DLS-Performance-Edition/commit/4d42a636f6d5b7660faa33cc3e052f2cd94b017c).

## Correctness and Compatibility

Performance changes are tested against stock simulation behavior and previously qualified implementations.

The native replay campaign passed the following tests:

| Test | Result |
|---|---:|
| Synthetic full-state snapshots per backend | 14,008 |
| MainTest full-state snapshots per backend | 650 |
| Feedback and mixed-activity snapshots | 11,610 |
| Feedback and mixed-activity cases | 54 |
| Execution-mode transition comparisons | 4,274 |

Additional checks covered:

- Live circuit editing.
- Fault recovery.
- Pending signal arrivals.
- PRNG and keyboard state.
- Exact RGB display buffer comparisons.
- Programmed final-state comparisons.
- Ordinary player rendering.
- Pause, single-step and resume behavior.
- Clean shutdown.

### Signed-Frame Regression Testing

The v1.1.0 stabilization campaign added further testing around the signed 32-bit simulation frame boundary.

| Qualification Test | Result |
|---|---:|
| Per-step rollover comparisons | 22,680 passed |
| Additional batch comparisons | 720 passed |
| Memory-bank readbacks | 8,192 passed |
| Full-depth Windows rollover test | Passed |
| Final-state equivalence | Byte-identical |
| Emergency diagnostic markers in consumer binaries | Zero |

The full-depth Windows test completed all 2,147,483,647 measured simulation steps natively. Its final state matched both previous implementations byte for byte.

The diagnostic and consumer builds are separate. Additional instrumentation used to investigate the slowdown was excluded from the production release.

These results establish equivalence for the tested cases. They are not a formal proof of correctness for every possible circuit.

### v1.2.0 Desktop Rollover Tests

The natural Hydro32 endurance test was interrupted. We replaced it with accelerated desktop rollover qualification using the ZHT93 Pong computer.

Four rendered Windows runs crossed the signed 32-bit frame boundary. The diagnostic builds initialized both counters before compilation at two clock-aligned starting points. Both evaluator pairs matched at 14 checkpoints each, including the ticks immediately before, at and after rollover. The display and paddle controls continued to respond. The slowest measured 32,768-step block ran at 131,465 SPS. The historical slowdown to roughly 1,500 SPS did not recur.

The clean player excludes the campaign's input driver, counter initialization and diagnostic traces.

## Downloads

### Windows x64

Download the latest release:

**[DLS Performance Edition v1.4 — ENDGAME](https://github.com/the9xCM/DLS-Performance-Edition/releases/tag/v1.4)**

1. Download `Windows.zip` from the release assets.
2. Extract the archive into a directory of your choice.
3. Run `DigitalLogicSimulator.exe`.

Keep the extracted application files together.

Previous versions are available on the [GitHub Releases](https://github.com/the9xCM/DLS-Performance-Edition/releases) page.

The original Digital Logic Sim builds are available on [itch.io](https://sebastian.itch.io/digital-logic-sim).

## Building and Testing

### Requirements

- .NET 10 SDK.
- .NET Standard 2.1 targeting pack.
- MinGW64 GCC 16.1.0 with objcopy and Python 3 for the native Windows x64 build.
- Unity 6000.0.46f1 for the Unity project.

### Build

From the repository root in PowerShell, build the native library and standalone solution:

```powershell
.\scripts\build_native.ps1; if ($LASTEXITCODE -eq 0) { dotnet build .\src\DlsPerformanceEdition.sln -c Release }
```

For the exact release plugin and Unity deployment steps, see [Rebuilding the Windows plugin](Endgame/ENGINEERING.md#rebuilding-the-windows-plugin).

### Native Test Suite

Run the native-required test suite:

```powershell
dotnet run --project .\src\Dls.Tests -c Release --no-build -- --require-native
```

### Headless CLI

Display the headless CLI options:

```powershell
dotnet run --project .\src\Dls.Headless -c Release --no-build -- --help
```

Verify the intermediate representation against stock:

```powershell
dotnet run --project .\src\Dls.Headless -c Release --no-build -- verify-ir .\TestData\Projects\MainTest ALU-8 205 21
```

Run a native comparison benchmark:

```powershell
dotnet run --project .\src\Dls.Headless -c Release --no-build -- benchmark .\TestData\Projects\MainTest MEM-256 6000 21 switching compare-native
```

The headless CLI reads projects without saving changes.

Switching inputs use seeded changes every 64 frames. The `dense` mode switches every frame.

The native build script supports `-Zen3` for a CPU-guarded target variant. The default scalar build remains available for other Windows x64 CPUs.

Set `DLS_IR_CACHE_DIRECTORY` to a disposable directory to measure persistent native routing artifacts. The default uses in-memory compilation.

## Known Limitations

- Zhatt’s Pong on ZHT93 averaged 191,314 SPS on V6 and 189,943 on ENDGAME (−0.72%) in the longer crossover. Its worst second fell from 163,745 to 158,832 SPS. The two blocks changed direction and the cause remains inconclusive.
- Average Unity frame rate across the extended primary runs fell from 476.4 to 472.0 FPS (−0.92%). RAM-sync timings remain variable.
- The historical forced-worklist diagnostic still reports four batches where automatic mode reports six. Both versions agreed on the resulting state. The forced assertion remains open.
- Accelerated signed-counter crossings passed. The earlier natural Hydro32 run stopped at roughly 1.94 billion ticks. Uninterrupted multi-hour rollover remains unverified.

- Performance varies with circuit topology, activity and host hardware. Not every optimization improves every timing metric.
- The signed-frame correction may introduce a small ordinary-throughput regression in some workloads.
- A natural, uninterrupted multi-hour rollover using an active computational workload through the completely unmodified consumer frontend remains unverified. The full-depth Windows test and targeted rollover comparisons have passed.
- PrimeSieve768's historical native replay paired 100 ms floor declined by 1.31%, despite improved throughput, fifth percentile and absolute minimum.
- Isolated feedback-ring timing troughs have been observed. A substantial standalone timing difference was reproduced with identical DLLs and attributed to host location, but its low-level cause remains unresolved.
- The reported native player qualification covers Windows x64. Other platforms are not covered by these results.

## Development Roadmap

### Memory Access and Scheduling

We will investigate how much execution time the host CPU spends accessing simulation state, traversing scheduling metadata and checking component dependencies.

Depending on the profiling results, improvements to cache locality, data layout and hierarchical activity tracking may reduce the cost of each simulation step.

### Parallel and Vectorized Execution

Independent circuit operations may provide opportunities for SIMD and multicore execution.

The first step is measuring how much independent work exists within real circuits and whether it is large enough to justify the additional scheduling and synchronization costs.

Efficient single-threaded execution will remain important for smaller circuits and heavily dependent logic.

## Development Documentation

- [ENGINEERING_STATE.md](ENGINEERING_STATE.md) — implementation history and engineering state.
- [TEST_RESULTS.md](TEST_RESULTS.md) — verification, benchmarks and experiment results.
- [TASK_QUEUE.md](TASK_QUEUE.md) — development tasks.
- [AGENTS.md](AGENTS.md) — engineering and qualification requirements.

## Feedback and Contributions

Bug reports, benchmark results, technical suggestions and contributions are welcome.

- [GitHub Issues](https://github.com/the9xCM/DLS-Performance-Edition/issues)
- [GitHub Discussions](https://github.com/the9xCM/DLS-Performance-Edition/discussions)

When reporting a performance issue or simulation discrepancy, include the affected project, reproduction steps, hardware and DLS-PE version where possible.

If reporting a benchmark, specify whether the circuit was actively computing, stopped or running headlessly.

## Credits

- Sebastian Lague — original Digital Logic Sim and the [Exploring How Computers Work](https://www.youtube.com/playlist?list=PLFt_AvWsXl0dPhqVsKt1Ni_46ARyiCGSq) series.
- NTCommander (the9xCM) — DLS-PE maintainer, engineering direction, optimization strategy and real-world testing.
- OpenAI Codex — AI-assisted implementation, profiling, optimization, regression testing and documentation.

DLS-PE is developed through a human-directed, AI-assisted engineering process. Changes are evaluated against correctness and performance requirements before qualification.

## License

MIT. See [LICENSE](LICENSE).
