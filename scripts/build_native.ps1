param(
    [string] $OutputDirectory = (Join-Path $PSScriptRoot '..\build\native'),
    [switch] $Zen3
)
$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot '..\native\dls_sim_native.c'
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$output = Join-Path $OutputDirectory 'dls_sim_native.dll'
$targetFlags = if ($Zen3) {
    @('-DDLS_ZEN3_BUILD', '-march=znver3', '-mavx2', '-mbmi', '-mbmi2', '-mpopcnt')
} else {
    @('-march=x86-64', '-mtune=znver3', '-fno-tree-vectorize', '-fno-tree-slp-vectorize')
}
& gcc -std=c11 -O3 @targetFlags -Wall -Wextra -Werror -shared $source -o $output
if ($LASTEXITCODE -ne 0) { throw "Native build failed ($LASTEXITCODE)." }
Get-Item -LiteralPath $output
# Build the qualified three-way keyed evaluator with its original PGO inputs.
$stage = Join-Path $OutputDirectory ([guid]::NewGuid().ToString())
& python (Join-Path $PSScriptRoot '..\Endgame\build.py') fused8 $stage
if ($LASTEXITCODE -ne 0) { throw "Keyed build failed ($LASTEXITCODE)." }
Copy-Item -LiteralPath (Join-Path $stage 'dls_sim_keyed.dll') -Destination $OutputDirectory
Get-Item -LiteralPath (Join-Path $OutputDirectory 'dls_sim_keyed.dll')
