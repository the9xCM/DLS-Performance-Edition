$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$h='boundary/bin/Release/net10.0'
$env:DLS_DEV_ORDERED_WORKLIST='1'
Copy-Item ../../outputs/08/head/Dls.Core.dll $h -Force
Copy-Item ../../outputs/Emergency/Rollback/DigitalLogicSimulator_Data/Plugins/x86_64/dls_sim*.dll $h -Force
dotnet "$h/Edge.dll" old *> raw/old-edge.txt
if($LASTEXITCODE -ne 1){throw 'Expected loss of native steps'}
Copy-Item src/src/Dls.Tests/bin/Release/net10.0/Dls.Core.dll $h -Force
Copy-Item consumer/DigitalLogicSimulator_Data/Plugins/x86_64/dls_sim*.dll $h -Force
foreach($mode in '1','auto','0'){
 $env:DLS_DEV_ORDERED_WORKLIST=$mode
 dotnet "$h/Edge.dll" *> "raw/new-$mode.txt"
 if($LASTEXITCODE){throw $mode}
}


Remove-Item Env:DLS_DEV_ORDERED_WORKLIST -ErrorAction SilentlyContinue
