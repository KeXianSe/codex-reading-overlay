$ErrorActionPreference = 'Stop'
$version = '1.0.4370.26'
$sha256 = '1C0DACAC84B70109B3FD42F90C53A0BA942ABC3A87590D7A4E0CCD86E4A06CF4'
$pkg = Join-Path $PSScriptRoot "webview2-$version.nupkg"
$dist = Join-Path $PSScriptRoot 'dist'
if (-not (Test-Path -LiteralPath $pkg -PathType Leaf)) {
    $source = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg"
    $temp = "$pkg.$([Guid]::NewGuid().ToString('N')).tmp"
    try {
        Invoke-WebRequest -Uri $source -OutFile $temp -UseBasicParsing -TimeoutSec 180
        if ((Get-FileHash -Algorithm SHA256 -LiteralPath $temp).Hash -ne $sha256) {
            throw 'Downloaded WebView2 package hash mismatch.'
        }
        [IO.File]::Move($temp, $pkg)
    } finally {
        if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Force }
    }
}
if ((Get-FileHash -Algorithm SHA256 -LiteralPath $pkg).Hash -ne $sha256) {
    throw 'Microsoft.Web.WebView2 package hash mismatch.'
}
[void][IO.Directory]::CreateDirectory($dist)
Add-Type -AssemblyName System.IO.Compression.FileSystem
$entries = @{
    'lib/net462/Microsoft.Web.WebView2.Core.dll' = 'Microsoft.Web.WebView2.Core.dll'
    'lib/net462/Microsoft.Web.WebView2.WinForms.dll' = 'Microsoft.Web.WebView2.WinForms.dll'
    'runtimes/win-x64/native/WebView2Loader.dll' = 'WebView2Loader.dll'
    'LICENSE.txt' = 'WebView2-LICENSE.txt'
    'NOTICE.txt' = 'WebView2-NOTICE.txt'
}
$z = [IO.Compression.ZipFile]::OpenRead($pkg)
try {
    foreach ($name in $entries.Keys) {
        $out = Join-Path $dist $entries[$name]
        [IO.Compression.ZipFileExtensions]::ExtractToFile($z.GetEntry($name),$out,$true)
    }
} finally { $z.Dispose() }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe = Join-Path $dist 'Reader.exe'
$opts = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001','/langversion:5',
    '/r:System.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Core.dll',
    "/r:$dist\Microsoft.Web.WebView2.Core.dll","/r:$dist\Microsoft.Web.WebView2.WinForms.dll",
    "/out:$exe")
& $csc @opts (Join-Path $PSScriptRoot 'Viewer.cs')
if ($LASTEXITCODE -ne 0) { throw "Viewer build failed ($LASTEXITCODE)." }
Get-Item -LiteralPath $exe | Select-Object FullName,Length,LastWriteTime
