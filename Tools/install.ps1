# Installs the source build beside the existing installs, never over them (BLD-05).
#   pwsh Tools/build.ps1; pwsh Tools/install.ps1 [-Target <dir>] [-NoShortcut]
# -Target must be empty, missing, or an earlier install made by this script (it is mirrored). Saves and settings are
# shared with the other installs (Documents\Simitone); this script does not touch them.
param(
    [string]$Target = (Join-Path $env:USERPROFILE '.t3\projects\the-sims-source\app'),
    [string]$Game = (Join-Path $PSScriptRoot '..\out\game'),
    [switch]$NoShortcut
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path (Join-Path $Game 'Simitone.exe'))) { throw "no build at $Game (run pwsh Tools/build.ps1)" }
$Game = (Resolve-Path $Game).Path
$marker = Join-Path $Target '.simitone-source-install'
if ((Test-Path $Target) -and (Get-ChildItem $Target -Force | Select-Object -First 1) -and -not (Test-Path $marker)) {
    throw "$Target is not empty and was not installed by this script; choose another -Target"
}
if (Get-Process Simitone -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$Target\*" }) { throw "the game in $Target is running; close it first" }
New-Item -ItemType Directory -Force $Target | Out-Null
# marker first: an interrupted copy can be repaired by running the script again
Set-Content $marker "installed from $Game"
robocopy $Game $Target /MIR /XF '.simitone-source-install' /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "copy to $Target failed (robocopy $LASTEXITCODE)" }
if (-not $NoShortcut) {
    $shell = New-Object -ComObject WScript.Shell
    $link = $shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Desktop')) 'Simitone (Source).lnk'))
    $link.TargetPath = Join-Path $Target 'Simitone.exe'
    $link.WorkingDirectory = $Target
    $link.Save()
}
Write-Host "installed to $Target"
exit 0
