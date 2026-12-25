$ErrorActionPreference = 'Stop'
$folder = Join-Path (Split-Path -Parent $PSScriptRoot) 'build'
$exe = Join-Path $folder 'QzoneHeart.Test.exe'
& "$PSScriptRoot\build.ps1" -SelfTest -Destination $exe
$report = Join-Path $folder 'result.txt'
Set-Content -LiteralPath $report -Value '' -Encoding ascii
$process = Start-Process -FilePath $exe -WorkingDirectory $folder -WindowStyle Hidden -PassThru
if (!$process.WaitForExit(70000)) {
    $process.Kill()
    throw 'Test timed out'
}
Get-Content -LiteralPath $report -Encoding utf8
if ($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $report -Pattern 'PASS UI tests complete' -Quiet)) {
    throw "UI test failed with exit code $($process.ExitCode)"
}
