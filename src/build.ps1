param([switch]$SelfTest,[string]$Destination)
$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
$out = Join-Path (Split-Path -Parent $project) 'build'
$sdk = Join-Path (Split-Path -Parent $project) 'sdk'
$null = New-Item -ItemType Directory -Force -Path $out
$version = '1.0.4402.50'
$zip = Join-Path (Split-Path -Parent $project) 'webview2.zip'
if (!(Test-Path -LiteralPath "$sdk\lib\net462\Microsoft.Web.WebView2.Core.dll")) {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -UseBasicParsing "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" -OutFile $zip
    if ((Get-FileHash $zip).Hash -ne 'CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B') { throw 'SDK integrity check failed' }
    Expand-Archive -LiteralPath $zip -DestinationPath $sdk -Force
}
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$core = "$sdk\lib\net462\Microsoft.Web.WebView2.Core.dll"
$forms = "$sdk\lib\net462\Microsoft.Web.WebView2.WinForms.dll"
$loader = "$sdk\runtimes\win-x64\native\WebView2Loader.dll"
foreach ($path in @($core,$forms,$loader)) {
    $signature = Get-AuthenticodeSignature -FilePath $path
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notlike 'CN=Microsoft Corporation,*') { throw "Invalid Microsoft signature: $path" }
}
if (!$Destination) { $Destination = Join-Path $out 'QzoneHeart.exe' }
$ico = Join-Path $out 'heart.ico'
if (!(Test-Path -LiteralPath "$project\heart.ico")) {
    Add-Type -AssemblyName System.Drawing
    $bitmap = [System.Drawing.Bitmap]::new(128,128)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $shape = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $shape.AddArc(2,2,60,60,180,90)
    $shape.AddArc(66,2,60,60,270,90)
    $shape.AddArc(66,66,60,60,0,90)
    $shape.AddArc(2,66,60,60,90,90)
    $shape.CloseFigure()
    $brush = [System.Drawing.Drawing2D.LinearGradientBrush]::new([System.Drawing.Rectangle]::new(0,0,128,128),[System.Drawing.Color]::FromArgb(80,117,251),[System.Drawing.Color]::FromArgb(110,59,230),42.0)
    $g.FillPath($brush,$shape)
    $shape.Reset()
    $shape.AddBezier(60,102,52,96,22,76,22,56)
    $shape.AddBezier(22,56,22,34,48,25,60,43)
    $shape.AddBezier(60,43,72,25,98,34,98,56)
    $shape.AddBezier(98,56,98,76,72,94,60,102)
    $g.FillPath([System.Drawing.Brushes]::White,$shape)
    $shape.Reset()
    $shape.AddBezier(96,11,98,25,101,29,116,31)
    $shape.AddBezier(116,31,101,33,98,36,96,51)
    $shape.AddBezier(96,51,94,36,91,33,76,31)
    $shape.AddBezier(76,31,91,29,94,25,96,11)
    $outline = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(95,83,238),8)
    $g.DrawPath($outline,$shape)
    $g.FillPath([System.Drawing.Brushes]::Gold,$shape)
    $stream = [System.IO.MemoryStream]::new()
    $bitmap.Save($stream,[System.Drawing.Imaging.ImageFormat]::Png)
    $writer = [System.IO.BinaryWriter]::new([IO.File]::Create($ico))
    $writer.Write([byte[]]@(0,0,1,0,1,0,128,128,0,0,1,0,32,0))
    $writer.Write([int]$stream.Length)
    $writer.Write([int]22)
    $writer.Write($stream.ToArray())
    $writer.Close()
    foreach ($object in @($g,$bitmap,$shape,$brush,$stream,$outline)) { $object.Dispose() }
} else { $ico = "$project\heart.ico" }
$opts = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001',
    "/win32icon:$ico","/win32manifest:$project\app.manifest","/out:$Destination",
    '/r:System.Web.Extensions.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Net.Http.dll',
    "/r:$core","/r:$forms","/res:$core,Microsoft.Web.WebView2.Core.dll",
    "/res:$forms,Microsoft.Web.WebView2.WinForms.dll","/res:$loader,WebView2Loader.dll",
    "/res:$sdk\LICENSE.txt,LICENSE.txt","/res:$sdk\NOTICE.txt,NOTICE.txt",
    "/res:$project\panel.html,panel.html","/res:$project\feed.js,feed.js",
    "$project\Boot.cs","$project\MainWindow.cs","$project\Session.cs")
if ($SelfTest) { $opts += @('/define:SELFTEST',"$project\SelfTest.cs") }
& $compiler @opts
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
Get-Item -LiteralPath $Destination | Select-Object FullName,Length
