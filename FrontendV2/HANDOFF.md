# Frontend Optimization V2 engineering handoff

Prepared locally for v1.3.0. Do not publish, push or tag without a separate instruction. The previously published v1.2.0 and its installation are unchanged. Checkpoint.txt in the delivery directory identifies the final documentation commit. Source.bundle contains the branch campaign/frontend-optimization-v2 and the v1.2.0 tag.

## Runtime checkpoints

- 241ffc6 is the v1.2.0 reference.
- 8b8a3a7 binds visual pins once per layout.
- 1c6ed03 reuses pacing timestamps and simplifies bridge updates under the existing lock. The production player corresponds to this runtime revision. Subsequent changes are documentation and measured data.

The clean Windows build uses the original wire code and all four original native plugins. Keep the pin plan local to the simulation consumer. Any future code that mutates the editor element list must invalidate the plan. Any new access to the pending memory queue must take the bridge lock. Do not reuse the rejected wire projection. It changed an exact hit-test distance. Do not resurrect the discarded pacing shortcut based on peak rates.

## Evidence and limits

The [results](RESULTS.md), [profiling](PROFILING.md), [floor analysis](FLOORS.md), [qualification](QUALIFICATION.md) and [reproduction instructions](REPRODUCE.md) describe the final build. The application comparisons use the final0 through final5 folders, excluding profileX. Older paired folders include an unshipped wire variant. The wider, compute and long folders cover synthetic, memory, editor and SUBLEQ tests. For the boundary comparisons use qa0P, qa0Q, qa0H and qa0A against finalP, finalQ, finalH and finalA. The supplied validation script compares these pairs.

Future profiling should move the final meter snapshot and file write out of every timed frame window. Preserve an explicit elapsed-time boundary and keep recording consecutive worker progress independently. Retain both raw and time-bounded data for memory workloads. If new investigation is warranted, measure worker descheduling, CPU migration and memory traffic on a second machine before attributing the remaining variation to a specific subsystem. Do not infer a universal floor from these runs.

## Distribution

Windows.zip is the player. UnitySource.zip includes source, native build inputs and the four shipping plugins. Preserve Windows.sha256 with the player. The rollback ZIP is the unchanged v1.2.0 Windows archive. Checksums.sha256 covers the delivery files except itself. Internal.zip and Evidence.zip are private working material containing isolated project copies, local paths, developer drivers and historical failures. Keep them and rollback material out of any future consumer download. Review the draft release notes and use the repository-relative links from the appropriate tag when preparing a public description. The README still points to v1.2.0 as the latest published release.
