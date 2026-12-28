[CmdletBinding()]
param([switch]$WithViewer)
$ErrorActionPreference = 'Stop'
$bin = Join-Path $PSScriptRoot 'bin'
[void][IO.Directory]::CreateDirectory($bin)
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = 'Overlay.cs','Awakening.cs','Portrait.cs','Flight.cs','Prologue.cs' | ForEach-Object { Join-Path $PSScriptRoot $_ }
foreach ($name in @('ThemeTest','ContrastTest','AnimationTest')) {
    $exe = Join-Path $bin "$name.exe"
    $options = @(
        '/nologo', '/platform:x64', '/target:exe', '/codepage:65001', '/optimize+', '/langversion:5',
        '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
        "/out:$exe", "/main:$name"
    )
    & $csc @options @sources (Join-Path $PSScriptRoot "tests\$name.cs")
    if ($LASTEXITCODE -ne 0) { throw "$name build failed." }
    & $exe
    if ($LASTEXITCODE -ne 0) { throw "$name failed." }
    Write-Host "$name passed."
}
if ($WithViewer) {
    $reader = Join-Path $bin 'reader\Reader.exe'
    if (-not (Test-Path -LiteralPath $reader)) { throw 'Run .\build.ps1 first.' }
    # Piping to Out-Host makes PowerShell wait for the GUI process and print its JSON result.
    & $reader --test | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Reader test failed ($LASTEXITCODE)." }
    Write-Host 'Reader test passed.'
}
