$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $csc)) {
    throw 'csc.exe not found (need .NET Framework 4.x).'
}

$src = Join-Path $root 'WslgCursorFix.cs'
$manifest = Join-Path $root 'WslgCursorFix.manifest'
$bin = Join-Path $root 'bin'
New-Item -ItemType Directory -Path $bin -Force | Out-Null

$common = @('/nologo', '/platform:x64', '/r:System.dll', '/r:System.Core.dll', "/win32manifest:$manifest")

& $csc @common '/target:exe' "/out:$(Join-Path $bin 'WslgCursorFix.exe')" $src
if ($LASTEXITCODE -ne 0) { throw "console build failed ($LASTEXITCODE)" }

& $csc @common '/target:winexe' "/out:$(Join-Path $bin 'WslgCursorFixMonitor.exe')" $src
if ($LASTEXITCODE -ne 0) { throw "monitor build failed ($LASTEXITCODE)" }

Write-Host 'Built:'
Write-Host "  $(Join-Path $bin 'WslgCursorFix.exe')"
Write-Host "  $(Join-Path $bin 'WslgCursorFixMonitor.exe')"
