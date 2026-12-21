param([string]$Out = 'IPSwitcher.exe')
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$bin = Join-Path $here 'bin'
New-Item -ItemType Directory -Force -Path $bin | Out-Null

$ico = Join-Path $here 'app.ico'
if (-not (Test-Path $ico)) {
    & (Join-Path $here 'make-icon.ps1') -Out 'app.ico'
}

$refs = @(
    (Join-Path $fw 'System.dll'),
    (Join-Path $fw 'System.Core.dll'),
    (Join-Path $fw 'System.Xaml.dll'),
    (Join-Path $fw 'System.Windows.Forms.dll'),
    (Join-Path $fw 'System.Drawing.dll'),
    (Join-Path $fw 'Microsoft.CSharp.dll'),
    (Join-Path $fw 'WPF\PresentationFramework.dll'),
    (Join-Path $fw 'WPF\PresentationCore.dll'),
    (Join-Path $fw 'WPF\WindowsBase.dll')
)

$arguments = @(
    '/nologo', '/target:winexe', '/optimize+', '/platform:anycpu',
    "/out:$bin\$Out",
    "/win32manifest:$here\app.manifest",
    "/win32icon:$ico",
    "/resource:$ico,app.ico",
    "/resource:$here\Ui.xaml,IPSwitcher.UI.xaml"
)
foreach ($ref in $refs) { $arguments += "/r:$ref" }
$arguments += (Join-Path $here 'Program.cs')
$arguments += (Join-Path $here 'AppUi.cs')
$arguments += (Join-Path $here 'AssemblyInfo.cs')

& $csc @arguments
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }
Write-Host "Built $bin\$Out" -ForegroundColor Green
