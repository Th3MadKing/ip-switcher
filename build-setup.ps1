param([switch]$Preview, [switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$bin = Join-Path $here 'bin'
$dist = Join-Path $here 'dist'
New-Item -ItemType Directory -Force -Path $bin, $dist | Out-Null

if ($NoBuild) {
    if (-not (Test-Path "$bin\IpSwitcher_build.exe")) { throw "bin\IpSwitcher_build.exe is missing; drop -NoBuild" }
} else {
    & (Join-Path $here 'build.ps1') -Out 'IpSwitcher_build.exe'
}

$out = if ($Preview) { 'Setup_preview.exe' } else { 'IPSwitcher-Setup.exe' }
$manifest = if ($Preview) { 'app.manifest' } else { 'setup.manifest' }

$arguments = @(
    '/nologo', '/target:winexe', '/optimize+', '/platform:anycpu',
    "/out:$dist\$out",
    "/win32manifest:$here\$manifest",
    "/win32icon:$here\app.ico",
    "/resource:$bin\IpSwitcher_build.exe,app.exe",
    "/r:$(Join-Path $fw 'System.dll')",
    "/r:$(Join-Path $fw 'System.Core.dll')",
    "/r:$(Join-Path $fw 'System.Windows.Forms.dll')",
    "/r:$(Join-Path $fw 'System.Drawing.dll')",
    (Join-Path $here 'Setup.cs'),
    (Join-Path $here 'AssemblyInfo.cs')
)

& $csc @arguments
if ($LASTEXITCODE -ne 0) { throw "Setup build failed with exit code $LASTEXITCODE" }
Write-Host "Built $dist\$out" -ForegroundColor Green
