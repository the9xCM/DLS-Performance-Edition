# DLS Performance Edition v1.3.0 — Frontend Optimization V2

Draft for a future release. The published version remains v1.2.0.

The editor now builds a list of visible pin bindings when you open or change a circuit. It reads live values and colours through those bindings each frame. Large circuits spend less time looking up the same pin addresses. We also removed redundant copies and reused the simulation clock readings that already control pacing.

Both native evaluators and the two compatibility plugins are byte-identical to v1.2.0. The original wire drawing and hit testing, keyboard sampling, audio updates, project format and silent empty-workspace suspension remain in place.

## Performance on Windows

| Workload | v1.2.0 | v1.3.0 | Change | Headless | Retention |
|---|---:|---:|---:|---:|---:|
| TTA32-SC heat transfer (ThermalFlow) | 359,435 | 418,153 | +16.3% | 528,372 | 79.14% |
| TTA32-SC fluid flow (Hydro32) | 328,778 | 363,695 | +10.6% | 482,141 | 75.43% |
| ZHT93 Pong | 181,348 | 189,468 | +4.5% | 309,604 | 61.20% |

All rates are simulation ticks per second. We used a Ryzen 5 5600 and an RTX 3060, 1280 × 720, Direct3D 11 and VSync off. The first two columns use Windows benchmark players with identical tick-timed input. The standalone host ran the same programs and reached the same states. The consumer package omits the campaign driver. We tested it separately.

ThermalFlow reached 416,811 and 419,504 TPS, passing 400,000 in both trials. Its worst full second improved from 302,732 to 386,230. Hydro32 improved from 298,123 to 340,507 in the same comparison. Both reached the 75% Bronze threshold. ThermalFlow fell 4,545 TPS short of 80%.

A synthetic 2,048-gate NAND array rose from 25,806 to 66,867 TPS. The mixed feedback workload rose from 601,137 to 723,719. Memory circuits varied much more across short intervals. One 9,088 TPS RAM-sync interval included the developer driver writing a snapshot after the last tick. Longer runs showed genuine short dips in both versions.

## Compatibility

We compared simulation and visual state, replayed the stock differential tests and checked the Windows player across the signed counter boundary using accelerated starting values. This was an accelerated rollover test. The previous natural Hydro32 test was interrupted.

Extract Windows.zip into its own folder and run DigitalLogicSimulator.exe. Keep the previous installation if you want to switch back. The original Digital Logic Sim is by Sebastian Lague. The MIT license and upstream attribution are preserved.

See [results](RESULTS.md), [performance floors](FLOORS.md), [qualification](QUALIFICATION.md) and [reproduction instructions](REPRODUCE.md).
