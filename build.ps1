$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$src  = Join-Path $root "src"
$csc  = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$out  = Join-Path $root "TaldoMacro.exe"

if (-not (Test-Path $csc)) {
    $csc = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}

$args = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu",
    "/optimize+",
    "/unsafe",
    "/codepage:65001",
    "/win32manifest:$src\app.manifest",
    "/out:$out",
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Web.Extensions.dll"
)

$icon = Join-Path $src "app.ico"
if (Test-Path $icon) { $args += "/win32icon:$icon" }

$args += @(
    (Join-Path $src "Native.cs"),
    (Join-Path $src "Model.cs"),
    (Join-Path $src "ImageMatch.cs"),
    (Join-Path $src "Dialogs.cs"),
    (Join-Path $src "UpdateChecker.cs"),
    (Join-Path $src "UpdateDialog.cs"),
    (Join-Path $src "LicenseManager.cs"),
    (Join-Path $src "Protection.cs"),
    (Join-Path $src "LicenseForm.cs"),
    (Join-Path $src "MainForm.cs"),
    (Join-Path $src "Program.cs"),
    (Join-Path $src "AssemblyInfo.cs")
)

& $csc $args

if ($LASTEXITCODE -ne 0) { throw "Falha na compilacao (codigo $LASTEXITCODE)" }
Write-Host "Build OK -> $out"
