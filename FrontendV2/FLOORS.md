# Performance floors and interaction

## Fixed-work comparisons

All figures here are measured in Windows Unity. The application rates come from [the matched runs](RESULTS.md). Headless execution is only the retention denominator.

| Active workload | v1.2 worst 100 ms | v1.3 worst 100 ms | v1.2 worst second | v1.3 worst second |
|---|---:|---:|---:|---:|
| ThermalFlow | 250,399 | 361,448 | 302,732 | 386,230 |
| Hydro32 | 272,958 | 286,628 | 298,123 | 340,507 |
| Pong | 142,605 | 137,586 | 157,201 | 165,221 |
| Dense NAND | 20,091 | 54,124 | 21,989 | 65,427 |
| Mixed feedback | 419,611 | 626,360 | 565,058 | 693,095 |
| MEM-256 | 149,927 | 181,976 | 261,179 | 224,385 |

The worst second improved on the three applications. Pong’s single lowest short interval was 3.5% lower. The other candidate Pong run bottomed at 157,212, above both controls. Mean FPS went from 476 to 468 on ThermalFlow, 484 to 470 on Hydro32 and 1,233 to 1,212 on Pong. No frame limit, refresh reduction or visual simplification was used. The MEM-256 diagnostic minimum over a full second fell 14.1%. This is why we also ran longer tests on clean builds.

## What happened at 9,088 TPS

The initial driven RAM-sync trial wider1B counted 911 ticks from 5.6126 to 5.7129 seconds. The exact work timer had already stopped at 5.6847 s. The CSV held at 129,813 relative ticks for about 114 ms at the end. The driver takes the final timestamp inside StepSimulation, captures and saves a snapshot and only then allows the worker to publish the final frame counter. The main thread recorded 269 frames in that low window. Its longest gap was 0.77 ms. This is an end-of-test measurement artifact. It does not explain slow intervals earlier in the run.

The unmodified frame statistics remain in RUNS.csv. In the last long candidate run the raw minimum of 1,989 TPS included a 130 ms shutdown stall, the same pattern as the control. For a second analysis we limited frame samples to the measured active duration in every metered memory run. Frame sampling starts independently and can differ by part of a frame. No individual low sample was selected for removal. The original candidate minimum then measured 11,124 TPS. The other candidate reached 12,235 and the controls reached 12,414 and 13,596. We therefore extended the comparison to 382,000 active ticks per run after 24,000 warmup ticks, reversing which build ran first.

| Order | Build | Mean | p1 | Lowest 100 ms | Rolling 100 ms | Lowest second | Rolling second |
|---|---|---:|---:|---:|---:|---:|---:|
| 1 | Candidate | 18,702 | 9,007 | 8,929 | 8,568 | 12,255 | 10,748 |
| 2 | Control | 18,938 | 8,745 | 8,306 | 7,327 | 11,927 | 10,888 |
| 3 | Control | 19,701 | 9,275 | 9,156 | 8,961 | 13,016 | 13,016 |
| 4 | Candidate | 19,972 | 9,015 | 8,774 | 8,439 | 12,146 | 11,682 |

Rolling windows start on every available frame. The slightly lower worst rolling second on the candidate and the lower fixed-window control minimum change order with alignment. The aggregate means differ by less than 0.2%. All four final states matched. One control recorded a raw minimum of 2,725 TPS during a 123 ms final publication delay. Both players also showed short active intervals below 10,000 TPS with hundreds of frames still being drawn. The data support a shared source of variability. They do not isolate a scheduler, cache or hardware cause. There is no reproducible sustained loss specific to this change. See [the bounded readings](MEMORY.csv) for each run, including the slowest fixed 8,192-tick block from the independent timer.

## Input response

We toggled a live root pin every eight rendered frames when no request was pending, timestamped the first worker observation of the requested value, then the next visual publication. Values are microseconds from the edit. These measurements exclude physical keyboard and monitor latency.

| Circuit | Version | Samples | Acceptance median / p99 | Publication median / p99 |
|---|---|---:|---:|---:|
| ALU-8 | 1.2 | 2,349 | 9.5 / 43.4 | 417.3 / 756.5 |
| ALU-8 | 1.3 | 1,837 | 6.6 / 23.1 | 408.5 / 818.8 |
| TTA32 | 1.2 | 481 | 189.1 / 610.8 | 2,214.8 / 3,039.2 |
| TTA32 | 1.3 | 432 | 50.4 / 157.1 | 1,960.8 / 2,737.7 |

Median response improved in both workspaces. ALU-8 publication p99 rose by 62.3 microseconds even though p99 acceptance fell. All eight runs had exactly one publication sample over 3.5 ms, always the final request at shutdown. Those samples, up to 51.2 ms, remain included. This probe is driven by real frame timing, so its input counts and end states vary. Separate tick-indexed editor comparisons establish deterministic state parity.

## Clean builds

The clean RAM-sync average moved from 29,720 to 29,400 TPS (−1.1%). The lowest fixed second went from 22,251 to 21,663 (−2.6%). The lowest rolling second went from 18,126 to 21,543. The fixed-window loss is small and sensitive to sampling alignment. In the longer clean MEM-256 comparison, average TPS rose from 280,811 to 294,340. The worst second was 191,740 against 190,027. This did not reproduce the 14.1% diagnostic loss. Neither clean memory workload collected generation zero in the four runs. That rules out a collection in these intervals but cannot distinguish CPU scheduling from memory contention.

For the clean unprogrammed TTA32 editor, the eight-second mean rose from 773,355 to 908,311 TPS. This measures an open workspace without active software. The much smaller application rates in the matched comparison measure useful computation.
The first six-second clean ALU-8 pair improved its average but showed a lower minimum second, 1,598,422 against 1,736,898. In a 15-second reverse pair, the candidate delivered 2,529,240 TPS against 1,900,355. The minimum second was 2,033,660 against 1,370,506. The initial one-second loss did not repeat. Each pair carries equal weight in the clean summary. The open ALU and TTA32 tests are distinct from the frame-driven live input probes above.
