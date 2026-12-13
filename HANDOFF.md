# DLS Performance Edition handoff

## Revisions and desktop artifacts

The engineering baseline at campaign entry was b6d37fc. The requested GUI checkout also pointed to b6d37fc, with uncommitted VisualFix source, Mono settings and an ABI v5 plugin. Preserved the user's original checkout and build. The exact 131-file working player was copied and checked file by file with SHA-256.

| Item | Location |
| --- | --- |
| Original working player | C:/Users/NTCommander/DLS-PE-GUI-Test/Builds/VisualFix/DigitalLogicSimulator.exe |
| Hash-verified preserved player | C:/Users/NTCommander/Documents/Codex/dls-campaign/VisualFix-Preserved/DigitalLogicSimulator.exe |
| Captured Unity baseline, commit 5e2d258 | C:/Users/NTCommander/Documents/Codex/dls-campaign/VisualFix-Source |
| Unmodified source rebuild | C:/Users/NTCommander/Documents/Codex/dls-campaign/VisualFix-Rebuilt-Licensed/DigitalLogicSimulator.exe |
| Experimental Unity source | C:/Users/NTCommander/Documents/Codex/dls-campaign/VisualFix-Inspection-Source |
| Isolated test data | C:/Users/NTCommander/Documents/Codex/dls-campaign/Inspection-Data |

The host identified as Ryzen 5 5600, AMD64 family 25 model 33, Windows x64. Unity 6000.0.46f1 built the Mono player. GCC 16.1.0 built the portable x64 DLL using O3, x86-64, znver3 tuning and vectorization disabled. .NET SDK was 10.0.400.

## Reproduce a desktop build

Run the script against either staged source path, using a fresh output directory. It checks that the bundled DLL hash equals the staged plugin. Do not run the historical patching CLI against the existing VisualFix working tree. Builds and validation use copy-only data through the experimental player's opt-in dlsDataPath argument. The first sandboxed Unity attempt exited 199 after a 60-second licensing IPC timeout. The same installed licensed editor succeeded for the staged project with scoped approval. The unmodified reproduction has the same launcher and bundled native DLL hashes as VisualFix. Managed assembly hashes differ, so treat it as a source reproduction rather than a bit-for-bit build.

```powershell
$campaign = 'C:/Users/NTCommander/Documents/Codex/dls-campaign'
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.0.46f1/Editor/Unity.exe'
& "$campaign/build_visualfix_player.ps1" -ProjectPath "$campaign/VisualFix-Inspection-Source" -OutputDirectory "$campaign/Next-Inspection" -UnityExe $unity
& "$campaign/Next-Inspection/DigitalLogicSimulator.exe" -dlsDataPath "$campaign/Inspection-Data" -logFile "$campaign/next-inspection.log"
```

## Verified campaign results

- The inspected player loaded MainTest and the isolated SUBLEQ project, rendered RAM-sync buses and seven-segment values, entered a nested register view, and displayed pause and one-step execution. It selected the native backend and used DirectIR readback. The idle SUBLEQ desktop preference showed 9,717 SPS at a 10,000 SPS cap. This window did not run a loaded program.
- Standalone native Buzzer v6 and DOT/RGB v7 were verified separately. See BUILTIN_COMPATIBILITY.md and TEST_RESULTS.md for precise coverage. Keep the companion DLL paired with its host assembly.
- Renderer shutdown was isolated from the simulator. The VisualFix baseline logged 17 automatic ComputeBuffer disposals on exit. The rebuilt shutdown fix displayed RAM-sync and exited with zero such warnings.
- PrimeSieve768, RSA16, PiVM16, PiCruncher, SHA Compact and SHA Fast booted from actual supplied files in the isolated complete SUBLEQ circuit. The development loader read back all 1,024 RAM words and matched six full stock/native checkpoints while observing retirement. These are development diagnostics and preserve the independent qualification restriction.

## Loaded development benchmark

