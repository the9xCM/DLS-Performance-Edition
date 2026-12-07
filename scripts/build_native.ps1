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
