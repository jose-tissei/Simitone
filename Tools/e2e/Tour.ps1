# Parity screenshot tour (T3 reference, T6 comparison): the same steps on any Simitone build, driven by simtool.
#   old (patched v0.8.12):  pwsh Tools/e2e/Tour.ps1 -App <hooked copy of the played build> -Out Tools\e2e\reference
#   source build:           pwsh Tools/e2e/Tour.ps1 -App out\game -Proc Simitone -GameArgs -testhook -Out <dir>
# Writes <Out>\<step>.jpg and <Out>\<Name>.json (the pass list). The player's UserData and settings are copied first and
# put back at the end (the tour saves the lot). Needs a 1920x1080 window. Exit code 0 = all passed.
# Req: BLD-02, BLD-04, TEST-03
param(
    [Parameter(Mandatory)][string]$App,
    [Parameter(Mandatory)][string]$Out,
    [string]$Proc = 'Simitone.Windows',
    [string]$GameArgs = '',
    [string]$Name = 'reference',
    [int]$House = 7,
    [int[]]$SaveClick = @(660, 286),   # the Save button of the Options window (client pixels)
    [string]$SimTool = (Join-Path $PSScriptRoot '..\SimTool\out\simtool.exe')
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$App = (Resolve-Path $App).Path
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$env:SIMTOOL_PROC = $Proc
$env:SIMTOOL_APP = $App
$env:SIMTOOL_ARGS = $GameArgs
$work = Join-Path ([IO.Path]::GetTempPath()) ('simitone-tour-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work | Out-Null

$results = [ordered]@{}
function Check([string]$step, [bool]$ok, [string]$why = '') {
    $results[$step] = $ok
    if ($ok) { Write-Host "  PASS  $step" -ForegroundColor Green } else { Write-Host "  FAIL  $step - $why" -ForegroundColor Red }
}
function Sim { & $SimTool @args 2>&1 | Out-Null; return $LASTEXITCODE -eq 0 }
function Ask { (& $SimTool @args 2>&1) -join ' ' }
function Shot([string]$step) {
    $png = Join-Path $work "$step.png"
    if (-not (Sim shot $png)) { throw "screenshot '$step' failed" }
    $img = [Drawing.Bitmap]::FromFile($png); $small = New-Object Drawing.Bitmap $img, 960, 540
    $small.Save((Join-Path $Out "$step.jpg"), [Drawing.Imaging.ImageFormat]::Jpeg); $small.Dispose(); $img.Dispose()
    return $png
}
# fraction of sampled pixels that differ noticeably between two screenshots
function PixelDiff([string]$a, [string]$b) {
    $x = [Drawing.Bitmap]::FromFile($a); $y = [Drawing.Bitmap]::FromFile($b)
    $n = 0; $d = 0
    for ($j = 20; $j -lt $x.Height - 20; $j += 12) { for ($i = 20; $i -lt $x.Width - 20; $i += 12) {
        $p = $x.GetPixel($i, $j); $q = $y.GetPixel($i, $j); $n++
        if ([math]::Abs($p.R - $q.R) + [math]::Abs($p.G - $q.G) + [math]::Abs($p.B - $q.B) -gt 40) { $d++ } } }
    $x.Dispose(); $y.Dispose(); return $d / $n
}
function Locate([string]$what) {
    $r = Ask locate $what
    if ($r -match '^(?:ok )?(\d+) (\d+) hits=') { return @([int]$Matches[1], [int]$Matches[2]) }
    Write-Host "        locate $what -> $r"; return $null
}
# open the pie on a thing: click it, expect the picture to change, click far away to close it again
function Pie([string]$step, [string]$what) {
    $before = Shot "$step-before"
    $pt = Locate $what
    if (-not $pt) { Check $step $false "$what not found on screen"; return }
    $null = Sim click $pt[0] $pt[1]; $null = Sim wait 3
    $open = Shot $step
    $d = PixelDiff $before $open
    Check $step ($d -gt 0.003) ("screen changed " + [math]::Round($d * 100, 2) + '%')
    $null = Sim click 1850 120; $null = Sim wait 2
}

# ---- protect the player's files -----------------------------------------------------------------------------
$docs = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Simitone'
$saveDir = Join-Path $docs 'UserData'
$saveCopy = Join-Path $work 'UserData'
if (Test-Path $saveDir) {
    Copy-Item $saveDir $saveCopy -Recurse -Force
    $a = (Get-ChildItem $saveDir -Recurse -File).Count; $b = (Get-ChildItem $saveCopy -Recurse -File).Count
    if ($a -ne $b) { throw "save backup incomplete ($b of $a files); nothing was started" }
}
$settings = @{}
foreach ($f in Get-ChildItem $docs -File) { $settings[$f.FullName] = [IO.File]::ReadAllBytes($f.FullName) }

try {
    Write-Host "`n== neighbourhood"
    Check 'launch' (Sim launch)
    Check 'neighbourhood' (Sim until 120 '^[0-9 ]*$' families)
    $null = Sim wait 3
    $null = Shot 'neighbourhood'

    Write-Host "`n== lot $House"
    # the neighbourhood answers a little before it can start a lot
    $started = $false
    for ($i = 0; $i -lt 60 -and -not $started; $i++) { $started = Sim playhouse $House; if (-not $started) { Start-Sleep -Milliseconds 500 } }
    $loaded = $started -and (Sim until 120 'sims=[1-9]' lotinfo)
    Check 'lot loads with Sims' $loaded (Ask lotinfo)
    if (-not $loaded) { throw 'no lot: the rest of the tour needs one' }
    $null = Sim autodialog on 0
    $null = Sim speed 0
    $null = Sim wait 5
    $live = Shot 'live'

    Write-Host "`n== modes"
    foreach ($m in @(@('buy', 'f2'), @('build', 'f3'), @('options', 'f4'))) {
        $null = Sim key $m[1]; $null = Sim wait 3
        $shot = Shot $m[0]
        $d = PixelDiff $live $shot
        Check $m[0] ($d -gt 0.01) ("screen changed " + [math]::Round($d * 100, 2) + '%')
        if ($m[0] -eq 'options') { $null = Sim key esc; $null = Sim wait 2 }
        $null = Sim key f1; $null = Sim wait 3
    }

    Write-Host "`n== pie menus"
    $null = Sim speed 0
    Pie 'pie-sim' 'Betty'
    $objs = Ask objs fountain
    if ($objs -match '(\d+):') {
        # builds open at different zooms, so centre the camera on the object first
        $id = $Matches[1]; $null = Sim camera $id; $null = Sim wait 2
        Pie 'pie-object' $id
    } else { Check 'pie-object' $false "no fountain on the lot: $objs" }

    Write-Host "`n== save"
    $houseFile = Join-Path $saveDir ('Houses\House{0:00}.iff' -f $House)
    $was = if (Test-Path $houseFile) { (Get-Item $houseFile).LastWriteTimeUtc } else { [datetime]::MinValue }
    $null = Sim key f4; $null = Sim wait 3
    $null = Sim click $SaveClick[0] $SaveClick[1]; $null = Sim wait 12
    $null = Shot 'after-save'
    Check 'save writes the house' ((Test-Path $houseFile) -and ((Get-Item $houseFile).LastWriteTimeUtc -gt $was)) "$houseFile not updated"
    Check 'game still responding' ((Ask status) -match 'responding=True') (Ask status)
}
catch { Check 'tour finished' $false $_.Exception.Message }
finally {
    $null = Sim disable
    $null = Sim kill
    Start-Sleep 3
    if (Test-Path $saveCopy) {
        # mirror: also removes files the tour's save added
        robocopy $saveCopy $saveDir /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { Write-Host "SAVE RESTORE FAILED, the copy is kept at $saveCopy" -ForegroundColor Red }
        else { Write-Host 'saved game restored' -ForegroundColor DarkGray; Remove-Item $work -Recurse -Force }
    }
    foreach ($f in $settings.Keys) { [IO.File]::WriteAllBytes($f, $settings[$f]) }
    Remove-Item Env:SIMTOOL_ARGS -ErrorAction SilentlyContinue
}

[ordered]@{ build = $App; steps = $results } | ConvertTo-Json | Set-Content (Join-Path $Out "$Name.json") -Encoding utf8
$failed = @($results.Values | Where-Object { -not $_ }).Count
Write-Host "`n$($results.Count - $failed) passed, $failed failed"
exit ([int]($failed -gt 0))
