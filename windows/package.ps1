& "$env:windir/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /platform:x64 /r:Microsoft.CSharp.dll Package.cs
if(!$LASTEXITCODE){.\Package.exe}
