# Digital-Logic-Sim
A minimalistic digital logic simulator, which I created as part of my video series: [Exploring How Computers Work](https://www.youtube.com/playlist?list=PLFt_AvWsXl0dPhqVsKt1Ni_46ARyiCGSq).
<br>You can find the latest builds over [here](https://sebastian.itch.io/digital-logic-sim).<br>

Note: Pull requests are welcome, but please be aware that I'm far more likely to merge performance/ux improvements and bug fixes than new built-in chips or features. I do hope to provide some form of mod support in the future, but don't have any concrete plans for it right now. If you'd like to ask or discuss anything relating to development with me/others, check out [Discussions/Dev](https://github.com/SebLague/Digital-Logic-Sim/discussions/categories/dev).

[![IMAGE ALT TEXT HERE](https://raw.githubusercontent.com/SebLague/Images/master/Exploring%20how%20computers%20work.jpg)](http://www.youtube.com/watch?v=QZwneRb-zqA)

## DLS Performance Edition development

The standalone solution uses the .NET 10 SDK and the .NET Standard 2.1 targeting pack. From the repository root in PowerShell:

```powershell
dotnet build .\src\DlsPerformanceEdition.sln -c Release
dotnet run --project .\src\Dls.Tests -c Release --no-build
dotnet run --project .\src\Dls.Headless -c Release --no-build -- --help
dotnet run --project .\src\Dls.Headless -c Release --no-build -- verify-ir .\TestData\Projects\MainTest ALU-8 205 21
```

The headless CLI reads project data without saving changes. ENGINEERING_STATE.md, TEST_RESULTS.md, and TASK_QUEUE.md record current status, measured results and outstanding work. AGENTS.md governs independent qualification and protected projects.

For performance comparisons, the same headless command accepts a benchmark mode. Switching replays seeded input changes every 64 frames. The default compares the final full snapshots of both backends. A final argument of `ir` or `reference` isolates one process for profiling.

```powershell
dotnet run --project .\src\Dls.Headless -c Release --no-build -- benchmark .\TestData\Projects\MainTest MEM-256 5000 21 switching
```

### Native replay and cache diagnostics

On Windows x64 with MinGW64 GCC, build the default scalar DLL before building the .NET solution. The solution copies the DLL from the default build directory into the host outputs when it exists.

```powershell
.\scripts\build_native.ps1
dotnet build .\src\DlsPerformanceEdition.sln -c Release
dotnet run --project .\src\Dls.Tests -c Release --no-build -- --require-native
dotnet run --project .\src\Dls.Headless -c Release --no-build -- benchmark .\TestData\Projects\MainTest MEM-256 6000 21 switching compare-native
```

Add `-Zen3` to the native build command to compile the CPU-guarded target variant. The default scalar build remains available on other Windows x64 CPUs. Use `dense` to switch inputs every frame. Set `DLS_IR_CACHE_DIRECTORY` to an explicit disposable cache directory when measuring persistent native routing artifacts. The default uses in-memory compilation.
