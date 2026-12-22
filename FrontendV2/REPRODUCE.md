# Reproducing Frontend Optimization V2

Use PowerShell 7, 64-bit Windows, Unity 6000.0.46f1 with Mono, Python 3 and .NET 10. Keep each project, player and data directory separate from existing installations. No original project needs editing.

## Consumer

1. Verify each file in Checksums.sha256 with SHA-256. Extract Windows.zip into an empty directory and verify its 94 files against Windows.sha256. Start DigitalLogicSimulator.exe. The editor uses normal DLS project storage unless you pass -dlsDataPath followed by a separate directory.
2. Roll back by closing the new player and launching the previous installation. Alternatively extract Rollback-v1.2.0.zip into a new folder, verify Rollback-v1.2.0.sha256 and run that player. Save a separate copy of user projects before testing any build.
3. To inspect the complete repository, run `git clone --branch campaign/frontend-optimization-v2 Source.bundle DLS`. The bundle includes the branch history and the v1.2.0 tag. No v1.3.0 tag has been made.

## Building

Extract UnitySource.zip to a short path. From that directory run `./build.ps1 . C:/temp/V2Player` with a new output directory. This uses the original production project, package locks and all four qualified native plugins. The native C sources, training profile, native.py and build_keyed.py are included. See the repository’s Renaissance/REPRODUCE.md for retraining with the v1.2.0 internal inputs. Training or rebuilding native code creates a new candidate which requires qualification. The frontend campaign did neither.

Unity writes machine-dependent PE headers, symbol references and module identifiers. Rebuilding does not guarantee a byte-identical player. Our comparison of the core and description assemblies includes the CLR header, IL and metadata streams except #GUID. Native hashes must match. Keep logs and debugging directories outside the consumer package.

## Developer replay

Internal.zip and Evidence.zip are for local engineering use. They include test projects, internal paths, negative experiments and developer instrumentation. Never distribute them with the player. The historical scripts record the work sequence. Run individual steps in the order below instead of replaying old scheduling wrappers.

1. In a fresh short directory extract Internal.zip. Extract the nested v1.2.0 Internal.zip into work, then extract a second copy into work/smoke. Extract v1.2.0 UnitySource.zip into v2/lab and v2/baseline. Use v2 as the working directory. The baseline is frozen. The lab is disposable. The included project inputs are identical to the isolated assets used here. For an engine replay extract the nested Internal.zip to a third directory and run its replay.py with the absolute path to the extracted v1.3 player.
2. Run `dotnet build host/Bench.csproj -c Release`. To reproduce the initial kernel measurement run `python diag.py` then `./lab/build.ps1 "$PWD/lab" "$PWD/base"`. Run `python -c "from trial import run; run('p2','base','thermal','mono1',2703360)"` to export the project root. Run `python match.py` to align root ordering in the standalone copy. The frozen root is also in Evidence.zip under results/p2. Never point the scripts at a user project.
3. For the rendered comparisons run `python qa2.py ref` followed by `./lab/build.ps1 "$PWD/lab" "$PWD/xref"`. Repeat with `python qa2.py visual-bridge-share` and output xopt. Only the lab contains the meter and accelerated-origin code. Run `python final.py`, `python wider.py SMBFRDLT,SMBFRDLT,TLDRFBM,TLDRFBM xref xopt xopt xref`, `python compute.py` and `python stretch.py` sequentially with a free desktop. All paths must be new. The generated dense and ring projects use the editor’s root pin address convention. The original fixtures remain unchanged.
4. Run `python -c "from matrix import execute; [execute('xref','qa0'+c,c) for c in 'PQHA']"` and `python roll.py`. This recreates the control and candidate in fresh folders. The original evidence used qref as the control. The subsequent stimulus fixes affect only SUBLEQ, RAM and the ring. For editor traces, use edits.py with the arm list set to the newly built reference and candidate and the comparison directory set to the reference. The original qref traces are included for comparison. To exercise the live ROM queue, run `python rom.py build` after xopt assembly, build the lab to rom and run `python rom.py queue`.
5. For consumer.py and compare.py select the local paths to your unmodified v1.2 installation and extracted clean build. These scripts reference the original machine layout. Run clean tests separately from developer builds and any hardware-intensive tasks.
6. To analyze collected data directly, extract Evidence.zip into a separate copy of v2 containing the scripts. Run `python validate.py`, `python report.py`, `python lows.py` and `python inspectqa.py`. RUNS.csv and RESULTS.md are written under src/FrontendV2. Numerical results depend on hardware and background load. The exact equality checks do not have a performance tolerance.

For the final ALU-8 reverse pair also run extra.py. For the duration-bounded memory analysis run bounded.py and compare bounded.csv with MEMORY.csv. The raw timing analysis includes final snapshot delays. The report preserves both views. The developer RAM fixture inputs are live drive patterns. The clean memory tests use the unmodified circuits without the developer driver.
