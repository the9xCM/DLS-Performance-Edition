# DLS Performance Edition

A performance-focused fork of [Digital Logic Sim](https://github.com/SebLague/Digital-Logic-Sim) by Sebastian Lague. DLS Performance Edition (DLS-PE) retains the original editor and targets faster, more consistent simulation through an optimized native execution engine.

## Design philosophy

**Floor first. Ceiling second.**

Optimize the simulator, not the circuit. Performance improvements must preserve stock simulation behavior, including ordered signal propagation, feedback, memory operations and pending events. Candidates are evaluated across multiple workloads rather than selected solely for peak throughput.

## Performance

Final native replay optimization checkpoint: [`9137051`](https://github.com/the9xCM/DLS-Performance-Edition/commit/913705136ff9a66b2d57af1af73813fc4c67917a).

Measured on an AMD Ryzen 5 5600 (Zen 3, 6 cores / 12 threads), Windows x64, using Release builds. Unity measurements use the Windows player built with Unity 6000.0.46f1. The control is the preceding qualified DLS-PE checkpoint, not stock DLS.

| Workload | Environment | Control median TPS | Final median TPS | Paired 100 ms floor change |
| --- | --- | ---: | ---: | ---: |
| [ZHT93](https://itch.io/t/4920753/pong-8-bit-computer#post-13006409), active | Unity | 181,652 | 192,292 | +1.98% |
| [ZHT93](https://itch.io/t/4920753/pong-8-bit-computer#post-13006409), stopped | Unity | 679,261 | 757,801 | +11.92% |
| PrimeSieve768 | Unity | 164,298 | 171,228 | -1.31% |
| Factorial69 | Unity | 162,072 | 165,685 | +6.57% |
| MEM-256 | Headless | 284,670 | 396,431 | +39.18% |

TPS denotes simulation ticks per second, not processor instructions per second. Stopped-clock and headless results are reported separately from active Unity workloads. Performance depends on circuit topology, activity and host hardware.

See [TEST_RESULTS.md](TEST_RESULTS.md) for methodology, full results, control comparisons and rejected experiments.

## Simulation architecture

- Indexed intermediate representation with ordered signal arrivals and compiled schedules.
- Native replay of ordinary simulation intervals.
- Activity-aware schedule compression and adaptive execution paths.
- Native ownership of simulation dispatch, schedule readiness and pending arrivals.
- Specialized feedback handling and branchless ordered-arrival processing.
- Managed and stock reference paths for differential verification.

The optimization work is organized around periodic replay, schedule compression, native core consolidation, feedback-ring floor stabilization and native replay kernel optimization.

## Correctness and compatibility

The final native package passed the stock differential suite and Windows player qualification, including:

- 14,008 synthetic and 650 MainTest full-state snapshots per backend.
- 11,610 feedback and mixed-activity snapshots across 54 cases.
- 4,274 execution-mode transition comparisons.
- Live editing, fault recovery, pending arrivals, PRNG and keyboard state checks.
- Exact RGB buffer comparisons and programmed final-state comparisons.
- Ordinary player rendering, pause, single-step, resume and clean shutdown.

These results establish equivalence for the tested cases, not a formal proof for every possible circuit.

## Downloads

See [GitHub Releases](https://github.com/the9xCM/DLS-Performance-Edition/releases) for published builds, when available. The original Digital Logic Sim builds are available on [itch.io](https://sebastian.itch.io/digital-logic-sim).

## Building and testing

The standalone solution requires the .NET 10 SDK and .NET Standard 2.1 targeting pack. The native Windows x64 build uses MinGW64 GCC. The Unity project uses Unity 6000.0.46f1.

From the repository root in PowerShell, build the native library and standalone solution:

```powershell
.\scripts\build_native.ps1; if ($LASTEXITCODE -eq 0) { dotnet build .\src\DlsPerformanceEdition.sln -c Release }
```

Run the native-required test suite:

```powershell
dotnet run --project .\src\Dls.Tests -c Release --no-build -- --require-native
```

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

The headless CLI reads projects without saving changes. Switching inputs use seeded changes every 64 frames; `dense` switches every frame. The native build script supports `-Zen3` for a CPU-guarded target variant. The default scalar build remains available for other Windows x64 CPUs. Set `DLS_IR_CACHE_DIRECTORY` to a disposable directory to measure persistent native routing artifacts; the default uses in-memory compilation.

## Known limitations

- Performance varies with workload; not every optimization improves every timing metric.
- PrimeSieve768's final paired 100 ms floor declined by 1.31%, despite improved throughput, fifth percentile and absolute minimum.
- Isolated feedback-ring timing troughs remain. A substantial standalone timing difference was reproduced with identical DLLs and attributed to host location, but its low-level cause remains unresolved.
- The reported native player qualification is for Windows x64. Other platforms are not covered by these results.

## Development documentation

- [ENGINEERING_STATE.md](ENGINEERING_STATE.md) — implementation history and engineering state.
- [TEST_RESULTS.md](TEST_RESULTS.md) — verification, benchmarks and experiment results.
- [TASK_QUEUE.md](TASK_QUEUE.md) — development tasks.
- [AGENTS.md](AGENTS.md) — engineering and qualification requirements.

Bug reports should include the affected project, reproduction steps, hardware and build version where possible.

## Credits

- Sebastian Lague — original Digital Logic Sim and the [Exploring How Computers Work](https://www.youtube.com/playlist?list=PLFt_AvWsXl0dPhqVsKt1Ni_46ARyiCGSq) series.
- NTCommander (the9xCM) — DLS-PE maintainer, engineering direction, optimization strategy and real-world testing.
- OpenAI Codex — AI-assisted implementation, profiling, optimization, regression testing and documentation.

DLS-PE is developed through a human-directed, AI-assisted engineering process. Changes are evaluated against correctness and performance requirements before qualification.

## License

MIT. See [LICENSE](LICENSE).
