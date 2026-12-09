# Builds everything into dist\: runs the tests, publishes the single-file exe, makes the installer and its SHA256.
# Used as is by the release workflow (.github/workflows/release.yml), so a local build and a release run the same steps.
# Usage (from the repo root):  powershell -ExecutionPolicy Bypass -File build.ps1 [-SelfTest] [-InstallInnoSetup]
#   -SelfTest          after publishing, run "PeekFPS.exe --selftest" (asks for admin through UAC), print its
#                      report and stop if any check failed. Off by default because it needs that UAC approval.
#   -InstallInnoSetup  install Inno Setup 6 with Chocolatey when it is missing (the release workflow uses this).
param([switch]$SelfTest, [switch]$InstallInnoSetup)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$version = ([xml](Get-Content src\FPSMonitor\FPSMonitor.csproj)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
function Find-Iscc {
    @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
        Where-Object { Test-Path $_ } | Select-Object -First 1
}
$iscc = Find-Iscc
if (-not $iscc -and $InstallInnoSetup) {
    choco install innosetup -y --no-progress
    if ($LASTEXITCODE) { throw 'choco install innosetup failed' }
    $iscc = Find-Iscc
}
if (-not $iscc) { throw 'Inno Setup 6 not found. Install it from https://jrsoftware.org/isdl.php' }

dotnet test
if ($LASTEXITCODE) { throw 'Tests failed' }

# No EnableCompressionInSingleFile: it unpacks every assembly into RAM (~290 MB vs ~160 MB).
if (Test-Path publish) {
    # A running PeekFPS.exe from publish\ locks the folder; publish would fail later with a less clear error.
    try { Remove-Item -Recurse -Force publish } catch { throw 'PeekFPS açık; kapatıp tekrar deneyin' }
}
dotnet publish src\FPSMonitor -c Release -r win-x64 --self-contained -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publish
if ($LASTEXITCODE) { throw 'Publish failed' }
# The start-with-Windows launcher (HKCU Run -> on-demand scheduled task), a few KB of .NET Framework 4.8.
dotnet build src\PeekFPSStart -c Release "-p:Version=$version" -o publish
if ($LASTEXITCODE) { throw 'Launcher build failed' }

if ($SelfTest) {
    $report = "$env:APPDATA\PeekFPS\selftest.txt"
    Remove-Item $report -ErrorAction SilentlyContinue
    # The exe's manifest requires admin, so this shows a UAC prompt; exit code = number of failed checks.
    $p = Start-Process publish\PeekFPS.exe -ArgumentList '--selftest' -Verb RunAs -Wait -PassThru
    if (Test-Path $report) { Get-Content $report -Encoding UTF8 | Write-Host } else { throw "Self-test wrote no report ($report)" }
    if ($p.ExitCode -ne 0) { throw "Self-test: $($p.ExitCode) check(s) failed" }
}

& $iscc /Q "/DAppVer=$version" installer\FPSMonitor.iss
if ($LASTEXITCODE) { throw 'Installer build failed' }

$setup = "dist\PeekFPS-Setup-$version.exe"
$hash = (Get-FileHash $setup).Hash
"$hash  PeekFPS-Setup-$version.exe" | Set-Content "$setup.sha256" -Encoding ASCII
Write-Host $setup
Write-Host "SHA256 $hash"
