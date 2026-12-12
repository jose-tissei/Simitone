# Shared by Tour.ps1, Soak.ps1 and the soak scenarios. Dot-source it after setting $SimTool.
Add-Type -AssemblyName System.Drawing

# no classifier in test runs: an address nothing listens on instead of a server of several GB
if (-not $env:SIMITONE_LAYA_URL) { $env:SIMITONE_LAYA_URL = 'http://127.0.0.1:9' }

function Sim { & $SimTool @args 2>&1 | Out-Null; return $LASTEXITCODE -eq 0 }
function Ask { (& $SimTool @args 2>&1) -join ' ' }

# screenshot of the game window to $png
function Save-Shot([string]$png) {
    if (-not (Sim shot $png)) { throw "screenshot '$png' failed" }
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
# screen point of a Sim or object, or $null
function Locate([string]$what) {
    # a Sim can be mid-step or off the visible part of the lot for a moment: look a few times before giving up
    for ($try = 1; $try -le 4; $try++) {
        $r = Ask locate $what
        if ($r -match '^(?:ok )?(\d+) (\d+) hits=') { return @([int]$Matches[1], [int]$Matches[2]) }
        if ($try -lt 4) { Start-Sleep -Milliseconds 700 }
    }
    Write-Host "        locate $what -> $r"; return $null
}

# The player's UserData and settings are copied before a run and put back after it.
function Protect-UserFiles([string]$work) {
    $docs = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Simitone'
    $saveDir = Join-Path $docs 'UserData'
    $copy = Join-Path $work 'UserData'
    if (Test-Path $saveDir) {
        Copy-Item $saveDir $copy -Recurse -Force
        $a = (Get-ChildItem $saveDir -Recurse -File).Count; $b = (Get-ChildItem $copy -Recurse -File).Count
        if ($a -ne $b) { throw "save backup incomplete ($b of $a files); nothing was started" }
    }
    $settings = @{}
    foreach ($f in Get-ChildItem $docs -File) {
        if ($f.Name -notlike '*.log') { $settings[$f.FullName] = [IO.File]::ReadAllBytes($f.FullName) }
    }
    return @{ SaveDir = $saveDir; Copy = $copy; Settings = $settings }
}
# returns $false when the save could not be put back (the copy is then kept)
function Restore-UserFiles($saved) {
    $ok = $true
    # settings first: nothing below may keep them from being put back
    foreach ($f in $saved.Settings.Keys) { [IO.File]::WriteAllBytes($f, $saved.Settings[$f]) }
    if (Test-Path $saved.Copy) {
        # mirror: also removes files a save added
        robocopy $saved.Copy $saved.SaveDir /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { Write-Host "SAVE RESTORE FAILED, the copy is kept at $($saved.Copy)" -ForegroundColor Red; $ok = $false }
        else {
            Write-Host 'saved game restored' -ForegroundColor DarkGray
            # Remove-Item fails on short (8.3) paths, and a leftover copy must not end the script before its verdict
            try {
                # the game's own files include read-only ones
                foreach ($file in [IO.Directory]::GetFiles($saved.Copy, '*', 'AllDirectories')) { [IO.File]::SetAttributes($file, 'Normal') }
                [IO.Directory]::Delete($saved.Copy, $true)
            }
            catch { Write-Host "the copy was left at $($saved.Copy): $_" -ForegroundColor DarkGray }
        }
    }
    return $ok
}

# starts the game (SIMTOOL_* already set) and loads a house, paused, with help dialogs answered
function Open-Lot([int]$house) {
    if (-not (Sim launch)) { throw 'could not launch the game' }
    if (-not (Sim until 120 '^[0-9 ]*$' families)) { throw 'no neighbourhood' }
    # the neighbourhood answers a little before it can start a lot
    $started = $false
    for ($i = 0; $i -lt 60 -and -not $started; $i++) { $started = Sim playhouse $house; if (-not $started) { Start-Sleep -Milliseconds 500 } }
    if (-not ($started -and (Sim until 120 'sims=[1-9]' lotinfo))) { throw "house $house did not load: $(Ask lotinfo)" }
    $null = Sim autodialog on 0; $null = Sim speed 0; $null = Sim wait 5
}
