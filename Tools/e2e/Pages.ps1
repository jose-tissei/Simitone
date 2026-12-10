# e2e for the page host (T17): a test page opens every time, pauses the game, gives the speed back, and does not survive
# its lot. The Options button (F4) opens and closes it.
#   pwsh Tools/e2e/Pages.ps1 [-Game out\game] [-House 7] [-Times 50]
# Needs a Sims 1 install, a built game and a 1920x1080 window. Exit code 0 = all passed.
# Req: OPT-02, OPT-04
param(
    [string]$Game = (Join-Path $PSScriptRoot '..\..\out\game'),
    [int]$House = 7,
    [int]$Times = 50,
    [string]$SimTool = (Join-Path $PSScriptRoot '..\SimTool\out\simtool.exe')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')
$Game = (Resolve-Path $Game).Path
$env:SIMTOOL_PROC = 'Simitone'; $env:SIMTOOL_APP = $Game; $env:SIMTOOL_ARGS = '-testhook -testpage'
$log = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Simitone\mods.log'
$before = if (Test-Path $log) { [IO.File]::ReadAllBytes($log) } else { $null }

function Assert-Page([int]$count, [string]$when) {
    if (-not (Sim until 5 "TestPageElement=$count$" uiopen TestPageElement)) { throw "${when}: $(Ask uiopen TestPageElement), expected $count" }
}
function Assert-Speed([int]$speed, [string]$when) {
    if (-not (Sim until 5 "`"speed`":$speed\b" state)) { throw "${when}: speed is not ${speed}: $(Ask state)" }
}

$failure = $null; $saved = $null; $opened = 0
$work = Join-Path ([IO.Path]::GetTempPath()) ('simitone-e2e-pages-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work | Out-Null
try {
    $saved = Protect-UserFiles $work
    Open-Lot $House
    $null = Sim autodialog off   # it would keep setting the speed itself
    $null = Sim key 1
    Assert-Speed 1 'before opening'
    for ($i = 1; $i -le $Times; $i++) {
        $null = Sim key f4
        Assert-Page 1 "open $i"
        Assert-Speed 0 "open $i"
        $opened++
        if ($i % 10 -eq 0) {
            # leave the lot with the page still open: it has to be gone, and the next one has to open
            if (-not (Sim playhouse $House)) { throw "could not load the lot again: $(Ask lotinfo)" }
            if (-not (Sim until 120 'sims=[1-9]' lotinfo)) { throw "house $House did not load again" }
            Assert-Page 0 "after loading the lot again (open $i)"
            $null = Sim wait 3; $null = Sim key 1
            Assert-Speed 1 "on the reloaded lot (open $i)"
        } else {
            $null = Sim key f4
            Assert-Page 0 "close $i"
            Assert-Speed 1 "close $i"
        }
    }
}
catch { $failure = "$_"; $null = Sim shot (Join-Path ([IO.Path]::GetTempPath()) 'simitone-e2e-pages-failure.png') }
finally {
    $null = Sim kill
    Start-Sleep 2
    if ($saved -and (Restore-UserFiles $saved)) { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
    if ($null -ne $before) { [IO.File]::WriteAllBytes($log, $before) } elseif (Test-Path $log) { Remove-Item -LiteralPath $log -Force }
    Remove-Item Env:SIMTOOL_ARGS -ErrorAction SilentlyContinue
}
if ($failure) { Write-Host "  FAIL  after $opened of $Times opens: $failure" -ForegroundColor Red; exit 1 }
Write-Host "  PASS  $opened of $Times opens, 5 of them closed by loading the lot again" -ForegroundColor Green; exit 0
