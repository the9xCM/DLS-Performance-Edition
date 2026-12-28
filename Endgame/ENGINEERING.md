# Native Core V8 — ENDGAME

## Scheduling and fallback

The original DLS editor, wires, project format and input model stay in place. This release includes Frontend Optimization V2, previously available in source, and three generations of the native backend.

- **V5 — Limit Break** compiled sparse schedules and guarded memory operations. The four-program rendered geometric mean improved 19.36% against the frontend checkpoint.
- **V6 — The Age of Experts** grouped eligible hierarchy connections and retained compact execution for narrower circuits. Fresh rendered comparisons against V5 gained 5.32%.
- **V8 — ENDGAME** places RAM and grouped connection operands directly in sparse instructions. The NAND loop keeps nearby pending events in a local mask and uses AVX2 to skip empty scheduling spans on eligible hardware.

Each campaign measured its own controls. The three percentages cannot be multiplied into a measured release-to-release speedup.

The native session requires a keyboard operation before it selects the keyed plugin. The router uses the ratio of edges to compound instances to choose the compact or regional evaluator. At 64 edges per compound or above, it can use regional execution. The tuned tier also checks the CPU and ABI contracts. The original compact and portable regional implementations remain available.

A sparse instruction uses four 32-bit fields. When there is space in the existing watch allocation, the compiler places RAM and grouped connection operands next to the operation. The original schedule remains available for initialization, insufficient capacity, dense execution and exceptional cases. A complete arming pass establishes which deliveries can be grouped.

Across the four applications, 82.2–82.6% of NAND notifications stayed within the current 64-position schedule word. The evaluator updates that word locally while walking NANDs in order. Later positions can still run in the current tick. Earlier positions remain pending for the next one. The loop publishes the complete mask before returning to general dispatch. The AVX2 scan skips empty spans while preserving mandatory operations. It does not skip simulation ticks.

## Measurements

The four programs run on the same processor built inside DLS. We used a Ryzen 5 5600, RTX 3060, Windows x64, Direct3D 11, 1280 × 720 and VSync off. Metered Unity players used the original program and data images, seed 21, a nine-step clock half-period, 54 steps per keyboard press and release, and 360,000 warm-up steps.

All four programs matched V6 at checkpoints through 25.2 million active steps, including state, memory, logical display pixels and presentation events. Separate stock comparisons covered synthetic circuits, projects and Pong. The consumer package was checked independently for startup, active simulation and silent empty-workspace suspension.

Each pair below reads V6 / ENDGAME. Mean SPS averages two 12.6-million-step runs. Median, first percentile and peak use nonoverlapping windows. The two minimum columns use rolling windows ending at the next meter sample after the specified duration. Packet rates count retired processor packets.

| Application | Mean | Gain | Median | p1 | 100 ms low | 1 s low | Peak | Packets/s | FPS | Worst p99 ms |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| ThermalFlow | 507,492 / 541,930 | +6.79% | 509,410 / 544,359 | 447,214 / 471,727 | 436,882 / 463,372 | 461,657 / 479,492 | 574,042 / 625,648 | 27,062 / 28,899 | 482 / 472 | 2.718 / 2.752 |
| Hydro32 | 462,221 / 505,560 | +9.38% | 475,545 / 516,583 | 381,265 / 452,154 | 354,753 / 429,733 | 384,411 / 460,292 | 512,251 / 562,051 | 25,679 / 28,086 | 463 / 472 | 2.829 / 2.747 |
| Psi32 | 447,238 / 509,002 | +13.81% | 452,967 / 507,858 | 362,152 / 407,148 | 299,196 / 376,807 | 367,953 / 415,813 | 551,434 / 601,194 | 20,554 / 23,393 | 487 / 470 | 2.860 / 2.843 |
| DoubleSlit32 | 525,810 / 572,159 | +8.81% | 534,798 / 570,531 | 470,882 / 515,929 | 454,308 / 470,568 | 479,260 / 525,197 | 581,856 / 640,411 | 29,212 / 31,786 | 473 / 475 | 2.831 / 2.716 |

