$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
Copy-Item ..\target\release\DepthFocus.exe App -Force
Copy-Item DepthFocus.Windows.dll Adapter -Force
Copy-Item Guide.txt Guide -Force
makecab.exe /f pack.ddf
if($LASTEXITCODE){throw "Cannot create cabinet"}
$header=[IO.File]::ReadAllBytes("$PSScriptRoot\Focus.cab")
if([BitConverter]::ToUInt16($header,28) -ne 3 -or ([BitConverter]::ToUInt16($header,30) -band 3)){throw 'Incomplete installer cabinet'}
.\package.ps1
if($LASTEXITCODE){throw "Cannot create installer"}
