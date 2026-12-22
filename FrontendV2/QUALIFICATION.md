# Qualification record

## Scope

The production implementation is checkpoint 1c6ed03 on campaign/frontend-optimization-v2, based on the published v1.2.0 commit 241ffc6636e509c5c744be6533f4ab4f59374055. Its only runtime changes are DevChipInstance.cs, Project.cs and UnityNativeSimBridge.cs. The stock wire implementation is unchanged. No project conversion is required.

The production player was built from a separate extraction of the v1.2.0 Unity source with just those three files replaced. Windows.zip follows the v1.2.0 allowlist of 94 files. The native, prior, dense and keyed plugins match the original SHA-256 values. DLS.Core, DLS.Description and DLS.Dev have matching executable IL and metadata streams excluding module identifiers. The build scan covered ASCII and UTF-16 markers across all 94 files. The positive control found the developer meter, origin, keyboard sequence and suspension probe in the test player. The clean player has no V2 meter, accelerated origin setter, test inputs or campaign probes. Existing v1.2 benchmark and qualification commands remain available.

## State and editor checks

- The final 18 runs agreed within each workload at both measured boundaries on tick counts, native steps, observable state digest, random state and counts, processor status and retired work. Idle skips were zero. Active gate deltas were 635,736,604 on ThermalFlow, 680,604,708 on Hydro32 and 206,540,052 on Pong. Initial gate totals can differ across hosts during setup. Each TTA32 run retired 335,765 or 350,000 packets respectively.
- The independent clean Windows players produced byte-identical 129-entry traces on TTA32-SC and ZHT93. These tests include live root input creation and removal, held and changing inputs, clock key transitions, observable digests and periodic hashes of serialized snapshots. The instrumented players also matched 129 traces per circuit including editor pin states and colours on TTA32, Pong and ALU-8. The first attempt to start the last editor trace while the same single-instance player was busy produced no output. It was rerun after the display test exited.
- The live ROM check enqueued 384 writes, checked the last write at 128 publication boundaries against both native state and the visible memory, and confirmed that a queued edit could not leak across reinitialization. The test overwrote the caller’s buffer after enqueue to check cloning.
- The lifecycle probe checked empty load, place, undo, redo, removal, paused empty single-step, resume, paused placement and one actual single step. It then created eight blank chips, placed and removed a NAND on each, and switched and reloaded chips while paused and running. The empty counter stayed fixed. In the paused nonempty test it advanced from 35,369 to 35,370. No new status message, pause toggle or empty single-step was introduced.
- The stock replay compared each of Reference, CompactIrManaged and NativeScalar to stock across 14,008 synthetic full snapshots on 34 circuits and two seeds plus 650 snapshots on 50 MainTest circuits. It checked 65,536 ordered arrivals, live edits, pending schedule behavior, fault ordering and recovery, ROM, RAM, buzzer, paused audio, RGB and dot displays. Separate checks covered 4,096 writes and reads per program and data plane, isolation, initialization, address carry and wrap, high-page jumps and keyboard seeds 0, 21 and 317. The interrupted replay completed its last memory assertion before resuming at Gameplay. See regression.log and regression2.log.
- Quantum16 on SUBLEQ-16 reached PC 036F at frame 183,696 with instruction count 845, input 0020 and result words 0001 0000 0790 0800 0001. The serialized initialized, loaded and final states matched between builds. The original developer input driver reported 848 on both players. A standalone replay with the exported Unity root gave 845. Reasserting the full external levels on each tick, including each half clock, reproduced the standalone digests D2E48F3C7F2E2CE2, A7D4128E2A9B10C1 and 9C2E98B143FEF2BD. No expected value or circuit changed. The short throughput runs start at tick 696, after the load snapshot was serialized, and end at 183,696.
- The first synthetic NAND and ring fixtures used a dev-pin address incompatible with the editor. The live NAND graph had 1,792 edges and stopped evaluating. New developer fixtures use PinID zero on root addresses. The input is driven every tick so editor refresh cannot replace the requested level. The corrected NAND array has 4,096 edges and evaluated exactly 2,048 gates on every tick. The mixed ring recorded 460,800,000 additional evaluations over its 3.2 million active ticks. Both final fixture pairs reached identical states.