From the conversation workspace, the scratch LoadedSubleq runner accepts an isolated project folder and a real HEX file. Its no-timing path compares full snapshots. Supply an absolute EngineArtifacts directory at build time to select another built DLS revision. Program images remain outside the engineering repository.

```powershell
$runner = 'work/dls-loaded-subleq/LoadedSubleq.csproj'
$image = Join-Path $env:USERPROFILE 'Downloads/PrimeSieve768.hex'
dotnet run --project $runner -c Release --no-build -- work/dls-loaded-subleq/fixture $image
dotnet run --project $runner -c Release --no-build -- work/dls-loaded-subleq/fixture $image --time 81920
```

The timed b6d37fc baseline advanced 228 actual instructions over 81,920 frames in each run. Native median was 10,710.5 SPS and compact managed median was 5,487.8 SPS from three paired runs, both at zero timed managed allocations. Native used one C call per frame with no managed fallback, skips or logical advances. Program completion in DLS, independent qualification and the 100,000 sustained loaded TPS milestone remain open.


## December 11 desktop completion checkpoint

The engineering audio lifecycle is at d563247, following independent Buzzer and display commits b4770c0 and 54fb429. The staged Unity source is at 1d5bb63. Its built player is C:/Users/NTCommander/Documents/Codex/dls-campaign/VisualFix-Complete-Builtins/DigitalLogicSimulator.exe. Use the isolated data argument in the commands above and add -dlsAudioDiagnostics to reproduce the output peak diagnostic.

In actual Unity, BuzzTest used the native backend for every reported completed frame. The output callback reported peak 0.022640, then about 0.013246 after changing pitch. Pause settled to zero while frame 2489 stayed fixed, resume restored the tone, and clearing volume restored zero while frames advanced. Shutdown produced zero ComputeBuffer disposal warnings. The original VisualFix binary and source checkout are retained separately. The full desktop interaction acceptance matrix has remaining rows, including display-memory editing and loaded CPU playback.

Current performance experiments use work/dls-campaign-v7-base (d563247) as their common host and portable DLL baseline. Staged C-only unchanged slot-store elision uses ABI v7. Two isolated route-descriptor prototypes stage comparisons with the same gate evaluations, arrivals and state invariants. Use TEST_RESULTS.md for the measured acceptance decision before publishing one.

## Work-elimination checkpoint

The first retained C change elides only unchanged signal slot stores. It leaves the ABI, ordered deliveries and externally inspectable state intact. Loaded PrimeSieve768 reached 11,587.4 median SPS versus 11,176.0 in the directly paired ABI v7 baseline. See TEST_RESULTS.md for the instrumented profile, representative samples and evidence for rejecting V8.

## Readiness replay checkpoint

The selected portable ABI v10 engine removes routine readiness increments and resets from eligible fixed schedules. Reorder frames perform eager stock readiness. On a fault, the kernel replays only the completed readiness prefix and synchronizes it before throwing. It uses eager processing if a non-reset owner can carry increments across frames or the frame counter has wrapped. The readiness A/B increased loaded PrimeSieve768 from 11,511.0 to 15,963.0 median SPS (+38.93% median paired change) with zero fallback, skips, and stepping allocations. Single-driver tag/identity variants and the direct L0 dirty check remain experimental. See TEST_RESULTS.md for evidence and BUILD instructions above for the separate desktop workspace.

## Deferred arrival checkpoint

The retained ABI v11 portable scalar runtime reached 27,229.2 SPS in the directly paired loaded run, up from 15,873.5 with ABI v10. It keeps every signal delivery and makes single-driver arrival metadata exact on observation. The independent review covered deferred flags, the reorder handoff, fault prefix, wrap, managed observers and the staged DirectIR per-pin projection. The previous Unity player remains available with ABI v7. The ABI v11 Unity integration requires a fresh player build and readback check. The most recent verified engine results are in TEST_RESULTS.md.

## Portable compiler profile checkpoint

Build the optional profiled scalar plugin using the existing release headless directory and the isolated TTA32-DC training copy. The script uses a fresh output directory and leaves the plain scalar build intact.

