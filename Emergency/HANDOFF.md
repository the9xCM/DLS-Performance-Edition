# Emergency stabilization handoff

The demonstrated INT_MAX fallback has been repaired. Use the complete Windows installation at C:/Users/NTCommander/Documents/Codex/dls-campaign/Emergency-Stabilization/DigitalLogicSimulator.exe. Exit any running copy first. Windows.zip is the same clean player. Do not mix DLLs or copy anything from Internal into that installation.

The original Campaign-08-Simulation-Acceleration directory is unchanged. Rollback is a second complete 135-file copy. Launch its DigitalLogicSimulator.exe if a rollback is needed. That version still has the signed-frame defect. No hardware, program or saved project migration is required.

Production code is c07d68543c04054f5f946ba5c0b1dc96d594fe53 on the isolated emergency branch, based on 08421bba970c18bb1464fd965eab2697cece98e5. Source.bundle includes the additional evidence commit and source history. Use git clone -b emergency Source.bundle recovery. UnitySource.zip contains the exact staged production inputs and compiled plugins. No upstream publication or replacement of the prior release was performed.

Read REPORT.md for the causal trace, TEST_RESULTS.md for sample definitions, uncertainty and validation scope, EXPERIMENT_LEDGER.md for rejected trials and REPRODUCE.md for commands. Evidence.zip contains per-frame data, flight records, snapshots and screenshots. Internal contains developer-only Unity builds, diagnostic sources and the standalone regression kit. The original working directory is work/Emergency next to the outputs tree.

The most important regression test checks step counts as well as state. Both defective players produced correct state while falling back for 131,072 measured ticks. A state-only check would miss the defect. Require full native continuity on successful supported steps at both signed transitions and keep the signed stock clock and reorder cadence intact.

The correction is qualified for the identified rollover fault. Ordinary active Hydro32 through a natural multi-hour rollover with a physical keyboard, overnight reliability and universal performance non-regression remain unverified. The active Unity keyboard harness and seeded recorder are separate from the consumer build. No claim is made that all possible long-session stalls have been eliminated.
