# e2e for the installer (T41): it installs the built game into a new folder, brings the player's settings, profiles and
# user lists along, leaves the old install as it was, and the installed game starts and reaches a lot.
#   pwsh Tools/e2e/Install.ps1 [-Game out\game] [-House 7]
# The old install here is a small stand-in (the real one holds gigabytes); the settings are copies of the player's own.
# Needs a Sims 1 install and a built game. Exit code 0 = all passed.
# Req: RET-02, BLD-05
param(
    [string]$Game = (Join-Path $PSScriptRoot '..\..\out\game'),
    [int]$House = 7,
    [string]$SimTool = (Join-Path $PSScriptRoot '..\SimTool\out\simtool.exe')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')
$Game = (Resolve-Path $Game).Path
$failures = New-Object System.Collections.Generic.List[string]
function Check([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { Write-Host "  PASS  $name" -ForegroundColor Green }
    else { $failures.Add($name); Write-Host "  FAIL  $name $detail" -ForegroundColor Red }
}
function Manifest([string]$dir) {
    (Get-ChildItem $dir -Recurse -File | Sort-Object FullName | ForEach-Object { "$($_.FullName.Substring($dir.Length)) $((Get-FileHash $_.FullName).Hash)" }) -join "`n"
}

$work = Join-Path ([IO.Path]::GetTempPath()) ('simitone-e2e-install-' + [guid]::NewGuid().ToString('N'))
$target = Join-Path $work 'app'
$old = Join-Path $work 'old'
$settings = Join-Path $work 'settings'
New-Item -ItemType Directory -Force $settings, (Join-Path $old 'Content'), (Join-Path $old 'laya\hf') | Out-Null
Set-Content (Join-Path $old 'Simitone.Windows.exe') 'old build'
Set-Content (Join-Path $old 'Content\spritecards.txt') 'radio'
Set-Content (Join-Path $old 'laya\hf\model.bin') 'weights'
$docs = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Simitone'
Get-ChildItem $docs -File | Where-Object Extension -ne '.log' | Copy-Item -Destination $settings
# at least one of each kind, also on a machine where the game was never set up
foreach ($f in 'config.ini', 'conversations.profile', 'spritecards.user.txt') {
    if (-not (Test-Path (Join-Path $settings $f))) { Set-Content (Join-Path $settings $f) 'on' }
}
$saved = $null
try {
    $before = Manifest $old
    $files = @(Get-ChildItem $settings -File)
    & pwsh -NoProfile -File (Join-Path $PSScriptRoot '..\install.ps1') -Game $Game -Target $target -From $old -SettingsDir $settings -NoShortcut | Out-Host
    Check 'the installer finishes' ($LASTEXITCODE -eq 0)
    $kept = Join-Path $settings 'backup-before-source'
    $differ = @($files | Where-Object { -not (Test-Path (Join-Path $kept $_.Name)) -or (Get-FileHash (Join-Path $kept $_.Name)).Hash -ne (Get-FileHash $_.FullName).Hash })
    Check "config, profiles and user lists are kept ($($files.Count) files)" ($differ.Count -eq 0) "missing: $($differ.Name -join ', ')"
    Check 'the Laya and the object list come along' ((Test-Path (Join-Path $target 'laya\hf\model.bin')) -and (Test-Path (Join-Path $target 'Content\spritecards.txt')))
    Check 'the old install is as it was' ((Manifest $old) -eq $before)

    $env:SIMTOOL_PROC = 'Simitone'; $env:SIMTOOL_APP = $target; $env:SIMTOOL_ARGS = '-testhook'
    $log = Join-Path $docs 'mods.log'
    $seen = if (Test-Path $log) { @(Get-Content $log).Count } else { 0 }
    $saved = Protect-UserFiles $work
    Open-Lot $House
    Check 'the installed game loads a lot' $true
    $lines = if (Test-Path $log) { @(Get-Content $log | Select-Object -Skip $seen) } else { @() }
    $bad = @($lines | Where-Object { $_ -match 'fault|exception' })
    Check 'no module fault' ($bad.Count -eq 0) ($bad -join "`n")
}
catch { $failures.Add('run'); Write-Host "  FAIL  $_" -ForegroundColor Red }
finally {
    $null = Sim kill
    Start-Sleep -Seconds 2
    $restored = if ($saved) { Restore-UserFiles $saved } else { $true }
    if (-not $restored) { $failures.Add('save restore') }
    else { try { [IO.Directory]::Delete($work, $true) } catch { Write-Host "left $work behind: $_" -ForegroundColor DarkGray } }
}
if ($failures.Count) { Write-Host "$($failures.Count) failed: $($failures -join ', ')" -ForegroundColor Red; exit 1 }
Write-Host 'all passed'
exit 0
