param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][string]$HeadlessDirectory,
    [Parameter(Mandatory)][string]$Tta32DcCopy,
    [string]$RetainedDenseDll,
    [string]$CompactDenseDll,
    [switch]$BuildDensePlugin
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$headless = (Resolve-Path -LiteralPath $HeadlessDirectory).Path
$trainingProject = (Resolve-Path -LiteralPath $Tta32DcCopy).Path
$dense = if ($RetainedDenseDll) { (Resolve-Path -LiteralPath $RetainedDenseDll).Path }
$compact = if ($CompactDenseDll) { (Resolve-Path -LiteralPath $CompactDenseDll).Path }
$output = [IO.Path]::GetFullPath($OutputDirectory)
if ($BuildDensePlugin -and $dense) {
    throw 'Choose either a dense plugin build or an existing dense plugin.'
}
if ($compact -and !$dense) {
    throw 'Supply the adaptive fallback DLL alongside a separate compact evaluator.'
}
if (!(Test-Path -LiteralPath (Join-Path $headless 'Dls.Headless.dll') -PathType Leaf)) {
    throw 'HeadlessDirectory must contain a standalone Release build.'
}
if (Test-Path -LiteralPath $output) {
    throw 'Choose a fresh output directory for the profiled DLL.'
}

New-Item -ItemType Directory -Path $output | Out-Null
Copy-Item -LiteralPath (Join-Path $repo 'native/dls_ir_abi.h') -Destination $output
if ($BuildDensePlugin) {
    # The packaged dense evaluator uses the ABI 13 source pinned by Schedule Compression V2.
    $denseSource = git -C $repo show 'd5f63f8:native/dls_sim_native.c'
    if ($LASTEXITCODE) { throw 'Could not recover the retained dense evaluator source.' }
    $denseSource | Set-Content -Encoding utf8 -LiteralPath (Join-Path $output 'dls_sim_native.c')
    $densePatch = Join-Path $repo 'native/dls_dense_dirty_lookup.patch'
    Push-Location $output
    try {
        git apply --no-index $densePatch
        if ($LASTEXITCODE) { throw 'Could not apply the dense evaluator change.' }
    }
    finally {
        Pop-Location
    }
} else {
    Copy-Item -LiteralPath (Join-Path $repo 'native/dls_sim_native.c'),(Join-Path $repo 'native/dls_scalar_effects.inc') -Destination $output
}
Copy-Item -LiteralPath $headless -Destination (Join-Path $output 'Headless') -Recurse
if ($compact) {
    Copy-Item -LiteralPath $dense -Destination (Join-Path $output 'dls_sim_prior.dll')
    Copy-Item -LiteralPath $dense -Destination (Join-Path $output 'Headless/dls_sim_prior.dll')
}
if ($dense) {
    $denseForHost = if ($compact) { $compact } else { $dense }
    Copy-Item -LiteralPath $denseForHost -Destination (Join-Path $output 'dls_sim_dense.dll')
    Copy-Item -LiteralPath $denseForHost -Destination (Join-Path $output 'Headless/dls_sim_dense.dll')
}

$mainTest = Join-Path $repo 'TestData/Projects/MainTest'
$training = @(
    @{ Project = $trainingProject; Chip = 'TTA32-DC'; Steps = 8192; Pattern = 'steady' },
    @{ Project = $mainTest; Chip = 'ALU-8'; Steps = 30000; Pattern = 'switching' },
    @{ Project = $mainTest; Chip = 'BuzzTest'; Steps = 60000; Pattern = 'switching' }
)
$flags = @('-std=c11','-O3','-march=x86-64','-mtune=znver3','-fno-tree-vectorize','-fno-tree-slp-vectorize',
    '-Wall','-Wextra','-Werror','-shared')

Push-Location $output
try {
    & gcc @flags '-fprofile-generate=profile' 'dls_sim_native.c' -o 'dls_sim_native.dll'
    if ($LASTEXITCODE) { throw 'Failed to compile the instrumented native DLL.' }
    Copy-Item -LiteralPath 'dls_sim_native.dll' -Destination 'Headless/dls_sim_native.dll' -Force

    foreach ($workload in $training) {
        $result = & dotnet 'Headless/Dls.Headless.dll' benchmark $workload.Project $workload.Chip $workload.Steps 113 $workload.Pattern native
        if ($LASTEXITCODE -or -not ($result -match 'native_frames=[1-9][0-9]*')) {
            throw "Native profile training failed for $($workload.Chip)."
        }
    }

    if (!(Get-ChildItem -LiteralPath 'profile' -Filter '*.gcda' -Recurse -File)) {
        throw 'GCC produced no profile data.'
    }
    & gcc @flags '-fprofile-use=profile' '-fprofile-correction' 'dls_sim_native.c' -o 'dls_sim_native.dll'
    if ($LASTEXITCODE) { throw 'Failed to compile the profiled native DLL.' }
    Copy-Item -LiteralPath 'dls_sim_native.dll' -Destination 'Headless/dls_sim_native.dll' -Force
    if ($BuildDensePlugin) {
        Copy-Item -LiteralPath 'dls_sim_native.dll' -Destination 'dls_sim_dense.dll'
        Get-FileHash -LiteralPath 'dls_sim_dense.dll'
    } else {
        Get-FileHash -LiteralPath 'dls_sim_native.dll'
    }
}
finally {
    Pop-Location
}
