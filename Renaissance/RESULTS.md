# Performance Renaissance measurements

## Baseline and interpretation

All release comparisons here use the local Windows x64 Ryzen 5 5600, RTX 3060 machine. Unity uses Direct3D 11 at 1280 × 720, VSync off and uncapped simulation. The programmer project uses nine ticks per half-cycle. No clock, program, circuit, or timing changes were used for optimization. The evidence retains the earlier screening runs, including failed or interrupted experiments.

In the fresh 08, v1.1.0, v1.1.0, 08 order, mean rendered active Hydro32 was 279,820 versus 278,341 TPS, ThermalFlow 303,803 versus 311,545 and front panel 662,788 versus 676,467. Initial matched headless ThermalFlow was 444,825 versus 447,575 and ZHT93 270,405 versus 271,435. These trials do not establish a reproducible general ordinary slowdown from the signed fix. The earlier historical percentages cannot be attributed to specific instructions from this evidence. The observed negative-frame plateau had a distinct cause in the old dispatch. Removing validation or reverting signed arithmetic would invalidate this comparison.

## Standalone execution

| Workload and unit | v1.1.0 | Candidate | Change |
|---|---:|---:|---:|
| ThermalFlow active ticks/s | 448,334 | 536,805 | +19.7% |
| ThermalFlow retired packets/s | 23,925 | 28,646 | +19.7% |
| Combined programmer words/s | 842 | 1,065 | +26.4% |
| Hydro32 seeded 25.2M active ticks/s | 400,972 | 503,291 | +25.5% |
| Hydro32 seeded packets/s | 22,276 | 27,961 | +25.5% |
| ZHT93 active ticks/s | 274,082 | 292,274 | +6.6% |
| ZHT93 worst reported 100 ms ticks/s | 178,080 | 180,900 | +1.6% |
| Single-lane transports/s | 17,706 | 21,515 | +21.5% |
| Three-lane transports/s | 25,749 | 30,375 | +18.0% |
| TTA32-DC zero-input ticks/s | 1,034,437 | 1,281,108 | +23.8% |

ThermalFlow and ZHT93 used runs 60–63, candidate then two controls then candidate. Rates use harmonic means of equal-work segments, with minor rounding in packet counts. ThermalFlow run means ranged from 511k to 566k on the candidate. Combined programmer timing excludes the verification pass. Each transport result is the median of three short 3,756-transport trials. DC used 262,144 ticks in batches of 64 and returned the same digest. It is an exploratory unloaded measurement. The SUBLEQ-16 zero-input case makes no progress in gate evaluation after settling. Its throughput cannot stand in for useful execution. Quantum16 reached the expected break at 036F with count 845, input 0020 and results 0001 0000 0790 0800 0001. See [floor measurements](FLOORS.md) for the remaining circuit corpus.

## Correctness evidence

- Stock versus native produced 14,008 full synthetic snapshots over 34 circuits and two seeds plus 650 snapshots over 50 MainTest circuits. Separate reference and managed runs, short memory update exceptions, edits, agreeing drivers and paused/faulted audio are in stock-dispatch.txt.
- The inherited boundary tests matched 7,560 observations per setting with zero native continuity failures. Variable bursts matched 180 per setting. Settings were automatic, forced on and forced off with sessions, then automatic without sessions. These cover frame-dependent propagation, clocks, PRNG, contention, memory, feedback and input. Save and reload digests are in reload-dispatch.txt.
- The two 4,096-word planes passed full writes, reads, isolation, INIT, boundary addresses and keyboard page carry tests. The combined Hydro32 programmer checked 4,942 readbacks. The seeded execution retired 1,399,999 packets and completed 25,200,000 native ticks. Three physical RGB hashes matched the signed release through frame −2,147,481,282. The corresponding ThermalFlow run retired 192,113 packets. ZHT93 matched 572 full stock snapshots through tick 104,096 with 53 distinct front buffers and six nonzero audio samples.

## Windows rendering and short intervals

