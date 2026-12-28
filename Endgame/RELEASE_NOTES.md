## Windows x64

Extract `Windows.zip` into a new folder and run `DigitalLogicSimulator.exe`. Keep the entire directory together. To verify the download, compare `(Get-FileHash .\Windows.zip -Algorithm SHA256).Hash` in PowerShell with `Windows.zip.sha256`.

The tuned wide evaluator requires a supported Zen 3 CPU with AVX2, BMI, BMI2 and POPCNT. Other CPUs retain the portable paths. The reported gains were measured on the Ryzen 5 5600. The previous [v1.2.0 Windows release](https://github.com/the9xCM/DLS-Performance-Edition/releases/tag/v1.2.0) remains available.

## Active Unity performance

**Suite-wide Bronze.** All four TTA32-SC programs sustained more than 500,000 simulation steps per second (SPS) in the active, rendered Windows player. Each cleared that mark in both extended runs.

| Workload | Native Core V6 | v1.4 ENDGAME | Change |
|---|---:|---:|---:|
| ThermalFlow, heat and airflow | 507,492 SPS | 541,930 SPS | +6.79% |
| Hydro32, fluid flow | 462,221 SPS | 505,560 SPS | +9.38% |
| Psi32, quantum wave propagation | 447,238 SPS | 509,002 SPS | +13.81% |
| DoubleSlit32, wave interference | 525,810 SPS | 572,159 SPS | +8.81% |

The geometric mean gain was **9.67%**. We ran each program twice per build for 12.6 million active steps, reversing the order for the second pair. Hydro32 had the narrowest margin at 500,294 SPS in one run. Individual intervals can fall below 500,000. No program reached sustained Silver (750,000) or Gold (1,000,000).

The lowest rolling 100 ms and one-second rates improved in **12 of 12** matched comparisons, including a separate 4.5-million-step pair per program. A standalone .NET comparison over 4.5 million steps gained 14.61% geometrically. Only active rendered runs count toward Bronze. Peak windows, idle circuits and suspended workspaces are separate measurements.

## Changes since the last public build

The original DLS editor, wires, project format and input model stay in place. This release includes Frontend Optimization V2, previously available in source, and three generations of the native backend.

- **V5 — Limit Break** compiled sparse schedules and guarded memory operations. The four-program rendered geometric mean improved 19.36% against the frontend checkpoint.
- **V6 — The Age of Experts** grouped eligible hierarchy connections and retained compact execution for narrower circuits. Fresh rendered comparisons against V5 gained 5.32%.
- **V8 — ENDGAME** places RAM and grouped connection operands directly in sparse instructions. The NAND loop keeps nearby pending events in a local mask and uses AVX2 to skip empty scheduling spans on eligible hardware.

Each campaign measured its own controls. The three percentages cannot be multiplied into a measured release-to-release speedup.

## Qualification

The four programs run on the same processor built inside DLS. We used a Ryzen 5 5600, RTX 3060, Windows x64, Direct3D 11, 1280 × 720 and VSync off. Metered Unity players used the original program and data images, seed 21, a nine-step clock half-period, 54 steps per keyboard press and release, and 360,000 warm-up steps.

All four programs matched V6 at checkpoints through 25.2 million active steps, including state, memory, logical display pixels and presentation events. Separate stock comparisons covered synthetic circuits, projects and Pong. The consumer package was checked independently for startup, active simulation and silent empty-workspace suspension.

The public ZIP uses the qualified Windows player. For privacy, 42 managed assemblies retain only the PDB filename in their CodeView records. The packaging check compared all 94 files and verified byte equality everywhere outside those path fields. All native DLLs, executable code and resources are unchanged. The archive checksum therefore differs from the internal checkpoint.

## Known limitations

- Zhatt’s Pong on ZHT93 averaged 191,314 SPS on V6 and 189,943 on ENDGAME (−0.72%) in the longer crossover. Its worst second fell from 163,745 to 158,832 SPS. The two blocks changed direction and the cause remains inconclusive.
- Average Unity frame rate across the extended primary runs fell from 476.4 to 472.0 FPS (−0.92%). RAM-sync timings remain variable.
- The historical forced-worklist diagnostic still reports four batches where automatic mode reports six. Both versions agreed on the resulting state. The forced assertion remains open.
- Accelerated signed-counter crossings passed. The earlier natural Hydro32 run stopped at roughly 1.94 billion ticks. Uninterrupted multi-hour rollover remains unverified.

[Performance tables and architecture](https://github.com/the9xCM/DLS-Performance-Edition/blob/v1.4/Endgame/ENGINEERING.md)