```powershell
& ./scripts/build_native_profile.ps1 -OutputDirectory $freshOutput -HeadlessDirectory $releaseHeadless -Tta32DcCopy $isolatedTta32Dc
```

On held-out loaded PrimeSieve768, the ABI v11 profile build reached 33,036.3 SPS versus 26,622.9 portable in the same paired series. The verified build artifacts from this run are in work/dls-campaign-v11-profile. The headless long-run command uses the LoadedSubleq readback mode to check the complete circuit against independently derived PrimeSieve output.

## Complete loaded run and optimized desktop

The current verified optimized desktop player is C:/Users/NTCommander/Documents/Codex/dls-campaign/VisualFix-Optimized/DigitalLogicSimulator.exe, built from isolated Unity commit 12ce87b. It bundles the tested ABI v11 portable PGO DLL. The original VisualFix remains preserved separately. In Unity, RAM-sync and its nested register displayed live DirectIR state. Placing a NAND, wiring it to a root input, driving it, and undoing the connection kept the native backend and visual readback active. Shutdown logged zero renderer disposal warnings.

The profiled standalone engine completed 7,500,000 post-start DLS frames on the original complete SUBLEQ circuit copy with PrimeSieve768 loaded. At frame 7,500,320 it reported 20,833 retired instructions and RAM values 0087, 02F9 and 0001 at 00FA–00FC. These match the independent computation of 135 primes, last prime 761 and success. The sampled hardware PC was 00D1, a fetch address within the terminal instruction at 00CF, whose three words are 00F0, 00F0 and 00CF. The run is a development result and program output cross-check. The 100,000 TPS milestone, full SHA-256 circuit execution and comprehensive independent desktop qualification remain open.

## Adaptive dirty schedule

The incremental scalar runtime uses ABI v12 (536 bytes at the native boundary). Watch groups elide ordered schedule operations within completed frames. No simulation frames are skipped or logically advanced. The retained adaptive policy replays ungrouped when an eight-frame sample cannot elide one eighth of the schedule. Reorders invalidate the watches and restart sampling.

The ABI v12 profile build reached 81,775.7 median loaded PrimeSieve768 SPS against 32,608.8 with the ABI v11 PGO in the same paired runs. The 100,000 loaded SPS milestone remains open. Reproduce with the same loader and compiler commands above, using work/dls-campaign-adaptive-profile for the new profile and work/dls-campaign-adaptive-pairs.log for per-run counters. The working desktop identified above remains ABI v11 until a matching ABI v12 player completes desktop checks.

## December 12 preserved player and desktop profiling

The working ABI v12 engine is checkpointed at 0469e6f and its matching Unity source at 2376859. The 132-file player copy was verified file by file with SHA-256. The Unity player and both Git bundles, plus profiled and portable native DLLs, are in C:/Users/NTCommander/Documents/Codex/dls-campaign/Checkpoint-Dec12-v12. The existing VisualFix-Adaptive player remains available.

The matched desktop probe uses the same seed 21, programmer INIT/R sequence, actual HEX files, and ten-frame master half-period as the headless loader. It drives the real circuit in the running Unity player with DirectIR visualization and verifies all 1,024 RAM words at load. The actual desktop and headless final snapshots matched for both programs across three rounds. Read TEST_RESULTS.md for the stage timings and the isolated artifacts in C:/Users/NTCommander/Documents/Codex/dls-campaign/DesktopTrace-Dec12-Results. The absolute-deadline trial and native geometry, fused NAND and agreeing-driver trials are staged separately.

Factorial69 machine code independently reached its terminal loop after 123,190 instructions. All four completion words matched the user's desktop report, and all 25 result words matched independently computed 69!. The matched desktop probe timed early execution windows. The full Factorial69 desktop completion reported by the user belongs to the earlier working player.

## December 12 retained pacing and group geometry

