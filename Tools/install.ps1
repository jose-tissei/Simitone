# Installs the source build beside the existing installs, never over them (BLD-05), and brings the player's setup along (RET-02).
#   pwsh Tools/build.ps1; pwsh Tools/install.ps1 [-Target <dir>] [-From <old app dir>] [-NoShortcut]
# -Target must be empty, missing, or an earlier install made by this script (it is mirrored).
# Settings, profiles, user lists and saves live in one folder (-SettingsDir, Documents\Simitone) that every install reads,
# so they carry over as they are. The first install keeps a copy of those files in <SettingsDir>\backup-before-source.
# From the old install (-From, only read) come the parts that live inside its folder: the bundled Laya and spritecards.txt.
# Req: RET-02
param(
    [string]$Target = (Join-Path $env:USERPROFILE '.t3\projects\the-sims-source\app'),
    [string]$Game = (Join-Path $PSScriptRoot '..\out\game'),
    [string]$From = (Join-Path $env:USERPROFILE '.t3\projects\the-sims-play\app'),
    [string]$SettingsDir = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Simitone'),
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
# laya and spritecards.txt are not part of a build: the mirror must not delete them
robocopy $Game $Target /MIR /XF '.simitone-source-install' 'spritecards.txt' /XD (Join-Path $Target 'laya') /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "copy to $Target failed (robocopy $LASTEXITCODE)" }
# the player's files, kept once as they were before the first source install
$backup = Join-Path $SettingsDir 'backup-before-source'
if ((Test-Path $SettingsDir) -and -not (Test-Path $backup)) {
    $files = Get-ChildItem $SettingsDir -File | Where-Object Extension -ne '.log'
    if ($files) {
        New-Item -ItemType Directory -Force $backup | Out-Null
        $files | Copy-Item -Destination $backup
        Write-Host "kept a copy of $(@($files).Count) settings files in $backup"
    }
}
# from the old install, only what this one does not have yet
if ($From -and (Test-Path $From)) {
    $laya = Join-Path $From 'laya'
    # the marker is written last, so a copy that was interrupted is finished by the next run
    if ((Test-Path $laya) -and -not (Test-Path (Join-Path $Target 'laya\.copied'))) {
        Write-Host 'copying the bundled Laya (large, a few minutes)'
        robocopy $laya (Join-Path $Target 'laya') /E /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "copy of $laya failed (robocopy $LASTEXITCODE)" }
        Set-Content (Join-Path $Target 'laya\.copied') $laya
    }
    $list = Join-Path $From 'Content\spritecards.txt'
    if ((Test-Path $list) -and -not (Test-Path (Join-Path $Target 'Content\spritecards.txt'))) {
        New-Item -ItemType Directory -Force (Join-Path $Target 'Content') | Out-Null
        Copy-Item $list (Join-Path $Target 'Content\spritecards.txt')
    }
}
if (-not $NoShortcut) {
    $shell = New-Object -ComObject WScript.Shell
    $link = $shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Desktop')) 'Simitone (Source).lnk'))
    $link.TargetPath = Join-Path $Target 'Simitone.exe'
    $link.WorkingDirectory = $Target
    $link.Save()
}
Write-Host "installed to $Target"
exit 0
