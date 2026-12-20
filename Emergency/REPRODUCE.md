# Reproduction on Windows x64

Use Python 3.11+, .NET 10 SDK, PowerShell 7 and an interactive Windows desktop with graphics drivers. Use a fresh short directory for each run. Only Windows.zip is the consumer build. Keep the internal tools separate. The supplied scripts use paths relative to work/Emergency, following the original campaign layout. From the delivery folder run the following, choosing a new destination.

~~~powershell
python Internal/prepare.py C:/temp/DLSReplay1
Set-Location C:/temp/DLSReplay1/work/Emergency
dotnet build boundary -c Release
./boundary.ps1
python kernel.py
python parity.py consumer parity "TTA32-SC Programmer Development" TTA32-SC
python run.py
python -c "from run import *;run('recorder','finalReplay',35,2139382800,inputs='WSIKDEUJVVR')"
dotnet build actual -c Release
python hydro.py
dotnet build thermal -c Release
python other.py
python measure.py
python results.py
~~~

- boundary.ps1 expects the old run to fail native continuity after comparing snapshots. Check raw/old-edge.txt for 197 native steps of 418 successful steps. The signed-frame test then expects 7,560 matching snapshots per corrected mode and no native continuity failures. The three modes are worklist requested, automatic and disabled. The regression checks state and counters independently.
- kernel.py uses the shipping qualification CLI, no seeded origin, 131,072 warm-up and 2,147,483,647 measured ticks. Compare runs/billion-*/kernel.txt and the SHA-256 of both kernel.txt.state.json files. The single feedback fixture reaches a steady state. This proves continuity at real counter depth, not the cost of active feedback.
- run.py is the old Unity diagnostic witness. The next command uses the final instrumented build. Both start the counter at 2,139,382,800 on construction, a multiple of 1,800. No ticks between that initialization and the crossing are skipped. Observe run.flight.csv and the old run.trigger.csv. This is an accelerated boundary condition, not replay of 2.14 billion Hydro32 ticks. For the cap test pass target=120000 and for ThermalFlow use keys='combined.keys'. Change the output label on repeats.
- hydro.py runs two equal-work .NET applications with actual release plugins. The counter starts at 2,117,129,400 (see formula in hydro.py for exact origin). The programmer writes the unchanged images. Separate snapshot checks at deployment and two application checkpoints include both display buffers. other.py compares ThermalFlow at shorter checkpoints, verifies cold starts and compares ZHT93. For the full stock suite use dotnet stockTest/Dls.Tests.dll --require-native stockMain. Build memory and reload in Release, then run dotnet memory/bin/Release/net10.0/memory.dll hardware 9 and dotnet reload/bin/Release/net10.0/reload.dll.
- measure.py runs matched Unity players with an equivalent keyboard stimulus overlay in both active arms. Keep the keyboard idle and avoid changing window focus while measuring. Do not install the stimulus assembly in the consumer player. Idle uses the clean players. Results.py also works at the root of the extracted Evidence.zip, which already contains all original measurements. Runs are retained separately as CSV, summary, invocation and screenshot. Test paths in JSON describe the original workspace.
- For normal use launch the clean executable without parameters. An existing process keeps its old code until restarted. Use a copy of the project for a long check, deploy Hydro32 normally, run uncapped and inspect the standard NativeSteps and TotalSteps in the existing Player.log around the signed boundary. Never mix runtime DLL versions.

## Source build

UnitySource.zip contains the exact clean staging inputs. Open the project with Unity 6000.0.46f1, licensed for a Windows Mono x64 build. From the extracted directory run ./build.ps1 . C:/temp/NewPlayer and keep logs and symbol files outside the consumer tree. Plugin digests must agree with release-build.log. No diagnostic defines or runtime toggle are needed. Source.bundle contains branch emergency and prior history. The clean Unity archive includes the actual release DLLs. Rebuilding the primary requires MinGW-w64 GCC with profile support. From work/Emergency, build lab in Release, point DLS08_NATIVE to the extracted Unity native source directory and run python native.py candidate. That command trains on the existing simulator probe before recompiling with profile use. Toolchain changes or a new training run can change binary hashes. No new native build is necessary for reproduction.

The diagnostic Unity inputs are in Internal/DevelopmentOnly.zip under diag. The counted native source is under counted and the actual instrumented plugin is already staged in diag/Assets/Plugins/x86_64. The recorder and oldDiag players are executable developer tools. Use these through run.py. Existing production metrics remain in the original product. Do not merge the diagnostic folder into the consumer source.
## Additional controls

Run python bursts.py for the variable batch suite. Run python repeat.py after building thermal to collect five release-matched active ZHT93 pairs plus the reverse ThermalFlow pair. For active ZHT93 verification use dotnet Gameplay/Dls.Zht93Diagnostics.dll verify ../../outputs/08/ZHT93 104096 21 after repeat.py. Run python controls.py followed by python results.py for the supplemental comparisons. These scripts create fresh result directories. The old/control arms use the very same executable. Preparation pins both .NET harness directories to the corresponding release native plugins. Use a new PowerShell session for each independent command sequence or clear DLS_DEV_ORDERED_WORKLIST after boundary.ps1 to avoid inheriting a forced setting. The scripts in the developer archives are local tools. Audit.py and package.py describe the original workspace and require its full paths and staging trees. They are not needed for the regression runs.