The current ordinary player is C:/Users/NTCommander/Documents/Codex/dls-campaign/VisualFix-PacedGeometry-Dec12/DigitalLogicSimulator.exe, from staged Unity commit 57b5b00. The original desktop player and the ABI v12 checkpoint remain available. The diagnostics-only source is on desktop-diagnostics-dec12 at ce96546, with the matched trace launcher in work/dls-dec12-launch-trace.ps1. Select the DeadlineTrace player there for the optional deadline flag.

The desktop now paces to a running deadline and bounds catch-up to one millisecond. It continues to sample and step once per circuit frame. Dirty group width grows with schedule size on larger circuits. The native ABI and reference simulator are unchanged. Geometry PGO DLL SHA-256 is 519FBC41834B502BF4FFE1F3FB7FF1744541150C2377FB1BF0C35D6B9FDA9FD0. The build validated pause, single step, resume, DirectIR and clean shutdown on the isolated complete SUBLEQ circuit. A loaded 100K desktop run remains open.

## Stable ordered NAND fanout

The selected ABI v12 kernel retains bounded schedule-dependent group sizing and lowers eligible NAND operations. A proven unchanged fanout can omit its route traversal. The native profile is in work/dls-dec12-combined-pgo and hashes to 9DAA023BDBF7AE1A6FCC43F67738CAB800507E2B9ECABBC3017BDA40A445499B. The default native DLL remains portable. The geometry-only desktop player remains the normal verified artifact until the separate desktop full-state and throughput comparisons complete.

Paired headless medians exceeded 100,000 SPS on PrimeSieve768 and Factorial69 at 101,785.6 and 101,391.9 respectively. This is a headless result. Resume actual loaded Unity tests with work/dls-dec12-late-pair.ps1. The matched diagnostic runs preserve 1,024-word initialization, per-frame native memory calls, and compare full final state.

## Stable fanout desktop deployment

The current ordinary desktop player is C:/Users/NTCommander/Documents/Codex/dls-campaign/VisualFix-PacedStable-Dec12/DigitalLogicSimulator.exe, from VisualFix commit 3f4c9fd. The package was compared file by file with the deadline-paced geometry player. Its verified native plugin is the sole changed file. The earlier player, source, and recovery bundles remain available. Diagnostic source b38b6e9 adds a variable warm-up window and can reproduce the actual Unity comparisons with the recorded loader and DLL.

Engine checkpoint 5ef9f85 and the new desktop package have matching ABI v12. Measured desktop throughput after the kernel change was 89,039 TPS on PrimeSieve and 87,156 TPS on Factorial69. A later Factorial69 window reached 84,282 TPS after three million warm-up frames. The headless comparison of that same later state reached 100,753 SPS. The outstanding target is sustained 100K on the desktop, followed by further gains.

## Native memory campaign baseline

Resume from the portable StableFanout engine and ordinary VisualFix player above. The separate instrumentation player in C:/Users/NTCommander/Documents/Codex/dls-campaign/VisualFix-NativeTimingTrace-Dec12 measured 89% of loaded Unity wall time inside C. The access probe and its validated snapshots are in work/dls-dec12-memory-probe. The regional one-route encoding is a scratch trial. Hot/cold schedule and ordered NAND superoperation candidates are isolated for paired measurement.

## Ordered stable NAND pairs

The ABI v12 pair kernel groups adjacent proven-stable NANDs that share a dirty word and replay span. It checks both dirty bits before entering either operation. Active and unproven pairs execute both original operations in order. The desktop trace using this kernel reached 92,585 TPS on PrimeSieve768 and 94,311 TPS on Factorial69, with full state matching the previous player. The trace player is C:/Users/NTCommander/Documents/Codex/dls-campaign/VisualFix-Native-OrderedNandPair-Dec12. The ordinary player remains the preserved StableFanout package until the final native candidate is selected and built.

## Rebuilt ordered-pair desktop

Resume with engine 3117745 and staged Unity source e888252 on visualfix-campaign. The licensed Unity 6000.0.46f1 build is C:/Users/NTCommander/Documents/Codex/dls-campaign/VisualFix-OrderedNand-Dec12/DigitalLogicSimulator.exe. Its DLL is the same ABI v12 PGO binary used in the loaded full-state desktop comparisons. The normal player opened the complete CPU from an isolated copy, lit its displays and wires through DirectIR, paused, executed exactly one visible debugger step, resumed, and shut down cleanly. The previous StableFanout player and original recovery bundles are available.

