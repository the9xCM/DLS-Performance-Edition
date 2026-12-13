# DLS Performance Edition handoff

## Resume point

- The canonical checkout at `C:/Users/NTCommander/.gemini/antigravity/scratch/DLS-Performance-Edition` remains at `3234360`. Its engine equals `d5f63f8`. Preserve its refreshed `HANDOFF.md` and untracked `scripts/build_unity_cli.ps1`. The pinned stock tag is `upstream-dls-2.1.6` at `7aeb66ddff44f916ff7fafb043ab4476ef4409fe`.
- Resume from the isolated checkout `work/DLS-Performance-Edition` or `outputs/DLS-PE-campaign.bundle`. The selected implementation is `f5302c9`, with the native code from `c5fb51d`. The tag `campaign/schedule-compression-v2` includes the final reports and build helper.
- The packaged player is `outputs/Windows/DigitalLogicSimulator.exe`. Keep both DLLs in its x86-64 plugins directory. Adaptive SHA-256 `09E67182E2C3FA19E102E6C8EE13C1C317A70CF1BFA88F84359C8D34D0931D18`. Retained dense SHA-256 `38C34FD59AE9809E10F4283E7F2B69AE8DF4269B0CAEFC526390810F40EEB921`. The previous qualified player is `Documents/Codex/dls-campaign/VisualFix-PeriodicOrder`.

## Execution and qualification

The worklist tracks optional operations by original schedule index. Stateful operations and ordered deliveries always execute. The cursor retains writes that target already-visited indices for the next tick. Full rearm covers changes while watches are disabled. Automatic mode starts at 512 operations, enters after two quiet samples, and reverts after two dense worklist samples. Dense samples cover at most four ticks. The retry budget is 24 samples and can end early after an activity drop. Compact circuits and disabled mode invoke the byte-identical retained evaluator through the original 544-byte ABI. Set `DLS_DEV_ORDERED_WORKLIST=0` for disabled controls and `1` for forced diagnostics. Leave it unset for play.

Stock parity and native audit logs are in `work/direct-stock-parity` and `work/direct-audit`. The ordinary player rendered Pong and passed a separate clean-exit check. Unity measured 167,588 TPS median on active ZHT93, 149,663 on PrimeSieve768 and 151,606 on Factorial69. MEM-256 schedule visits fell from about 4,441 to 334 per tick. Review the ring floor variation and byte-identical control in `TEST_RESULTS.md` before changing the release decision.

Use `work/qualification/run-direct-final.ps1` and the staged Unity 6000.0.46f1 sources for reproduction. Use fresh output paths. The exact PGO pair is in `work/peer-fast-pgo`. Its build uses `work/qualification/build-native.ps1` with `-TrainOrderedWorklist` and `-DenseDll`, and the compiled core in `work/direct-dotnet`. Unity needs access to the installed licensing IPC service. `EXPERIMENT_LEDGER.md` identifies the rejected variants and raw evidence.

## Next investigation

Profile the remaining mandatory operations and ordered arrivals on MEM-256 and RAM-sync. Quantify time in empty worklist words before adding an upper-level bitmap. Keep fault-prefix reconstruction and PCG draws in the stock order. Preserve stock, the previous player, immutable workload fixtures and the independent forward-watch experiment in `work/forward-watch`.
