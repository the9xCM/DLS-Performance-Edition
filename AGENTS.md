# AGENTS.md — DLS Performance Edition

This repository is **DLS Performance Edition**, a hardware-aware, compatibility-preserving high-performance fork of Sebastian Lague's **Digital Logic Sim 2.1.6**.

## 1. Repository Provenance & Pinned Baselines
- **Official Upstream Pinned Baseline**: `SebLague/Digital-Logic-Sim` commit `7aeb66ddff44f916ff7fafb043ab4476ef4409fe` (tagged `upstream-dls-2.1.6`, branch `upstream-2.1.6`).
- **License & Attribution**: Original MIT License (`LICENSE`, Copyright (c) 2025 Sebastian Lague) MUST be preserved intact.
- **Reference Fork (untracked local reference only)**: `.references/lucasBertola-DLS` (read-only inspiration; **do not** merge non-stock semantic changes into the default compatibility-preserving backend).

## 2. Hard Invariants (Never Violate)
1. **Strict Stock DLS 2.1.6 Compatibility**:
   - Preserve original circuit semantics: floating signals (`0xFFFF0000` disconnected state, no unrequested random floating-pin noise in the default backend), multi-driver contention (`SimPin.ReceiveInput` ordering & PRNG consumption), propagation, feedback ordering (`StepChipReorder` / `StepChip`), native `dev.RAM-8`, `ROM 256×16`, `CLOCK`, `PULSE`, `DISPLAYRGB`, `DISPLAYDOT`, `LED`, `7-SEGMENT`, `BUZZER`, `BUS-*`, and `KEY` behavior.
   - Bidirectional compatibility with original DLS 2.1.6 JSON project files (`ProjectDescription.json`, `Chips/*.json`, `AppSettings.json`). Never modify existing user projects to accommodate the engine.
   - **No behavioral circuit substitution** (e.g., no LUT/template module replacement like `RUN FAST`) in the default compatibility-preserving backend.
2. **Test Integrity & Workload Protection**:
   - **NEVER** modify original user projects in `AppData/LocalLow/SebastianLague/Digital-Logic-Sim/Projects` (especially `SUBLEQ-16` and `TTA32` variants).
   - **NEVER** author or modify independent qualification/acceptance tests. You may maintain test infrastructure (`Dls.Diagnostics`) and clearly labeled `[DEV DIAGNOSTIC]` tests.
   - **NEVER** use benchmark-specific shortcuts, hardcoded outputs, test-specific circuit edits, or weakened assertions.