**Suite-wide Bronze.** All four TTA32-SC programs sustained more than 500,000 simulation steps per second (SPS) in the active, rendered Windows player. Each cleared that mark in both extended runs.

| Workload | Native Core V6 | v1.4 ENDGAME | Change |
|---|---:|---:|---:|
| ThermalFlow, heat and airflow | 507,492 SPS | 541,930 SPS | +6.79% |
| Hydro32, fluid flow | 462,221 SPS | 505,560 SPS | +9.38% |
| Psi32, quantum wave propagation | 447,238 SPS | 509,002 SPS | +13.81% |
| DoubleSlit32, wave interference | 525,810 SPS | 572,159 SPS | +8.81% |

The geometric mean gain was **9.67%**. We ran each program twice per build for 12.6 million active steps, reversing the order for the second pair. Hydro32 had the narrowest margin at 500,294 SPS in one run. Individual intervals can fall below 500,000. No program reached sustained Silver (750,000) or Gold (1,000,000).

The lowest rolling 100 ms and one-second rates improved in **12 of 12** matched comparisons, including a separate 4.5-million-step pair per program. A standalone .NET comparison over 4.5 million steps gained 14.61% geometrically. Only active rendered runs count toward Bronze. Peak windows, idle circuits and suspended workspaces are separate measurements.

## Limitations

- Zhatt’s Pong on ZHT93 averaged 191,314 SPS on V6 and 189,943 on ENDGAME (−0.72%) in the longer crossover. Its worst second fell from 163,745 to 158,832 SPS. The two blocks changed direction and the cause remains inconclusive.
- Average Unity frame rate across the extended primary runs fell from 476.4 to 472.0 FPS (−0.92%). RAM-sync timings remain variable.
- The historical forced-worklist diagnostic still reports four batches where automatic mode reports six. Both versions agreed on the resulting state. The forced assertion remains open.
- Accelerated signed-counter crossings passed. The earlier natural Hydro32 run stopped at roughly 1.94 billion ticks. Uninterrupted multi-hour rollover remains unverified.

The compact path handled Pong. RAM-sync did not call the keyed plugin. The slowest block in the accelerated desktop crossings measured 153,458 SPS. Two Pong launches, Hydro32 and ThermalFlow each matched 14 V6 boundary records. Portable fallback was forced in a separate test on the same CPU.

## Rebuilding the Windows plugin

Use Windows x64 with MinGW-w64 GCC 16.1.0, the matching objcopy and Python 3. Run from a fresh checkout with a new output directory.

```powershell
python Endgame/build.py fused8 build/release-keyed
Get-FileHash build/release-keyed/dls_sim_keyed.dll
```

The build uses three GCC training profiles in Profiles.zip, verifies the shared ABI and checks the final DLL against `674101aa218438131f35ffe01aa699f6b419359bad4d1dbc647110eef11b64d8`. These profiles are compile-time inputs. The player does not collect profiles.

For a Unity build, copy the four `dls_sim_*.dll` files from the verified Windows archive under `DigitalLogicSimulator_Data/Plugins/x86_64` into `Assets/Plugins/x86_64`. Replace the keyed file with the verified rebuild. Open the project in Unity 6000.0.46f1 and build Windows x64. The standard, prior and dense libraries are inherited unchanged. The standalone development build of the standard evaluator is not a byte reproduction of those three files.

The public ZIP uses the qualified Windows player. For privacy, 42 managed assemblies retain only the PDB filename in their CodeView records. The packaging check compared all 94 files and verified byte equality everywhere outside those path fields. All native DLLs, executable code and resources are unchanged. The archive checksum therefore differs from the internal checkpoint.

Windows.zip SHA-256 is `799d668f1d248019c59f8d317605b24ebc23c6e5f6adc5cade43ef7291695737`.
