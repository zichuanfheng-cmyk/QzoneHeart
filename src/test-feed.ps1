$ErrorActionPreference = 'Stop'
$edge = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft\Edge\Application\msedge.exe'
$work = Join-Path (Split-Path -Parent $PSScriptRoot) 'build'
$null = New-Item -ItemType Directory -Force -Path $work
$dir = Join-Path $work ('feed-test-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $dir
$profile = Join-Path $dir 'profile'
$case = Join-Path $dir 'test.html'
$out = Join-Path $dir 'result.html'
$errFile = Join-Path $dir 'stderr.log'
$template = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'test-feed.html'))
$code = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'feed.js'))
[IO.File]::WriteAllText($case, $template.Replace('/*FEED_JS*/',$code))
$flags = @('--headless=new','--disable-background-networking','--disable-extensions','--disable-component-update',
    '--no-first-run','--no-default-browser-check','--disable-sync','--host-resolver-rules="MAP * ~NOTFOUND"',
    ('--user-data-dir="' + $profile + '"'),'--dump-dom',([System.Uri]::new($case).AbsoluteUri))
$proc = Start-Process -FilePath $edge -ArgumentList $flags -RedirectStandardOutput $out -RedirectStandardError $errFile -WindowStyle Hidden -PassThru
if (!$proc.WaitForExit(30000)) { throw "Edge test timed out. See $errFile" }
$proc.WaitForExit()
for ($i=0; $i -lt 40; $i++) {
    try { if ([IO.File]::ReadAllText($out).Length -gt 0) { break } } catch [IO.IOException] { }
    Start-Sleep -Milliseconds 100
}
$result = [IO.File]::ReadAllText($out)
$message = [regex]::Match($result,'<pre id="result">([^<]*)</pre>').Groups[1].Value
if ($message -notmatch '^PASS \d+ checks$') { throw "Feed test failed: $message. See $out and $errFile" }
Write-Output $message
