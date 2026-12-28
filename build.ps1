[CmdletBinding()]
param(
    [string]$Wallpaper,
    [switch]$Portrait,
    [switch]$OverlayOnly
)
$ErrorActionPreference = 'Stop'
$bin = Join-Path $PSScriptRoot 'bin'
$reader = Join-Path $bin 'reader'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
[void][IO.Directory]::CreateDirectory($bin)
$options = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001', '/langversion:5',
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
    "/out:$bin\Overlay.exe"
)
if ($Portrait -and -not $Wallpaper) { throw 'Specify -Wallpaper with the matching portrait PNG.' }
if ($Wallpaper) {
    $file = Get-Item -LiteralPath $Wallpaper -ErrorAction Stop
    if ($file.PSIsContainer -or $file.Extension -ne '.png' -or $file.FullName.Contains(',')) {
        throw 'Specify a PNG image with no commas in the path.'
    }
    if ($Portrait) {
        Add-Type -AssemblyName System.Drawing
        $picture = [System.Drawing.Image]::FromFile($file.FullName)
        try {
            if ($picture.Width -ne 1586 -or $picture.Height -ne 992) {
                throw 'The portrait animation requires the original 1586 x 992 composition.'
            }
        } finally { $picture.Dispose() }
        $options += '/define:PORTRAIT'
    }
    $options += "/resource:$($file.FullName),wallpaper.png"
}
& $csc @options (Join-Path $PSScriptRoot 'Overlay.cs') (Join-Path $PSScriptRoot 'Awakening.cs')
if ($LASTEXITCODE -ne 0) { throw 'Overlay build failed.' }
Write-Host "Built $bin\Overlay.exe"
if ($OverlayOnly) { return }

& (Join-Path $PSScriptRoot 'viewer\build.ps1')
Push-Location -LiteralPath (Join-Path $PSScriptRoot 'assets')
try {
    & npm.cmd ci --no-fund --no-audit --ignore-scripts
    if ($LASTEXITCODE -ne 0) { throw 'npm ci failed.' }
    & node.exe build.cjs
    if ($LASTEXITCODE -ne 0) { throw 'Asset build failed.' }
} finally { Pop-Location }

[void][IO.Directory]::CreateDirectory($reader)
foreach ($dir in @('viewer\dist', 'assets\dist')) {
    Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $dir) |
        Copy-Item -Destination $reader -Recurse -Force
}
foreach ($file in @('index.html', 'reader.js', 'reader.css')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "viewer\$file") -Destination $reader -Force
}
Write-Host "Built $reader\Reader.exe"
