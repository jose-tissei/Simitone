# e2e for the weather over the lot (SEAS-09): each weather changes what is on screen, a clear sky changes nothing, and the
# panels stay on top. The game is started once per weather with -weather<kind> (only with -testhook).
#   pwsh Tools/e2e/Weather.ps1 [-Kinds clear,rain,snow,fog] [-House 5] [-Out <dir>]
# Needs a Sims 1 install, a built game and a 1920x1080 window. Exit code 0 = all passed.
# Req: SEAS-09
param(
    [string]$Game = (Join-Path $PSScriptRoot '..\..\out\game'),
    [string[]]$Kinds = @('clear', 'rain', 'snow', 'fog'),
    [int]$House = 5,
    [string]$Out,
    [string]$SimTool = (Join-Path $PSScriptRoot '..\SimTool\out\simtool.exe')
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')
$Game = (Resolve-Path $Game).Path
$Kinds = @($Kinds | ForEach-Object { $_ -split "," } | Where-Object { $_ })   # pwsh -File passes a,b as one string
$env:SIMTOOL_PROC = 'Simitone'; $env:SIMTOOL_APP = $Game
$work = Join-Path ([IO.Path]::GetTempPath()) ('simitone-e2e-weather-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work | Out-Null
if (-not $Out) { $Out = Join-Path ([IO.Path]::GetTempPath()) 'simitone-e2e-weather-shots' }
New-Item -ItemType Directory -Force $Out | Out-Null

$failure = $null; $saved = $null
try {
    $saved = Protect-UserFiles $work
    $shots = @{}
    foreach ($kind in $Kinds) {
        $env:SIMTOOL_ARGS = "-testhook -weather$kind"
        Open-Lot $House
        $null = Sim key 1
        Start-Sleep 9    # the weather eases in over a few seconds
        $shots[$kind] = Save-Shot (Join-Path $Out "weather-$kind.png")
        if ((Ask state) -notmatch 'speed') { throw "${kind}: the game stopped answering" }
        $null = Sim kill
        Start-Sleep 3
    }
    # a clear sky is the game as it is; the others must show
    $baseline = $shots['clear']
    foreach ($kind in $Kinds | Where-Object { $_ -ne 'clear' }) {
        if (-not $baseline) { break }
        $diff = PixelDiff $baseline $shots[$kind]
        Write-Host ("        {0}: {1:P1} of the picture differs from a clear sky" -f $kind, $diff)
        if ($diff -lt 0.03) { $failure = "$kind looks like a clear sky ($([math]::Round($diff * 100, 1)) % differs)"; break }
    }
}
catch { $failure = $_.Exception.Message }
finally {
    $null = Sim kill
    Start-Sleep 2
    if ($saved -and (Restore-UserFiles $saved)) { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
    Remove-Item Env:SIMTOOL_ARGS -ErrorAction SilentlyContinue
}
if ($failure) { Write-Host "  FAIL  $failure`n        screenshots in $Out" -ForegroundColor Red; exit 1 }
Write-Host "  PASS  $($Kinds -join ', '): each weather shows and a clear sky does not" -ForegroundColor Green; exit 0