Unity active measurements use disposable copies with the internal keyboard stimulus. For the final comparison the reference copy uses the v1.1.0 driver and the candidate uses the corresponding driver built with the new pin handling. The driver replaces DLS.dll in each copy. It applies the same 54-tick hold and 54-tick release per character. The simulation, native plugins, images, rendering and status checks remain enabled. Each arm ran ThermalFlow for 18 seconds then Hydro32 for 44 seconds after loading. EXE paths and parameters are in runs/*/test.json. Runs 110 and 113 bracketed candidate runs 111 and 112. Do not present these assisted trials as clean-player records.

| Active trial | Mean TPS | Median | P1 | P0.1 | Worst 1 s | Packets/s | CPU cores | FPS | P99 frame ms | Peak MiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| ThermalFlow reference 110 | 294,648 | 294,862 | 266,677 | 266,669 | 274,990 | 15,726 | 2.27 | 465 | 2.72 | 132.2 |
| ThermalFlow candidate 111 | 373,861 | 372,092 | 340,178 | 335,532 | 356,017 | 19,962 | 2.23 | 474 | 2.69 | 131.8 |
| ThermalFlow candidate 112 | 371,317 | 368,829 | 330,801 | 329,897 | 350,794 | 19,828 | 2.23 | 471 | 2.69 | 130.8 |
| ThermalFlow reference 113 | 289,300 | 286,505 | 262,870 | 256,481 | 274,614 | 15,444 | 2.25 | 475 | 2.71 | 130.9 |
| Hydro32 reference 110 | 264,770 | 259,994 | 242,616 | 228,982 | 248,875 | 14,710 | 2.22 | 474 | 2.70 | 146.1 |
| Hydro32 candidate 111 | 336,830 | 338,379 | 297,626 | 247,621 | 306,198 | 18,713 | 2.25 | 476 | 2.73 | 144.6 |
| Hydro32 candidate 112 | 340,480 | 343,212 | 307,182 | 297,639 | 316,033 | 18,916 | 2.23 | 476 | 2.69 | 146.0 |
| Hydro32 reference 113 | 264,771 | 262,923 | 243,019 | 234,627 | 249,532 | 14,710 | 2.24 | 482 | 2.70 | 144.9 |

Averaging the equal-duration runs gives 291,974 → 372,589 TPS (+27.6%) and 15,585 → 19,895 packets/s for ThermalFlow. Hydro32 rose from 264,771 to 338,655 TPS (+27.9%) and 14,710 to 18,815 packets/s. Packet counts are differences of the hardware retirement counter and status stayed zero. The earlier 70/71 Hydro32 pair fell from 254,214 to 241,616 at the worst 100 ms window despite improved one-second throughput. The follow-up cleared that comparison against both matched controls. The two final candidate minima still differ by 50,018 TPS, so spikes remain. The controls in 110–113 were slower than the original baseline. Compare within sets and avoid extrapolating the percentage to every machine.

Each interval closes at the first frame after the duration threshold and uses elapsed time and completed steps. The final partial interval is excluded. Reported percentiles use nearest rank on 178 or 435 non-overlapping windows of at least 100 ms, so P0.1 is the observed minimum. The one-second series is computed separately. CPU is process CPU time divided by wall time. Peak memory uses the Unity Total Used Memory recorder. See unity.csv for all runs, including screening and superseded candidates. A higher ceiling would require cutting roughly 184 ns per active ThermalFlow tick or 453 ns per active Hydro32 tick just to sustain 400k under this load. Headless figures omit the editor, presentation, synchronization and single-step overhead and cannot qualify a tier.

## Clean Windows tests

Both 4,096-step frontend comparisons matched all 129 digests against v1.1.0, including periodic serialized snapshots, changing input values, held keys and root pin insertion and deletion. The seven-second empty workspace rendered 21,226 frames at 3,032 FPS with zero steps. The control advanced 9,198,741 ticks. Process CPU fell from 3.127 to 2.009 core equivalents. Rendering remained uncapped. This is an efficiency measurement. Wall power was not measured. The front panel rose from 519,022 to 722,372 TPS, with worst one-second intervals of 366,074 and 487,214. These clean tests use the existing frontend benchmark, without a stimulus assembly.

The isolated lifecycle build passed a zero-counter blank load, add, undo, redo, removal, paused and resumed empty roots, paused insertion, exact single step, eight repeated new root / place NAND / delete cycles, loaded root switching and resumed operation. probe3.log records the counter pairs and separate pause flags. The ordinary blank workspace had no pause banner. The production audit compared five changed managed sources to the archived release, hashed all four plugins, verified the rollback manifest and searched the complete 94-file player for campaign markers in ASCII and UTF-16. The relevant probe, stimulus and profile builds were positive controls. Existing v1.1.0 statistics and command-line diagnostics were preserved.

## Accelerated desktop rollover acceptance

The revised acceptance criterion replaces the mandatory natural two-hour endurance run with repeated accelerated Windows Unity crossings. Four rendered, uncapped, 1280 × 720 ZHT93 Pong sessions passed. The diagnostic reference uses the archived v1.1.0 managed implementation and original signed plugin. The other two runs use the final source and confirmed keyed lease. Both plugin sets hash-match the production files. The reference source does not select the extra DLL.

Only the disposable build sets SimulationFrame and TotalSteps to the same origin, immediately after creating the topology and before Compile. Both origins are multiples of 600, aligning the six-tick clock cycle and 100-tick scheduling period. Seed 21 and three steps per transition match across each pair. Compilation, order planning, keyboard publication at deterministic tick indices, native execution and all intervening steps proceed from initialization. No mid-run counter write, reuse of an already armed plan, or claim to recreate the first two billion ticks is involved.

| Evaluator | Origin | Before SPS | Crossing SPS | After SPS | Lowest 32,768-step block | Render FPS | P99 frame ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| v1.1.0 | 2,146,983,600 | 151,125 | 184,344 | 138,926 | 131,465 | 1,204 | 1.181 |
| Keyed | 2,146,983,600 | 212,441 | 173,191 | 189,674 | 154,053 | 1,167 | 1.182 |
| Keyed | 2,146,883,400 | 174,566 | 175,631 | 162,459 | 153,627 | 1,217 | 1.133 |
| v1.1.0 | 2,146,883,400 | 161,686 | 156,738 | 147,965 | 139,874 | 1,235 | 1.152 |

Before and after cover 98,304 steps per side outside the central ±32,768 steps. Block rates include diagnostics and snapshot overhead. The first keyed crossing window was 6.1% lower than its control, the second 12.1% higher. Both minimum block rates improved. No sustained ~1,500 SPS fallback occurred. Every sample matched native counts to actual executed ticks, total steps to origin plus ticks, and the signed frame to the low 32 bits. Idle skips stayed zero.

Both pairs matched all 14 corresponding state records, including offsets −1, 0 and +1. Comparisons cover ordered observable pin, memory and root output digests, display fingerprint, keyboard mask, two user-controller outputs, PCG state and random call counts. Each run had 11 distinct display fingerprints, multiple control output states and post-wrap presentation of the Pong board. The second pair held I over the boundary. Inputs use the existing GameplayTimeline at the keyboard-mask interface. They verify simulated controller response and rendered frame timing, without measuring physical keyboard latency. The first four idle control runs lacked reset and clock startup. Their black displays disqualify them as gameplay evidence. See ztests for those runs and zactive for the accepted runs.

### Hydro32 evidence and limits

The interrupted clean session is partial evidence only. No completed uninterrupted endurance qualification is claimed. The surviving natural2 log extends past the last live progress update, from one native step through 2,492,720,339. The keyboard record matches the 44,494-character stream. A stale window surface initially hid the first acknowledgement. It was verified on the live display before sending the second character. The final X and R are run controls. After deployment the airfoil appeared and changed. The clean run recorded 4,365 seconds of measured activity, averaging 295,898 TPS with median 294,362, first percentile 275,043 and minimum 269,548 over 873 five-second windows. The log brackets the boundary at 2,147,202,152 and 2,148,613,952 with equal native and total counts. The adjacent minute averages were 289,197 and 291,255 TPS. Work rose from about 108 to 125 gate evaluations per step. This longer run has no matched long reference and should not be compared directly to the short matched trials. The independent seeded Hydro32 RGB and retirement comparison above provides deterministic evidence.

No tier qualified. The best paired rendered ThermalFlow average was below Bronze (400,000 active TPS). No headless, idle or synthetic figure replaces the milestone.
