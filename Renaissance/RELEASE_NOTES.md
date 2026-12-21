# Performance Renaissance · Windows x64 release candidate

This candidate preserves the editor, project format, signed frame behavior and existing controls. Empty workspaces now suspend automatically without a pause banner. Manual pause still applies when components are added. Keyboard-heavy simulation uses a separate evaluator and unchanged player inputs no longer require scanning the full root pin array every tick.

Matched rendered tests with a keyboard driver averaged 372,589 active ThermalFlow TPS (+27.6%) and 338,655 Hydro32 TPS (+27.9%). Retired packet throughput rose comparably. No 400k tier is claimed. Results vary with the machine, simulator activity and measurement interval.

Four accelerated Pong desktop crossings passed with matching deterministic observations. The previous long Hydro32 session was interrupted. See [measurements](RESULTS.md) for the revised criterion, clean-player tests and limitations, and [floor analysis](FLOORS.md) for variable memory results.

Extract Windows.zip into a new directory and launch DigitalLogicSimulator.exe. Keep all four native plugins together. To roll back, close the player and launch the preserved Emergency-Stabilization installation or extract the separate v1.1.0 archive in a fresh directory. Never overlay the two packages. Keep project backups before switching builds.

Based on Sebastian Lague’s Digital Logic Sim 2.1.6. The original MIT license and attribution are preserved.
