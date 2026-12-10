# e2e for fault isolation (T13): a module that throws is switched off, logged and shown, and the game keeps running.
#   pwsh Tools/e2e/Fault.ps1 [-Game out\game] [-Out dir]
# Needs a Sims 1 install and a built game. Exit code 0 = all passed.
# Req: HOST-03
param(
    [string]$Game = (Join-Path $PSScriptRoot '..\..\out\game'),
    [string]$Out = (Join-Path ([IO.Path]::GetTempPath()) 'simitone-e2e-fault'),
    [string]$SimTool = (Join-Path $PSScriptRoot '..\SimTool\out\simtool.exe')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')
$Game = (Resolve-Path $Game).Path
New-Item -ItemType Directory -Force $Out | Out-Null
$env:SIMTOOL_PROC = 'Simitone'; $env:SIMTOOL_APP = $Game; $env:SIMTOOL_ARGS = '-testhook -testfault'
$failures = New-Object System.Collections.Generic.List[string]
function Check([string]$name, [bool]$ok, [string]$why = '') {
    if ($ok) { Write-Host "  PASS  $name" -ForegroundColor Green } else { $failures.Add("$name - $why"); Write-Host "  FAIL  $name - $why" -ForegroundColor Red }
}

# the deliberate fault must not stay in the player's mods.log
$log = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Simitone\mods.log'
$before = if (Test-Path $log) { [IO.File]::ReadAllBytes($log) } else { $null }
try {
    Check 'game starts with a failing module' (Sim launch)
    Check 'the neighbourhood is reached' (Sim until 120 '^[0-9 ]*$' families)
    Check 'the notice is on screen' (Sim until 30 'UIMobileAlert=1' uiopen UIMobileAlert) (Ask uiopen UIMobileAlert)
    $null = Sim shot (Join-Path $Out 'notice.png')
    $new = if (Test-Path $log) { Get-Content $log -Raw } else { '' }
    Check 'the log names the module and the error' ($new -match 'ModHost fault: module testfault' -and $new -match 'test fault') $log
    # the text of the button under the pointer stays dark on its light face (T34)
    $null = Sim move 960 605; $null = Sim wait 10
    $hover = Join-Path $Out 'notice-hover.png'
    $null = Sim shot $hover
    Add-Type -AssemblyName System.Drawing
    $shot = [System.Drawing.Bitmap]::new($hover)
    $dark = 0
    foreach ($x in 915..1005) { foreach ($y in 585..625) { if ($shot.GetPixel($x, $y).GetBrightness() -lt 0.35) { $dark++ } } }
    $shot.Dispose()
    Check 'the hovered button keeps readable text' ($dark -gt 200) "$dark dark pixels in the label"
    Start-Sleep 3
    $status = Ask status
    Check 'the game keeps running' ($status -match 'responding=True') $status
}
finally {
    $null = Sim kill
    Start-Sleep 2
    if ($null -ne $before) { [IO.File]::WriteAllBytes($log, $before) } elseif (Test-Path $log) { Remove-Item -LiteralPath $log -Force }
    Remove-Item Env:SIMTOOL_ARGS -ErrorAction SilentlyContinue
}
if ($failures.Count) { Write-Host "$($failures.Count) failed" -ForegroundColor Red; exit 1 }
Write-Host "all passed (screenshot in $Out)" -ForegroundColor Green; exit 0
