# Frontend Optimization V2 profiling

## Where the time goes

The v1.2.0 results of 536,805 headless and 372,589 rendered TPS came from different runs and measurement windows. We started again with an identical workload. The Windows machine used a Ryzen 5 5600, RTX 3060, Direct3D 11, Unity 6000.0.46f1 Mono, 1280 × 720, windowed with VSync off and target frame rate -1. The standalone host used .NET 10. Neither CPU affinity nor a frame limiter was applied.

An early standalone comparison had the wrong output ordering. Unity constructs the live root from the editor and orders the panel pins. We exported that root and used it in a disposable standalone copy. The original project stays intact. The initial p0 and p1 runs remain in the evidence. They do not enter the results.

The first matched ThermalFlow experiment measured 2,703,360 active ticks after deployment and a 360,000-tick warmup. The following differences are elapsed time per tick, rounded to nanoseconds. Each row changes one part of the execution environment. Times include interaction between threads and the cost of the measurement code.

| Configuration | TPS | ns/tick | Additional ns |
|---|---:|---:|---:|
| .NET, single step | 542,149 | 1,845 | — |
| Unity Mono, no graphics, single step | 499,655 | 2,001 | 156 |
| Unity player, first visual refresh only | 411,075 | 2,433 | 432 |
| Unity player, normal refresh | 367,239 | 2,723 | 290 |

About 18% of this 878 ns difference separates the two runtimes and hosts. About 49% appears when adding the Unity worker loop, bridge, timing and competing render work. About 33% appears on restoring continuous visual synchronization. Suppressing visual refresh also changes the renderer’s input. Treat the last number as an estimate of the opportunity, never as a usable operating mode. The earlier normal arm measured 368,309 TPS with bridge sampling. All shipped configurations update the display at the original cadence.

## Worker and main thread

The original worker sampled every 256th step. A five-second active sample of 7,146 calls averaged 33 ns entering the bridge lock, 51 ns checking inputs, 2,279 ns inside the measured step and 34 ns publishing audio. The step includes the input driver, native transition, evaluation and meter. This measurement cannot separate the P/Invoke stub from computation. Lock acquisition averages include waits. They do not bound rare waits. The worker already has high priority. Changing process priority, fixing thread placement, adding a worker pool or spinning on a second buffer would need evidence of an actual scheduling benefit.

The initial rendered run spent roughly 1.29 ms per frame in the measured main-thread region. World preparation accounted for about 1.27 ms, including 0.42 ms in wires. UI took about 0.013 ms and the timed project update about 0.004 ms. Component, display and pin drawing share the remaining world time. Nine draw calls were typical. Main-thread allocation deltas were usually zero. The render-thread and GPU memory recorders returned -1. No precise GPU execution cost, cache-miss rate, memory bandwidth or cache-line contention measurement is available. Slow worker intervals sometimes coincide with faster frame delivery. Competition for CPU resources is plausible. The data cannot establish false sharing or a GPU bottleneck.

DirectIR refresh for 302 bindings took about 32 microseconds per frame, roughly 15 ms per second. This counter stops before the editor looks up the corresponding pins and colour sources. Repeated searches across the editor elements and subchips were the first target. The dense NAND test amplifies the cost of doing those searches for each visible output. Readback still completes across every binding before any new states are published. We kept the simulation as the sole consumer of the editor binding plan.

## Experiments

| Change | Evidence | Decision |
|---|---|---|
| Bind visible pins once per layout | 397,221 and 394,445 TPS against 372,831 and 373,785. Lower 100 ms minimum rose from 326,412 to 338,762. | Keep |
| Skip pacing at the highest setting and cache the rate divisor | 388,030 and 406,927 against 395,615 and 387,533. Lower 100 ms minimum fell from 322,795 to 298,819. | Reject |
| Use the existing lock for the memory FIFO and avoid redundant state writes and empty copies | 410,706 and 394,288 against 395,297 and 393,224. Minimum improved from 303,740 to 332,223. | Keep |
| Planar straight-wire distance | Wire preparation fell to about 0.33 ms, but the stock function returned 0.001037881 where the shortcut returned 0.001038059 on case 6. | Reject even though the rendered comparison looked good |
| Share timestamps already read for pacing | The exploratory screen included the rejected wire variant and overlapped editor checks. We separately measured the final combination with original wires in both arms. | Keep the original deadline and rate buckets. Reuse the pre-step sample for log scheduling and final wait sample for the active clock. |
| Batch more ticks at once | Mono requests of 64 gave 498,532 TPS against 499,655 with single steps. A host request can split into smaller native calls. | Keep per-tick input, memory, audio and single-step boundaries |

