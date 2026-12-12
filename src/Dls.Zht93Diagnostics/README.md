# Zhatt's ZHT93 Pong development workload

Use the project files linked in [Zhatt's original post](https://itch.io/post/13006409). The external ZIP used in the recorded runs has SHA-256 `7CEF44B88829CDFCCD0627ECE85D19F83D759ACB9A762760BA41C722A6DD9EF2`. Keep the downloaded archive and an untouched extraction separate from player data. Pass the path to a copy of the extracted `ZHT93` directory. The ZIP, its ROMs and its chips are third-party fixture data and are not bundled.

Open the ZHT93 chip, press R to reset, then C to run. C toggles the circuit clock and X advances it while stopped. W/S and I/K are the paddles. The saved project target is 10,000 TPS with three simulator ticks per clock transition.

Build the portable native library with `scripts/build_native.ps1`. Run the Release harness from the repository root with the fixture path in PowerShell.

```powershell
dotnet run --project src/Dls.Zht93Diagnostics -c Release -- verify $fixture 104096 21
dotnet run --project src/Dls.Zht93Diagnostics -c Release -- time $fixture 100000 21 stock 4096
dotnet run --project src/Dls.Zht93Diagnostics -c Release -- time $fixture 100000 21 native 4096
dotnet run --project src/Dls.Zht93Diagnostics -c Release -- waveform - 104096 21
```

The timed runs include the same warm-up, clock period, ROM and input waveform on both engines. They separate step service latency from wall throughput. The 100 ms and 250 ms floors use completed wall windows, and the periodic reorder subgroup uses the frame index modulo 100. The separate verification run compares complete simulation state. The `verify` command also requires active display output for a gameplay-length run. Use `verify-state` for intentionally stalled or startup-only cases.

This is developer tooling. Independent qualification input, assertions, and acceptance criteria remain maintained separately.