3. **Unity / .NET / C# Boundary Rules**:
   - Unity upstream version: `6000.0.46f1` (`.NET Standard 2.1`, C# 9.0, `com.unity.burst` 1.8.x compatible).
   - All shared core code in `Assets/Scripts/Description/` and `Assets/Scripts/Core/` MUST compile under **`netstandard2.1` + `LangVersion 9.0`** with **zero `UnityEngine` dependencies** (save for `#if UNITY_5_3_OR_NEWER` type-conversion shims in `DLS.Description`). Do NOT use .NET 8/10-only APIs (`System.Numerics.BitOperations`, `System.Runtime.Intrinsics`, C# 11+ syntax) in `Assets/Scripts/Core/` or `Assets/Scripts/Description/`.
   - Host CLI/test/benchmark executables under `src/` target `net10.0`.
   - SIMD / intrinsics live in:
     - `native/dls_sim_native.c` (compiled to Windows x64 DLL with `-march=znver3 -mavx2 -mbmi -mbmi2 -mpopcnt`, usable by both `.NET` and Unity P/Invoke), and
     - `Assets/Scripts/Simulation/Burst/` (Unity Burst `1.8.x` HPC# kernels guarded by `#if UNITY_BURST`).

## 3. Repository Layout
- `Assets/Scripts/Description/` — Pure data descriptions & Newtonsoft JSON serialization (`DLS.Description`, `netstandard2.1` / C# 9.0 compatible).
- `Assets/Scripts/Core/` — Engine-agnostic core (`DLS.Core`, `noEngineReferences: true`):
  - `Platform/` — `ILogger`, `IStoragePaths`, `IsolatedStoragePaths`, `IKeyboardStateProvider`, `IRandomSource`, `Pcg32`
  - `Persistence/` — `ChipLibrary`, `BuiltinChipCatalogue`, `BuiltinCollectionCatalogue`, `ProjectLoader`, `ProjectSaver`, `UpgradeHelper`, `SaveUtils`
  - `Simulation/` — `PinState`, `SimAudio`, `ISimulationBackend`, `ISimulationInstance`, `SimulationSnapshot`, `SimulationMetrics`
  - `Simulation/Reference/` — Exact preserved stock DLS 2.1.6 reference simulator (`RefSimulator`, `RefSimChip`, `RefSimPin`, `ReferenceBackend`)
  - `Simulation/IR/` — Compact cache-aware IR (`CircuitIr`, `IrGateHot`, `IrConsumerEdge`, `CircuitIrCompiler`, `IrNativeContext`)
  - `Simulation/Backends/` — `CompactIrManagedBackend`, `NativeAvx2Backend`
- `Assets/Scripts/Simulation/` — Unity-facing simulation facade & `#if UNITY_BURST` kernels (`BurstIrKernel.cs`).
- `Assets/Scripts/Game/`, `Assets/Scripts/Graphics/`, `Assets/Scripts/SaveSystem/` — Unity frontend & adapters.
- `native/` — Native C/x86-64 Zen 3 kernel (`dls_sim_native.c`).
- `src/` — Standalone .NET solution (`DlsPerformanceEdition.sln`):
  - `Dls.Core/` (`netstandard2.1`, `LangVersion 9.0`, compiles `Assets/Scripts/Description` + `Assets/Scripts/Core`)
  - `Dls.Diagnostics/` (`net10.0`, differential verification, snapshot comparison, profiling utilities)
  - `Dls.Headless/` (`net10.0`, CLI runner for headless simulation, differential checks, and SPS benchmarks)
  - `Dls.Tests/` (`net10.0`, `[DEV DIAGNOSTIC]` test suite)
- `scripts/` — Reproducible Windows x64 build, test, and benchmark scripts.

## 4. Essential Commands (Windows PowerShell)
```powershell
# Build native Zen 3 kernel DLL (GCC 16.1.0 -march=znver3)
.\scripts\build_native.ps1

# Build standalone .NET solution (including netstandard2.1 core verification)
dotnet build .\src\DlsPerformanceEdition.sln -c Release

# Run development diagnostics & differential parity suite
dotnet run --project .\src\Dls.Tests\Dls.Tests.csproj -c Release

# Run headless CLI differential / benchmark check (isolated storage)
dotnet run --project .\src\Dls.Headless\Dls.Headless.csproj -c Release -- --help
```

## 5. Continuity Documents (Keep Updated)
- `ENGINEERING_STATE.md` — Current build/runtime state, environment blockers, verified components.
- `DESIGN_DECISIONS.md` — Architectural choices, IR binary layout, semantic invariants.
- `SOURCE_AUDIT.md` — Audit of upstream 2.1.6 & `lucasBertola` fork.
- `OPTIMIZATION_ROADMAP.md` — Phased optimization plan and SPS targets (aspirational).
- `TEST_RESULTS.md` — Measured diagnostic outputs and benchmark logs (facts only).
- `TASK_QUEUE.md` — Ordered next engineering tasks.

## Desktop design and build preservation

- Preserve the upstream DLS interaction model, typography, pixel-art title, colors, geometry, spacing, icons and author attribution. Extend existing Unity controls and UI patterns. Keep branding work out of performance and compatibility changes.
- Inspect the running desktop application when qualifying visual or interaction behavior. Use isolated project data and a separate experimental output directory, preserving the working player and the DirectIR visual synchronization path.
- Review existing DLS interfaces before adding UI. Unslop may inform an audit. Deliberately preserve DLS's established visual language. [Unslop](https://github.com/heydamir/unslop)
