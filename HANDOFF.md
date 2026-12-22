# Frontend Optimization V2

Continue from [Frontend Optimization V2](FrontendV2/HANDOFF.md). Publication is pending explicit authorization.

# Performance Renaissance update

See the [Performance Renaissance record](Renaissance/HANDOFF.md) for the candidate following v1.1.0. Earlier records below are historical.

# Emergency stabilization update

The current isolated production code is c07d685, based on Campaign 08 (08421bb). The signed-frame native fallback is corrected. See the [current handoff](Emergency/HANDOFF.md), [investigation](Emergency/REPORT.md), [test results and limitations](Emergency/TEST_RESULTS.md), [experiment ledger](Emergency/EXPERIMENT_LEDGER.md) and [external regression kit procedure](Emergency/REPRODUCE.md). Player and evidence files remain separate from this repository.

## Previous record

# Native Replay Kernel Optimization handoff

The qualified implementation is `436799d24e2ba04fceb77b92ae1002cde035cdcc`. The complete release checkpoint is tagged `campaign/native-replay-optimization`. The Windows player is `C:/Users/NTCommander/Documents/Codex/dls-campaign/NativeReplay-Optimization/DigitalLogicSimulator.exe`. The preceding source is `5b7d181b2a86513cf3628652447a964bef321972` at `campaign/feedback-ring-stabilization`. Its player is `C:/Users/NTCommander/Documents/Codex/dls-campaign/FeedbackRing-Stabilization/DigitalLogicSimulator.exe`.

Keep the three x86-64 plugins together. Only the primary changed. Its SHA-256 is `210FC4B4F7EBA61094CF7C2E0AEE68A1C58284F6418D0B112CFE6DA6F52CE13C`. The portable branchless ordered-arrival expression preserves draw count, order, and propagation. The byte-identical compact and adaptive fallback plugins remain in use. The ROM variant did not qualify.

Stock parity, exact Unity RGB and programmed states, and ordinary Windows rendering, pause, single-step, resume, and clean exit passed. Active ZHT93 median reached 192,292 TPS and the paired 100 ms floor gained 1.98%. MEM-256 headless reached 396,431 TPS with a 39.18% paired floor gain. Dense-to-held recovery stayed at 3 ticks P99. The original 24% standalone compact gap followed one host folder in byte-identical controls and reversed-DLL trials. Same-path pinned compact feedback gained 2.63% paired floor. Unpinned tails and isolated lows still vary, and the underlying host-folder mechanism remains unresolved.

`TEST_RESULTS.md` and `EXPERIMENT_LEDGER.md` preserve the full comparisons. Raw paths beginning with `work/` are relative to `C:/Users/NTCommander/Documents/Codex/2026-12-13/files-pasted-by-the-user-continue`. Start with `work/native-replay-status.log`. The isolated source is `work/DLS-Native-Replay`, native artifacts are in `work/native-replay-pgo-arrival`, and ordinary Unity staging is `work/native-replay-ordinary`. The source bundle is in `outputs/NativeReplay-Optimization`.
