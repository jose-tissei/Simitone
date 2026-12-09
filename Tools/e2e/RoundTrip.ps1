# Save compatibility both ways (T6, BLD-03): old build saves a marker, source build loads it and saves its own,
# old build loads that. The player's UserData and settings are copied first and put back at the end.
#   pwsh Tools/e2e/RoundTrip.ps1 -Old <hooked copy of the played build>
# Markers: Bob's neat points (stored on the Sim) and the Bob -> Betty relationship (stored in the neighbourhood).
# Needs a 1920x1080 window. Exit code 0 = all passed.
# Req: BLD-03
param(
    [Parameter(Mandatory)][string]$Old,
    [string]$Source = (Join-Path $PSScriptRoot '..\..\out\game'),
    [int]$House = 7,
    [int[]]$OldSaveClick = @(660, 286),
    [int[]]$SourceSaveClick = @(524, 986),
    [string]$SimTool = (Join-Path $PSScriptRoot '..\SimTool\out\simtool.exe')
)
$ErrorActionPreference = 'Stop'
$Old = (Resolve-Path $Old).Path
$Source = (Resolve-Path $Source).Path
$failed = 0; $passed = 0
function Check([string]$name, [bool]$ok, [string]$why = '') {
    if ($ok) { $script:passed++; Write-Host "  PASS  $name" -ForegroundColor Green } else { $script:failed++; Write-Host "  FAIL  $name - $why" -ForegroundColor Red }
}
function Sim { & $SimTool @args 2>&1 | Out-Null; return $LASTEXITCODE -eq 0 }
function Ask { (& $SimTool @args 2>&1) -join ' ' }

function Open-Lot([string]$app, [string]$proc, [string]$gameArgs) {
    $env:SIMTOOL_APP = $app; $env:SIMTOOL_PROC = $proc; $env:SIMTOOL_ARGS = $gameArgs
    if (-not (Sim launch)) { throw "could not launch $proc in $app" }
    if (-not (Sim until 120 '^[0-9 ]*$' families)) { throw 'no neighbourhood' }
    $started = $false
    for ($i = 0; $i -lt 60 -and -not $started; $i++) { Start-Sleep -Milliseconds 500; $started = Sim playhouse $House }
    if (-not ($started -and (Sim until 120 'sims=[1-9]' lotinfo))) { throw "house $House did not load: $(Ask lotinfo)" }
    $null = Sim autodialog on 0; $null = Sim speed 0; $null = Sim wait 3
}
function Close-Game { $null = Sim disable; $null = Sim kill; Start-Sleep 3 }
function Set-Markers([int]$neat, [int]$short, [int]$long) {
    $null = Sim persona Bob neat $neat
    $null = Sim setrel Bob Betty $short $long
}
# what the loaded game says about the two markers
function Markers { return @{ persona = (Ask persona Bob); rel = (Ask rel Bob Betty) } }
function Save-Lot([int[]]$at) {
    $file = Join-Path $saveDir ('Houses\House{0:00}.iff' -f $House)
    $was = (Get-Item $file).LastWriteTimeUtc
    $null = Sim key f4; $null = Sim wait 3
    $null = Sim click $at[0] $at[1]; $null = Sim wait 12
    return (Get-Item $file).LastWriteTimeUtc -gt $was
}

$docs = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Simitone'
$saveDir = Join-Path $docs 'UserData'
$work = Join-Path ([IO.Path]::GetTempPath()) ('simitone-roundtrip-' + [Guid]::NewGuid().ToString('N'))
$saveCopy = Join-Path $work 'UserData'
New-Item -ItemType Directory -Force $work | Out-Null
Copy-Item $saveDir $saveCopy -Recurse -Force
$a = (Get-ChildItem $saveDir -Recurse -File).Count; $b = (Get-ChildItem $saveCopy -Recurse -File).Count
if ($a -ne $b) { throw "save backup incomplete ($b of $a files); nothing was started" }
$settings = @{}
foreach ($f in Get-ChildItem $docs -File) { $settings[$f.FullName] = [IO.File]::ReadAllBytes($f.FullName) }

try {
    Write-Host "`n== old build saves"
    Open-Lot $Old 'Simitone.Windows' ''
    Set-Markers 730 31 40
    $m = Markers
    Check 'old: markers set' (($m.persona -match 'neat=730') -and ($m.rel -match '31')) "$($m.persona) | $($m.rel)"
    Check 'old: save written' (Save-Lot $OldSaveClick)
    Close-Game

    Write-Host "`n== source build loads the old save, then saves"
    Open-Lot $Source 'Simitone' ' -testhook'
    $s = Markers
    Check 'old -> source: lot loads with both Sims' ((Ask lotinfo) -match 'sims=2') (Ask lotinfo)
    Check 'old -> source: Sim data matches' ($s.persona -match 'neat=730') $s.persona
    Check 'old -> source: relationship matches' ($s.rel -eq $m.rel) "old '$($m.rel)' source '$($s.rel)'"
    Set-Markers 270 17 55
    $m2 = Markers
    Check 'source: save written' (Save-Lot $SourceSaveClick)
    Close-Game

    Write-Host "`n== old build loads the source save"
    Open-Lot $Old 'Simitone.Windows' ''
    $o = Markers
    Check 'source -> old: lot loads with both Sims' ((Ask lotinfo) -match 'sims=2') (Ask lotinfo)
    Check 'source -> old: Sim data matches' ($o.persona -match 'neat=270') $o.persona
    Check 'source -> old: relationship matches' ($o.rel -eq $m2.rel) "source '$($m2.rel)' old '$($o.rel)'"
    Close-Game
}
catch { Check 'round trip finished' $false $_.Exception.Message }
finally {
    try { Close-Game } catch { Write-Host "simtool failed during cleanup: $($_.Exception.Message)" -ForegroundColor Red }
    # mirror: also removes files the saves added
    robocopy $saveCopy $saveDir /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { Write-Host "SAVE RESTORE FAILED, the copy is kept at $saveCopy" -ForegroundColor Red }
    else { Write-Host 'saved game restored' -ForegroundColor DarkGray; Remove-Item $work -Recurse -Force }
    foreach ($f in $settings.Keys) { [IO.File]::WriteAllBytes($f, $settings[$f]) }
    Remove-Item Env:SIMTOOL_ARGS -ErrorAction SilentlyContinue
}
Write-Host "`n$passed passed, $failed failed"
exit ([int]($failed -gt 0))
