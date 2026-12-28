# Changelog

## [v1.4 — ENDGAME](https://github.com/the9xCM/DLS-Performance-Edition/releases/tag/v1.4)

The original DLS editor, wires, project format and input model stay in place. This release includes Frontend Optimization V2, previously available in source, and three generations of the native backend.

- **V5 — Limit Break** compiled sparse schedules and guarded memory operations. The four-program rendered geometric mean improved 19.36% against the frontend checkpoint.
- **V6 — The Age of Experts** grouped eligible hierarchy connections and retained compact execution for narrower circuits. Fresh rendered comparisons against V5 gained 5.32%.
- **V8 — ENDGAME** places RAM and grouped connection operands directly in sparse instructions. The NAND loop keeps nearby pending events in a local mask and uses AVX2 to skip empty scheduling spans on eligible hardware.

Each campaign measured its own controls. The three percentages cannot be multiplied into a measured release-to-release speedup.

**Suite-wide Bronze.** All four TTA32-SC programs sustained more than 500,000 simulation steps per second (SPS) in the active, rendered Windows player. Each cleared that mark in both extended runs.

| Workload | Native Core V6 | v1.4 ENDGAME | Change |
|---|---:|---:|---:|
| ThermalFlow, heat and airflow | 507,492 SPS | 541,930 SPS | +6.79% |
| Hydro32, fluid flow | 462,221 SPS | 505,560 SPS | +9.38% |
| Psi32, quantum wave propagation | 447,238 SPS | 509,002 SPS | +13.81% |
| DoubleSlit32, wave interference | 525,810 SPS | 572,159 SPS | +8.81% |

The geometric mean gain was **9.67%**. We ran each program twice per build for 12.6 million active steps, reversing the order for the second pair. Hydro32 had the narrowest margin at 500,294 SPS in one run. Individual intervals can fall below 500,000. No program reached sustained Silver (750,000) or Gold (1,000,000).

The lowest rolling 100 ms and one-second rates improved in **12 of 12** matched comparisons, including a separate 4.5-million-step pair per program. A standalone .NET comparison over 4.5 million steps gained 14.61% geometrically. Only active rendered runs count toward Bronze. Peak windows, idle circuits and suspended workspaces are separate measurements.

[Qualification and known limitations](Endgame/RELEASE_NOTES.md)

## Earlier versions

- [Frontend Optimization V2](FrontendV2/RELEASE_NOTES.md) shipped with v1.4.
- [v1.2.0 — Performance Renaissance](Renaissance/RELEASE_NOTES.md)
- [v1.1.0 — Beyond 2³¹](https://github.com/the9xCM/DLS-Performance-Edition/releases/tag/v1.1.0)
- [v1.0.0](https://github.com/the9xCM/DLS-Performance-Edition/releases/tag/v1.0.0)

Major performance releases use two numbers, such as v1.4 and v1.5. Corrective releases add a nonzero patch number, such as v1.4.1 and v1.4.2. Historical tags retain their original names.