Clock savings apply on every iteration. The active-time accumulator stops during suspension and manual pause, and resumes on the next eligible tick. The one millisecond catch-up allowance remains. The memory queue still clones each update and stamps its generation. Enqueue, drain, disposal, halt and structural updates all take the same lock. Empty arrays avoid a copy. Every nonempty memory buffer is still refreshed. Avoiding an unchanged state write keeps the same readback contract.

The visual plan stores references, not sampled values. It rebuilds when the editor adds or removes an element, the simulation chip changes or any of the three layout arrays changes. The current source and owner identify the colour provider. Colour is read live even when the provider remains the same. This keeps bus colours, output colours and manual inputs responsive. Rebuilding the plan is off the steady-state path. The existing exception handling for concurrent layout changes remains. A binding failure is retried on a subsequent refresh.

## Measurement conventions

[Results](RESULTS.md) and [run data](RUNS.csv) use seed 21. TTA32-SC uses nine simulation ticks per clock transition. The programmer starts after 576 ticks and holds and releases each key for 54 ticks each. ThermalFlow has 41,074 keys and 4,562 words. Hydro32 has 44,494 keys and 4,942 words. The loading rate includes setup and run commands through the end of the key stream. This differs from transport microbenchmarks and excludes the separate verification pass.

Final order was standalone, v1.2, v1.3, v1.3, v1.2, standalone with reversed workload order on the return. The active window lasts 6.3 million ticks per processor program and 1,736,704 for Pong after the same 360,000-tick warmup. Pong uses a deterministic reset, clock and paddle sequence. Standalone requests up to 64 steps only in the fixed-input processor interval. Pong always advances one tick per request. The two hosts see the same input states at the same ticks. The player keeps the live worker, renderer, keyboard mask and editor publication path, with the test driver supplying deterministic key masks. The standalone host does less test bookkeeping per tick.

Run means use exact meter boundaries. Percentiles use nearest rank on consecutive non-overlapping windows ending at the first sample at least 100 ms after the previous boundary. Separate one-second windows use the same rule. Trailing partial windows are excluded. Unity samples once per frame and the standalone meter every 8,192 ticks. Frame-based statistics can miss a partial frame at the start and include a partial frame at the end. With short runs, p0.1 often equals the minimum. These are descriptive observations on one computer.

RUNS.csv records median, p99 and p99.9 frame times in milliseconds, CPU process seconds per wall second in cores, peak Unity-reported allocated memory in MiB, generation-zero collection count, median main-thread allocation delta in bytes and median project, world, wire, UI and timed main costs in milliseconds. Wires are included in world time. Missing data indicates an unavailable counter. A zero packet or word field outside TTA32 indicates an inapplicable metric.

## Follow-up on Silver

A final sampled run (profileX) measured 411,364 TPS. The last five-second interval averaged 33 ns entering the lock, 32 ns on inputs, 1,883 ns on the measured step and 33 ns on audio. DirectIR averaged 26 microseconds per frame across 2,375 refreshes. The full comparison recovered about 391 ns per active ThermalFlow tick. That figure includes host variation. It exceeds the initial estimate for synchronization alone because we also changed per-step bookkeeping.

Moving from 418,153 to 422,698 TPS requires another 25.7 ns per tick, about 10.8 ms per second of worker time. At the sampled refresh rate the entire DirectIR pass accounts for about 12.4 ms per second. Avoiding unchanged source-ID writes cannot reasonably recover nearly nine tenths of a pass that also validates layouts, reads actual state, updates memories and refreshes displays. Skipping refreshes would compromise the visual contract. The lock also protects generation changes and native lifetime. The remaining input and audio work maintains per-tick responsiveness. We found no measured low-risk way to remove that much time without reopening qualification.

The two matched headless ThermalFlow runs measured 515,095 and 542,352 TPS. Their spread is larger than the gap to Silver. Using only the slower denominator would give a misleading tier. The comparison uses both arms and retains Bronze. The historical 400,000 TPS active Unity target is separate and was exceeded in both timed candidate runs.
