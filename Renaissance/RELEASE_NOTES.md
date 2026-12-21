# DLS Performance Edition v1.2.0 — Performance Renaissance

## Windows x64

Extract `Windows.zip` into a new directory and run `DigitalLogicSimulator.exe`. Keep all four native plugins together. The [v1.1.0 release](https://github.com/the9xCM/DLS-Performance-Edition/releases/tag/v1.1.0) remains available for rollback.

## Performance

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

The processor also completed more work. ThermalFlow went from 15,585 to 19,895 retired packets per second and Hydro32 from 14,710 to 18,815. The 400,000 active Unity TPS milestone remains unreached.

Headless timing excludes the Unity frontend. The transport tests measure data transfers completed by the simulated processor using one or three lanes.

## Native execution and performance floors

The simulator keeps the v1.1.0 native evaluator for general use. When compiling an eligible circuit with keyboard components and an ordered worklist, it can select a separate optimized evaluator. Each key still samples live input in circuit order. If the value is unchanged and no other writer can affect its destinations, the simulator can avoid sending the same signal again.

An earlier implementation applied the changes to every circuit. Sustained performance on the MEM-256 memory circuit fell by about 19%, so we rejected it. The final build uses the original evaluator for MEM-256.

In the longer MEM-256 test, the first percentile was 401,020 TPS against 378,334 and 398,556 TPS in two runs of the same control build. Isolated low intervals remain unexplained.

| Lowest one-second interval | v1.1.0 | v1.2.0 |
|---|---:|---:|
| ThermalFlow, active Unity | 274,614 TPS | 350,794 TPS |
| Hydro32, active Unity | 248,875 TPS | 306,198 TPS |

Hydro32's lowest 100 ms interval improved from 228,982 to 247,621 TPS across the final paired runs. Short intervals still vary considerably.

## Silent empty-workspace suspension

An empty workspace now suspends simulation ticks without displaying the pause banner. Adding the first component resumes simulation unless you paused it manually. Removing the last component suspends it again.

The clean Windows player rendered 21,226 frames in seven seconds on an empty workspace and executed zero simulation ticks. Process CPU usage fell from 3.13 to 2.01 core equivalents with rendering uncapped.

## Signed-frame rollover

The natural Hydro32 endurance test was interrupted. We replaced it with accelerated desktop rollover qualification using the ZHT93 Pong computer.

Four rendered Windows runs crossed the signed 32-bit frame boundary. The diagnostic builds initialized both counters before compilation at two clock-aligned starting points. Both evaluator pairs matched at 14 checkpoints each, including the ticks immediately before, at and after rollover. The display and paddle controls continued to respond. The slowest measured 32,768-step block ran at 131,465 SPS. The historical slowdown to roughly 1,500 SPS did not recur.

The clean player excludes the campaign's input driver, counter initialization and diagnostic traces.

[Benchmark results](https://github.com/the9xCM/DLS-Performance-Edition/blob/v1.2.0/Renaissance/RESULTS.md) · [Performance floors](https://github.com/the9xCM/DLS-Performance-Edition/blob/v1.2.0/Renaissance/FLOORS.md) · [Implementation and rejected experiments](https://github.com/the9xCM/DLS-Performance-Edition/blob/v1.2.0/Renaissance/ENGINEERING.md)

Based on Sebastian Lague’s [Digital Logic Sim](https://github.com/SebLague/Digital-Logic-Sim). MIT license.

**Full Changelog**: https://github.com/the9xCM/DLS-Performance-Edition/compare/v1.1.0...v1.2.0
