# e2e for the built-in test input (T5, HOOK-01/02): the source build has no pipe without -testhook,
# and with it simtool's ping, mouse and keys drive the game.
#   pwsh Tools/e2e/TestHook.ps1 [-Game out\game] [-SimTool Tools\SimTool\out\simtool.exe]
# Needs a Sims 1 install and a 1920x1080 window (the neighbourhood click points assume it). Exit code 0 = all passed.
# Req: HOOK-01, HOOK-02
param(
    [string]$Game = (Join-Path $PSScriptRoot '..\..\out\game'),
    [string]$SimTool = (Join-Path $PSScriptRoot '..\SimTool\out\simtool.exe')
)
$ErrorActionPreference = 'Stop'
$Game = (Resolve-Path $Game).Path
if (-not (Test-Path (Join-Path $Game 'Simitone.exe'))) { Write-Host "SKIPPED: no source build at $Game (run pwsh Tools/build.ps1)"; exit 2 }

$env:SIMTOOL_PROC = 'Simitone'
$env:SIMTOOL_APP = $Game
$failures = New-Object System.Collections.Generic.List[string]
function Check([string]$name, [bool]$ok, [string]$why = '') {
    if ($ok) { Write-Host "  PASS  $name" -ForegroundColor Green } else { $failures.Add("$name - $why"); Write-Host "  FAIL  $name - $why" -ForegroundColor Red }
}
function St { $s = & $SimTool state 2>&1; return ($s -join ' ') }
# Test-Path cannot see named pipes; list them instead
function PipeExists { [bool]([IO.Directory]::GetFiles('\\.\pipe\') | Where-Object { $_ -like '*\simitone-test' }) }

try {
    Write-Host "`n== without -testhook"
    $env:SIMTOOL_ARGS = '-background'   # behind the player's windows, as with -testhook, but without the pipe
    & $SimTool launch | Out-Null
    Check 'game starts without the flag' ($LASTEXITCODE -eq 0)
    Start-Sleep 3
    Check 'no pipe without -testhook (HOOK-02)' (-not (PipeExists))
    & $SimTool ping 2>&1 | Out-Null
    Check 'simtool cannot reach it' ($LASTEXITCODE -ne 0)

    Write-Host "`n== with -testhook"
    $env:SIMTOOL_ARGS = '-testhook'
    & $SimTool launch | Out-Null
    Check 'game starts with the flag' ($LASTEXITCODE -eq 0)
    Check 'pipe exists' (PipeExists)
    $ping = (& $SimTool ping) -join ' '
    Check 'ping answers (HOOK-01)' ($ping -match '^ok enabled=') $ping
    $st = (& $SimTool status) -join ' '
    Check 'window is 1920x1080 (click points assume it)' ($st -match 'client=1920x1080') $st

    # mouse: the same clicks a player makes to enter the Newbie lot from the neighbourhood
    & $SimTool until 120 '^[0-9 ]*$' families | Out-Null
    Start-Sleep 3
    & $SimTool click 1295 460 | Out-Null; Start-Sleep 2
    & $SimTool click 360 812 | Out-Null
    & $SimTool until 120 'sims=[1-9]' lotinfo | Out-Null
    Check 'mouse clicks enter the lot (HOOK-01)' ($LASTEXITCODE -eq 0) (St)
    & $SimTool autodialog on 1 | Out-Null
    & $SimTool until 30 '"blockedBy":null' state | Out-Null

    # keys: 3 = fastest speed (multiplier 10), P = pause (TS1GameScreen.ChangeSpeedTo)
    & $SimTool key 3 | Out-Null
    & $SimTool until 10 '"speed":10' state | Out-Null
    Check 'key 3 sets the fastest speed (HOOK-01)' ($LASTEXITCODE -eq 0) (St)
    & $SimTool autodialog on 0 | Out-Null
    & $SimTool key P | Out-Null
    & $SimTool until 10 '"speed":0' state | Out-Null
    Check 'key P pauses (HOOK-01)' ($LASTEXITCODE -eq 0) (St)
}
finally {
    & $SimTool kill | Out-Null
    Remove-Item Env:SIMTOOL_ARGS -ErrorAction SilentlyContinue
}

Write-Host ""
if ($failures.Count) { Write-Host "$($failures.Count) failed" -ForegroundColor Red; $failures | ForEach-Object { Write-Host "  $_" }; exit 1 }
Write-Host "all passed" -ForegroundColor Green; exit 0