## Accelerated Windows rollover

A developer-only initializer placed the signed simulation frame and cumulative step origin at the same phase-aligned value before execution. No native state, scheduled work or circuit memory was replaced at the boundary. The test then advanced real ticks through the wrap. The Pong origins were 2,146,983,600 and 2,146,883,400. Processor origins were multiples of 1,800 allowing the whole keyboard load and approximately 700,000 active ticks before crossing.

| Workload | Version | Before | Across | After | Lowest 32,768 ticks |
|---|---|---:|---:|---:|---:|
| Pong A | 1.2 | 174,473 | 179,467 | 165,866 | 152,407 |
| Pong A | 1.3 | 179,321 | 179,640 | 170,813 | 140,046 |
| Pong B | 1.2 | 159,136 | 174,398 | 177,297 | 149,994 |
| Pong B | 1.3 | 164,281 | 174,994 | 173,562 | 142,663 |
| Hydro32 | 1.2 | 323,487 | 273,338 | 300,991 | 246,348 |
| Hydro32 | 1.3 | 330,492 | 269,996 | 347,764 | 236,601 |
| ThermalFlow | 1.2 | 366,559 | 279,330 | 340,544 | 238,745 |
| ThermalFlow | 1.3 | 408,823 | 315,355 | 391,512 | 241,142 |

Rates are ticks per second at offsets −262,144 to −65,536, −65,536 to +65,536 and +65,536 to +524,288. Snapshot capture affects these rates. The tests compare 14 state records per pair, including the ticks immediately before, at and after wrap. Cumulative steps remained continuous through 2,147,483,648. Every measured tick was native, with no idle skip or sustained 1,500 SPS fallback. Both Pong cases showed 11 distinct display hashes, changing key masks and controller outputs. ThermalFlow showed 12 display hashes. Hydro32 had not drawn its first frame in the short boundary window. A separate Windows run completed 25.2 million active ticks, retired 1.4 million additional packets and showed the red flow field on the physical panel. It overlapped other checks and is excluded from the benchmark averages. Captures include checks/finalP/run.png, checks/wider1S/run.png, results/final2thermal/run.png and results/hydroDisplay/run.png.

These are accelerated tests. The earlier natural Hydro32 run ended at roughly 1.94 billion ticks. No uninterrupted natural crossing is claimed.
## Clean player and keyboard

The Windows consumer was launched normally against an isolated MainTest copy. The menu, title, attribution, grid and toolbar retained the original appearance. The first keyboard attempt was inconclusive. In the second session we placed a NAND, used Ctrl+Z to return to the empty grid and Ctrl+Shift+Z to restore it. Ctrl+Space displayed the pause bar at zero. Space advanced the displayed counter to one. Ctrl+Space resumed the simulation. We placed another NAND, connected its input to the first gate, observed the live red wire, undid the wire and restored it with redo. The player closed normally. No project was saved back to the original location. These observations are from the desktop session. The evidence archive contains the session logs and separate Unity benchmark captures.

Both clean builds recorded zero simulation ticks over five seconds with Empty08. The candidate continued drawing 14,780 frames without a forced pause banner. Rendering and editor input remain active while the empty simulation sleeps. Total process CPU use is therefore not zero.

The standalone Pong replay matched 572 full stock/native snapshots over 104,096 ticks, including 53 distinct display buffers. ThermalFlow and Hydro32 each verified the full programmed image through 4,562 and 4,942 memory readbacks respectively. The keyboard-intensive programs ran with a 54-tick hold and 54-tick release at half-clock period nine. The tests exercise simulated key states. We did not retype the programs through the Windows desktop.

The final standalone Hydro32 replay crossed the boundary with all 25,200,000 active steps native, 1,399,999 packets at the final sample and changing display buffers. ThermalFlow completed 3,600,000 of 3,600,000 active steps natively. These correctness replays use the retained v1.2.0 developer hosts with the new player’s native libraries. Their speed is excluded from the matched frontend comparison.