The loaded desktop target remains open. Use work/dls-dec12-adaptive-runs-delivery.log and work/dls-dec12-proven-write.log to resume from the rejected variants without rerunning them. The unresolved optimization question is whether regional specialization can eliminate more replay work while giving dense activity the original path. Caching of circuit-specific code and independent qualification remain open.

The 819,200-frame Factorial69 trace after three million warm-up frames reached 90,618 desktop TPS with the ordered pairs. Retained and previous native players matched full state. The separated run decoder is rejected. Its no-swap reorder fix is in scratch only. The hot owner layout below is now selected.

## Retained hot route owners

Resume with the ABI v13 hot-owner engine and ordinary Unity source b7c537d. The latest player is C:/Users/NTCommander/Documents/Codex/dls-campaign/VisualFix-HotOwner-Dec12/DigitalLogicSimulator.exe. The matched diagnostic source is 80e70e2. The PGO DLL in work/dls-dec12-hot-owner-pgo hashes to 88809D6E3B4CB785E204344D9E38EA99DD21AF1AF34295B65575A26CE99FDFE9. Use the matching ABI v13 host with this DLL. The full prior ordered-pair player and recovery bundles remain available.

Loaded desktop comparison runs reached 95,300–97,912 TPS on PrimeSieve768 and 95,836–96,217 TPS on Factorial69. The fresh ordinary build passed DirectIR, pause, single-step, resume, isolated NAND placement and shutdown checks. The 100K sustained loaded milestone remains open. Group coverage diagnostics are in work/dls-dec12-group-layout-source. Use the coverage evidence to choose a bounded regional planner before attempting another global schedule encoding.

## ZHT93 Pong

