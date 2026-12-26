$ErrorActionPreference='Stop'
$directory=Join-Path $PSScriptRoot '../target/release'
$exe=Join-Path $directory 'DepthFocus.exe'
$p=Start-Process -FilePath $exe -WorkingDirectory $directory -ArgumentList '--test' -WindowStyle Hidden -PassThru
if(!$p.WaitForExit(30000)){throw "Simulation timeout"}
if($p.ExitCode){
 $log=Join-Path $directory 'failed.txt'
 if(Test-Path -LiteralPath $log){Get-Content -LiteralPath $log}
 throw "Simulation failed with exit code $($p.ExitCode)"
}
'Windows adapter and Rust integration tests passed'
