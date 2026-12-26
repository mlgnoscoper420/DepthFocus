param([switch]$Installer)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 # Use an existing Cargo installation or the workspace-local toolchain.
 if(!(Get-Command cargo -ErrorAction SilentlyContinue)){
  $local=Join-Path $PSScriptRoot '../../.rust-local'
  if(!(Test-Path "$local/bin/cargo.exe")){throw 'Install a 64-bit Windows Rust toolchain first.'}
  $env:Path=(Resolve-Path "$local/bin").Path+';'+$env:Path
  $env:CARGO_HOME=(Resolve-Path $local).Path+'\cargo-home'
 }
 cargo test --offline --locked
 if($LASTEXITCODE){throw 'Rust tests failed'}
 cargo build --release --offline --locked
 if($LASTEXITCODE){throw 'Rust build failed'}
 Push-Location windows
 try{.\build.ps1}finally{Pop-Location}
 Copy-Item windows/DepthFocus.Windows.dll target/release/ -Force
 Copy-Item windows/Guide.txt target/release/ -Force
 .\windows\test.ps1
 $parts='DepthFocus.exe','DepthFocus.Windows.dll','Guide.txt' | ForEach-Object {Join-Path 'target/release' $_}
 Compress-Archive -LiteralPath $parts -DestinationPath target/DepthFocus-Rust-Portable.zip -Force
 if($Installer){
  Push-Location windows
  try{.\BuildInstaller.ps1}finally{Pop-Location}
  Copy-Item windows/DepthFocus.msi target/DepthFocus-Rust-Setup.msi -Force
 }
} finally {Pop-Location}
