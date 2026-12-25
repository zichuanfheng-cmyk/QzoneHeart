$ErrorActionPreference = 'Stop'
$out = Join-Path (Split-Path -Parent $PSScriptRoot) 'build'
$null = New-Item -ItemType Directory -Path $out -Force
$exe = Join-Path $out 'SessionTests.exe'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /langversion:5 /codepage:65001 /target:exe "/out:$exe" "$PSScriptRoot\Session.cs" "$PSScriptRoot\SessionTests.cs"
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
& $exe
if ($LASTEXITCODE -ne 0) { throw 'Unit tests failed' }