The authentic source is Zhatt's ZHT93 archive. The untouched ZIP, read-only extraction, SHA-256 file manifest, and separate stock, PE and standalone development copies live in work/zht93-acquisition. The release does not grant this fork redistribution rights. Keep the project and ROMs external to the repository and players. [Zhatt's original distribution](https://itch.io/post/13006409)

Open the ZHT93 project and then the chip of the same name. Press R, then C. The saved rate is 10,000 TPS and the clock flips every three simulation ticks. C toggles the clock and X advances it when stopped. W/S and I/K control the paddles. Original program, appearance and audio remain in the circuit.

The matched Unity stock and PE traces used seed 21 and the same keyboard waveform. They matched all sampled RGB buffers at the saved target and uncapped. TEST_RESULTS.md records throughput, floor, latency and variance. The trusted ordinary PE build remains VisualFix-HotOwner-Dec12 unless a later checkpoint below selects a new player. The standalone Dls.Zht93Diagnostics project is a development harness. Independent benchmark registration belongs to the separate qualification suite owner.

### ZHT93 player and next latency work

The ordinary player is C:/Users/NTCommander/Documents/Codex/dls-campaign/VisualFix-ZHT93-Dec12/DigitalLogicSimulator.exe, from Unity source b7c537d and the retained ABI v13 hot-owner DLL. Start the isolated writable local project with work/zht93-acquisition/Launch-ZHT93.ps1. If the screen stays black after R and C, reopen the ZHT93 chip through chip search, then press R and C again. This recovered the final smoke without edits. Keep the archive, all fixtures, player package, and stock diagnostic source separate.

The external fixture handoff is work/zht93-acquisition/ZHT93-PROVENANCE.md. The published development harness source is src/Dls.Zht93Diagnostics. The rejected reorder materialization, static-arrival and gameplay-trained profile trials are preserved under work/zht93-* and documented in TEST_RESULTS.md. Periodic reorder remains the leading measured latency tail. Independent acceptance registration requires the independently maintained suite.

## Retained proved periodic replay

The qualified ordinary player is C:/Users/NTCommander/Documents/Codex/dls-campaign/VisualFix-PeriodicOrder/DigitalLogicSimulator.exe. Its PGO ABI v13 DLL SHA-256 is 38C34FD59AE9809E10F4283E7F2B69AE8DF4269B0CAEFC526390810F40EEB921. The portable DLL is in work/periodic-reorder-fixed-portable and hashes to 01D877FDCC907CABEB5A1DE329AB740AAC058DB0BECCFB94D5B2F48F96CF6566. The previous VisualFix-ZHT93-Dec12 player and the external project archive are preserved.

The periodic path reuses ordinary ordered replay only when the dry readiness walk certifies that stock would make zero scheduling draws and preserve exactly the same order. Arrival PCG draws still occur. Full edit and unproved frames keep the recursive visitor. Both portable and PGO passed the full development suite. Paired ZHT93 Unity median rose to 149,591 TPS and the lowest complete 100 ms window rose to 122,810 TPS. The actual ordinary player ran Pong and passed pause and single-step. The separate loaded desktop trace measured 110,906 TPS PrimeSieve and 108,355 Factorial69 with full final state matching. Start the ordinary build with isolated project data via -dlsDataPath. See TEST_RESULTS.md for trials and trace locations.

Independent ZHT93 registration remains with the qualification suite owner. Work/zht93-acquisition/ZHT93-PROVENANCE.md records the original download, checksum, controls and immutable fixture. The two periodic desktop trace directories add raw tick data and matched seed-21 waveform evidence. The author archive stays external and no independent acceptance definitions were edited.
Unity staging checkpoint 8bb0f34 retains the PGO plugin used by the new ordinary player.

## Adaptive campaign progress

The retained engine remains d5f63f8 and the ordinary Unity player remains VisualFix-PeriodicOrder, source checkpoint 8bb0f34. Start the isolated Pong copy with work/zht93-acquisition/Launch-ZHT93-PeriodicOrder.ps1. The instrumented activity matrix and first adaptive trial are recorded in TEST_RESULTS.md.

The first forward-watch binary is rejected after stock parity and a five-pair floor matrix. The proof removed substantial replay work on active ZHT93 and some on each loaded SUBLEQ image. Dense and feedback workloads regressed despite unchanged replay counts. Work/adaptive-forward-cold-source and work/adaptive-forward-toggle-source isolate the planner into a cold function and allow identical-binary A/B profiling. Neither is selected. Work/adaptive-dense-probe-source and work/adaptive-fixed-arrivals-source stage independent experiments for persistent dense activity and statically marked repeated arrivals. Run the broad gauntlet against the retained DLL. Run full-state and desktop checks only for candidates that pass the performance screen. Independent ZHT93 registration remains pending with its suite owner.


### Adaptive release decision

The three forward-watch build shapes, dense probe backoff and static repeated-arrival classification all remain isolated. TEST_RESULTS.md records the primary paired floors, stock parity where performed and release decisions. Forward-watch correctness passed in standalone and Unity. The strongest active Unity trial reached 164,355 median TPS with all RGB buffers matched, but the repeated clock-stopped and TTA32 floor comparisons prevented promotion. Proved periodic replay remains the release engine.

Resume from the selected Windows player VisualFix-PeriodicOrder and matching ABI v13 checkpoint d5f63f8. The scratch C sources, raw timed matrices, PGO and portable parity logs, Unity diagnostic players and adaptive transition runner are intact. The ready-vector proof and immutable external ZHT93 fixture are retained. Independent suite registration remains with its maintainer.

For the next adaptive cycle, use the activity profile to focus on the thousands of clean paired NAND and single-driver route visits that remain on MEM-256, TTA32-DC and loaded SUBLEQ. Prototype an ordered operation worklist seeded with mandatory operations and deduplicated pending work. Keep work due later in the same tick distinct from earlier operations due next tick. Compare active and clock-stopped Pong and the dense, held and oscillating workload transitions. Use separate layout controls before interpreting a planner optimization's cost. The previous rejected span, run-decoder and compiler-layout variants are documented and ready for targeted comparison.
