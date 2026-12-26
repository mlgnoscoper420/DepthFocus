$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$kin=(Get-ChildItem "$env:windir\Microsoft.NET\assembly\GAC_64\Microsoft.Kinect" -Recurse -Filter Microsoft.Kinect.dll | Select-Object -First 1).FullName
$fx=Split-Path $csc
$refs=Get-ChildItem "$env:windir\System32\WinMetadata\Windows.*.winmd" | ForEach-Object {"/r:"+$_.FullName}
& $csc /r:$fx\System.Runtime.WindowsRuntime.dll /r:$fx\System.Runtime.dll $refs /nologo /platform:x64 /target:library /optimize+ /r:$kin /out:DepthFocus.Windows.dll WindowsAdapter.cs Camera.cs Selection.cs Meter.cs NativeVideo.cs Browser.cs Exposure.cs Brightness.cs Phone.cs Seat.cs Tracking.cs Geometry.cs Preview.cs Focus.cs Studio.cs Watch.cs Card.cs Objects.cs Scene.cs Print.cs Small.cs Uprights.cs Sensitivity.cs Room.cs Portrait.cs Eyes.cs Palm.cs /resource:palm.onnx,palm.onnx /resource:Palm-License.txt,Palm-License.txt Precision.cs CustomAF.cs KinectAF.cs PeakModel.cs /resource:yunet.onnx,yunet.onnx /resource:YuNet-License.txt,YuNet-License.txt
if($LASTEXITCODE -ne 0){throw "Build failed"}
