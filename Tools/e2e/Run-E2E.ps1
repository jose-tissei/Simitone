# End-to-end test: drives the real, patched Simitone with simtool (background input, window-only capture).
# Needs a Sims 1 install and the patched game, so it cannot run in CI; run it before pushing:
#   pwsh Tools/e2e/Run-E2E.ps1 [-App <patched Simitone dir>] [-SimTool <simtool.exe>]
# It saves and restores your mode choice and Ctrl+click overrides. Assumes a 1920x1080 window and the Newbie family
# lot ("7 Sim Lane", reached from the neighborhood map). The game must not already be mid-dialog.
param(
    [string]$App = (Join-Path $env:USERPROFILE '.t3\projects\the-sims-run\app'),
    [string]$SimTool = (Join-Path $PSScriptRoot '..\SimTool\out\simtool.exe'),
    [string]$Docs = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Simitone'),
    [string]$Shots = (Join-Path ([IO.Path]::GetTempPath()) 'simitone-e2e')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $Shots | Out-Null
$profileFile = Join-Path $Docs 'spritecards.profile'
$userFile = Join-Path $Docs 'spritecards.user.txt'
$logFile = Join-Path $App 'Content\spritecards.log'
$failures = New-Object System.Collections.Generic.List[string]
$passed = 0

function Sim { & $SimTool @args | Out-Null }
function Pass([string]$name) { $script:passed++; Write-Host "  PASS  $name" -ForegroundColor Green }
function Fail([string]$name, [string]$why) { $script:failures.Add("$name - $why"); Write-Host "  FAIL  $name - $why" -ForegroundColor Red }
function Check([string]$name, [bool]$ok, [string]$why = '') { if ($ok) { Pass $name } else { Fail $name $why } }
# file-based checks poll briefly: the game writes them from its own thread
function WaitFor([scriptblock]$cond, [int]$seconds = 8) { $end = (Get-Date).AddSeconds($seconds); while ((Get-Date) -lt $end) { if (& $cond) { return $true }; Start-Sleep -Milliseconds 300 }; return [bool](& $cond) }
function Tail([string]$p) { if (Test-Path $p) { ((Get-Content $p | Select-Object -Last 4) -join ' | ') } else { "(no file $p)" } }
function Profile { if (Test-Path $profileFile) { (Get-Content $profileFile -Raw).Trim() } else { '' } }

# fraction of sampled pixels that differ noticeably between two screenshots
function PixelDiff([string]$a, [string]$b) {
    $x = [Drawing.Bitmap]::FromFile($a); $y = [Drawing.Bitmap]::FromFile($b)
    $n = 0; $d = 0
    for ($j = 40; $j -lt 900; $j += 20) { for ($i = 20; $i -lt $x.Width - 20; $i += 20) {
        $p = $x.GetPixel($i, $j); $q = $y.GetPixel($i, $j); $n++
        if ([math]::Abs($p.R - $q.R) + [math]::Abs($p.G - $q.G) + [math]::Abs($p.B - $q.B) -gt 40) { $d++ } } }
    $x.Dispose(); $y.Dispose(); return $d / $n
}
# count bright-green pixels around a menu button (the "selected" frame colour)
function GreenCount([string]$path, [int]$cx) {
    $b = [Drawing.Bitmap]::FromFile($path); $n = 0
    for ($y = 945; $y -lt 1030; $y += 2) { for ($x = $cx - 45; $x -lt $cx + 45; $x += 2) { $p = $b.GetPixel($x, $y); if ($p.G -gt 190 -and $p.R -lt 110 -and $p.B -gt 90 -and $p.B -lt 200) { $n++ } } }
    $b.Dispose(); return $n
}
# fraction of pixels that differ between two screenshots, and the mean signed brightness change (b - a)
function ImageStats([string]$a, [string]$b) {
    $x = [Drawing.Bitmap]::FromFile($a); $y = [Drawing.Bitmap]::FromFile($b)
    $rect = New-Object Drawing.Rectangle 0, 0, $x.Width, $x.Height
    $fmt = [Drawing.Imaging.PixelFormat]::Format32bppArgb
    $dx = $x.LockBits($rect, 'ReadOnly', $fmt); $dy = $y.LockBits($rect, 'ReadOnly', $fmt)
    $n = $x.Width * $x.Height * 4; $bx = New-Object byte[] $n; $by = New-Object byte[] $n
    [Runtime.InteropServices.Marshal]::Copy($dx.Scan0, $bx, 0, $n); [Runtime.InteropServices.Marshal]::Copy($dy.Scan0, $by, 0, $n)
    $x.UnlockBits($dx); $y.UnlockBits($dy); $x.Dispose(); $y.Dispose()
    $changed = 0; $sum = 0L
    for ($i = 0; $i -lt $n; $i += 4) {
        $d = ($by[$i] - $bx[$i]) + ($by[$i + 1] - $bx[$i + 1]) + ($by[$i + 2] - $bx[$i + 2])
        if ($d -ne 0 -or $by[$i] -ne $bx[$i] -or $by[$i + 1] -ne $bx[$i + 1] -or $by[$i + 2] -ne $bx[$i + 2]) { $changed++ }
        $sum += $d
    }
    return [pscustomobject]@{ Changed = $changed / ($n / 4); MeanSigned = $sum / ($n / 4) / 3 }
}
function Shot([string]$name) { $p = Join-Path $Shots "$name.png"; & $SimTool shot $p | Out-Null; if ($LASTEXITCODE -ne 0) { throw "screenshot '$name' failed or was blank" }; return $p }

# Options-menu buttons (client pixels, 1920x1080) and dialog buttons
$menuButton = @{ '2d' = 884; 'list' = 1004; 'arch' = 1124; 'full3d' = 1244; 'reload' = 1364 }
function OpenMenu { Sim click 277 970; Sim wait 2 }
function ChooseMode([string]$id, [int]$wait = 9) { OpenMenu; Sim click $menuButton[$id] 985; Sim wait $wait }

# ---- setup: back up user state, start from a known state ---------------------------------------------------
$backup = @{}
$configFile = Join-Path $Docs 'config.ini'            # the game saves the graphics mode here when a mode is chosen in the menu
$renderFile = Join-Path $Docs 'render.profile'
foreach ($f in $profileFile, $userFile, $configFile, $renderFile) { $backup[$f] = if (Test-Path $f) { Get-Content $f -Raw } else { $null } }
# The test plays the real game, and the game saves the neighbourhood and the lot into the player's own save folder. Keep a copy of the save and put it
# back at the end, so running the tests never changes anyone's saved game.
$saveDir = Join-Path $Docs 'UserData'
$saveCopy = Join-Path ([IO.Path]::GetTempPath()) ('simitone-save-' + [Guid]::NewGuid().ToString('N'))
if (Test-Path $saveDir) { Copy-Item $saveDir $saveCopy -Recurse -Force; Write-Host "save folder copied to $saveCopy (restored when the test ends)" -ForegroundColor DarkGray }
Set-Content $profileFile 'list' -Encoding ascii
if (Test-Path $configFile) { (Get-Content $configFile -Raw) -replace 'GlobalGraphicsMode=\d', 'GlobalGraphicsMode=1' | Set-Content $configFile -NoNewline -Encoding ascii }
Set-Content $renderFile 'aa=off' -Encoding ascii
Remove-Item $userFile, $logFile -ErrorAction SilentlyContinue

try {
    Write-Host "`n== launch and enter the Newbie lot"
    Sim launch
    $st = & $SimTool status
    Check 'game launches and responds' ($st -match 'responding=True') $st
    Check 'window is 1920x1080 (coordinates assume it)' ($st -match 'client=1920x1080') $st
    Sim wait 8; Sim click 1295 460; Sim wait 2; Sim click 360 812; Sim wait 28
    $base = Shot 'lot-list-mode'
    Check 'lot is displayed (mode: 3D with 2D list)' ((PixelDiff $base $base) -eq 0) 'capture failed'
    Check 'starts in the saved mode' ((Profile) -eq 'list') (Profile)

    Write-Host "`n== Ctrl+click chooser"
    Sim ctrlclick 833 715; Sim wait 2
    $dlg = Shot 'dialog-open'
    Check 'Ctrl+click opens the chooser (screen changed)' ((PixelDiff $base $dlg) -gt 0.05) ("changed " + (PixelDiff $base $dlg))
    Check 'hook logged the object' (WaitFor { (Test-Path $logFile) -and ((Get-Content $logFile -Raw) -match 'object trashoutside') }) ('no object trashoutside in log; tail: ' + (Tail $logFile))
    Sim click 572 620; Sim wait 1.5                                   # Use 2D model
    Check 'Use 2D model is saved' ((Test-Path $userFile) -and ((Get-Content $userFile -Raw) -match '(?m)^2d trashoutside\r?$')) 'spritecards.user.txt lacks "2d trashoutside"'
    $after2d = Shot 'after-use-2d'
    Check 'dialog closed after choosing' ((PixelDiff $dlg $after2d) -gt 0.05) 'screen unchanged'
    Sim ctrlclick 833 715; Sim wait 2; Sim click 1048 620; Sim wait 1.5   # Use 3D model (revert)
    Check 'Use 3D model reverts the override' ((Get-Content $userFile -Raw) -match '(?m)^3d trashoutside\r?$') 'spritecards.user.txt lacks "3d trashoutside"'
    Sim ctrlclick 833 715; Sim wait 2; Sim click 1436 620; Sim wait 1.5   # Cancel changes nothing
    Check 'Cancel changes nothing' ((Get-Content $userFile -Raw) -match '(?m)^3d trashoutside\r?$') 'override changed on Cancel'

    Write-Host "`n== modes"
    $shotsByMode = @{}
    foreach ($m in '2d', 'arch', 'full3d', 'list') {
        ChooseMode $m 10
        Check "menu switches to '$m' and remembers it" ((Profile) -eq $m) ("profile is '" + (Profile) + "'")
        $shotsByMode[$m] = Shot "mode-$m"
        $s = & $SimTool status
        Check "game still responding in '$m'" ($s -match 'responding=True') $s
    }
    Check 'Full 3D looks different from 3D with 2D list (free camera)' ((PixelDiff $shotsByMode['full3d'] $shotsByMode['list']) -gt 0.2) ("PixelDiff " + (PixelDiff $shotsByMode['full3d'] $shotsByMode['list']))
    Check '2D mode looks different from 3D arch + 2D objects' ((PixelDiff $shotsByMode['2d'] $shotsByMode['arch']) -gt 0.005) ("PixelDiff " + (PixelDiff $shotsByMode['2d'] $shotsByMode['arch']))

    Write-Host "`n== the active mode's button is highlighted green, live, after any route"
    foreach ($m in 'full3d', 'arch', '2d', 'list') {
        ChooseMode $m 10
        $p = Shot "highlight-$m"
        $counts = @{}; foreach ($k in $menuButton.Keys) { $counts[$k] = GreenCount $p $menuButton[$k] }
        $others = ($counts.Keys | Where-Object { $_ -ne $m } | ForEach-Object { $counts[$_] } | Measure-Object -Maximum).Maximum
        Check "'$m' is highlighted and the others are not (active $($counts[$m]) px, others <= $others)" (($counts[$m] -gt 150) -and ($others -lt 40)) ($counts.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ' '
    }
    Write-Host "`n== reload"
    OpenMenu; Sim click $menuButton['reload'] 985; Sim wait 10
    Check 'Reload list keeps the game responding' ((& $SimTool status) -match 'responding=True') ''
    Check 'Reload list keeps the mode' ((Profile) -eq 'list') (Profile)

    # ---- AI conversations (only when Conversations.dll is installed and the lot has two Sims) ------------------------------
    $convoStatus = (& $SimTool convo status 2>&1) -join ' '
    if ($convoStatus -notmatch 'enabled=') { Write-Host "`n== AI conversations: not installed, skipped" -ForegroundColor Yellow }
    else {
        Write-Host "`n== AI conversations"
        function Convo { (& $SimTool convo @args 2>&1) -join ' ' }
        function WaitDialog([int]$seconds = 60) { WaitFor { (& $SimTool dialog 2>&1) -join ' ' -match 'waiting' } $seconds }
        function LastLine { $l = Convo 'last'; $l }
        # the Options panel pauses the game while it is open, so start the conversation checks from a fresh game
        Sim kill; Start-Sleep 3
        Sim launch; Sim wait 8; Sim click 1295 460; Sim wait 2; Sim click 360 812; Sim wait 28
        Sim speed 1
        Convo 'on' | Out-Null   # an earlier interrupted run may have left the feature switched off
        $convoStatus = Convo 'status'
        Check 'the conversation step is installed in the game scripts' ($convoStatus -match 'installed=[1-9]') $convoStatus
        Check "Laya was started by the game and answers (waited up to 90 s)" (WaitFor { (Convo 'status') -match 'laya=up' } 90) (Convo 'status')
        if (Test-Path (Join-Path $App 'laya\python\python.exe')) {
            $layaLog = (Get-Content (Join-Path $App 'Content\conversations.log') -Tail 40) -join ' '
            Check 'the game started the Laya bundled with it (no system Python needed)' ($layaLog -match 'laya: ready on port \d+ via .*laya\\python\\python\.exe') ($layaLog.Substring([Math]::Max(0, $layaLog.Length - 300)))
        }
        $sims = (& $SimTool sims) -join ' '
        Check 'the lot has Bob and Betty' (($sims -match 'Bob') -and ($sims -match 'Betty')) $sims
        Convo 'tone' 'off' | Out-Null; Convo 'force' 'off' | Out-Null

        # a Sim the player is not controlling: no dialog, the Sim picks a tone from their own personality, the step waits for
        # Laya (nothing has classified Betty yet) and the balloons still appear. The test aid makes every Sim count as not
        # player-controlled, because the game refuses to queue interactions for a Sim other than the active one.
        Convo 'auto' 'on' | Out-Null
        Sim interact Bob Betty 'Hug.../Friendly'
        Check 'an autonomous Hug is decided without asking the player' (WaitFor { (LastLine) -match '^hug \w+ .*\(Bob -> Betty\)' } 60) (LastLine)
        Check 'no dialog was opened for the autonomous Hug' ((& $SimTool dialog) -join ' ' -match 'dialog=none') ((& $SimTool dialog) -join ' ')
        $line = LastLine
        Check 'the autonomous Hug already knew the receiver''s temperament (the step waited for Laya)' (($line -notmatch 'temperament=Unknown') -and ($line -match 'cached=True')) $line
        Check 'the autonomous balloons are placed over the Sims' ((Convo 'status') -match 'balloons=over-heads') (Convo 'status')
        Sim wait 40
        Sim interact Bob Betty 'Talk.../About Interests'
        Check 'an autonomous Talk picks its own subject and is decided without a dialog' (WaitFor { (LastLine) -match '^talk about ' } 90) (LastLine)
        Check 'no dialog was opened for the autonomous Talk' ((& $SimTool dialog) -join ' ' -match 'dialog=none') ((& $SimTool dialog) -join ' ')
        Convo 'auto' 'off' | Out-Null
        Sim wait 40

        # a hug: the three-line dialog appears, the chosen tone is applied and the lines are shown
        Sim interact Bob Betty 'Hug.../Friendly'
        Check 'a Hug opens the three-line choice dialog' (WaitDialog 70) ((& $SimTool dialog) -join ' ')
        $dlg = Shot 'convo-dialog'
        Sim click 960 664                                   # Playful
        Sim wait 4
        $line = LastLine
        Check 'the Playful tone was applied to the Hug' ($line -match '^hug Playful') $line
        Check 'the result is at most one step from the game''s own outcome' (($line -match 'script=(\d) final=(\d)') -and ([math]::Abs([int]$Matches[1] - [int]$Matches[2]) -le 1)) $line
        $overlay = Shot 'convo-overlay'
        Check 'the speech balloons are on screen' ((PixelDiff $dlg $overlay) -gt 0.05) ('changed ' + (PixelDiff $dlg $overlay))
        Check 'the balloons are placed over the Sims, not in the fallback strip' ((Convo 'status') -match 'balloons=over-heads') (Convo 'status')
        Check 'the game continues after the choice' ((& $SimTool dialog) -join ' ' -match 'dialog=none') ((& $SimTool dialog) -join ' ')

        # Talk: subject choice
        Sim wait 40
        Sim interact Bob Betty 'Talk.../About Interests'
        Check 'Talk opens the subject choice dialog' (WaitDialog 90) ((& $SimTool dialog) -join ' ')
        $beforeTalk = LastLine
        Sim click 380 605                                   # first subject (the buttons start at x = 230 whatever the subject names)
        if (-not (WaitFor { (LastLine) -ne $beforeTalk -and (LastLine) -match '^talk about ' } 12)) { Sim click 380 605; $null = WaitFor { (LastLine) -match '^talk about ' } 12 }
        $line = LastLine
        Check 'the chosen subject was used for the Talk' ($line -match '^talk about ') $line

        # off switch: no dialog while off, and the choice returns when on again
        Sim wait 40
        # Bob has free will: he may have started a conversation of his own meanwhile and be waiting for the player's choice
        for ($i = 0; $i -lt 4 -and ((& $SimTool dialog) -join ' ') -match 'waiting'; $i++) { & $SimTool answer 0 | Out-Null; Sim wait 6 }
        Check 'AI conversations can be turned off' ((Convo 'off') -match 'enabled=false') ''
        Sim interact Bob Betty 'Hug.../Friendly'
        Sim wait 30
        Check 'with the feature off a Hug asks nothing' ((& $SimTool dialog) -join ' ' -match 'dialog=none') ((& $SimTool dialog) -join ' ')
        Convo 'on' | Out-Null
        Check 'AI conversations can be turned on again' ((Convo 'status') -match 'enabled=True') (Convo 'status')
    }

    # ---- anti-aliasing (only when Render.dll is installed) ------------------------------------------------------------------
    $rs = (& $SimTool render status 2>&1) -join ' '
    if ($rs -notmatch 'aa=') { Write-Host "`n== anti-aliasing: not installed, skipped" -ForegroundColor Yellow }
    else {
        Write-Host "`n== anti-aliasing (SMAA)"
        $aaBefore = if ($rs -match 'aa=(\w+)') { $Matches[1] } else { 'off' }
        $measure = Join-Path $PSScriptRoot '..\Render\Measure-AA.py'
        Sim speed 0; Sim wait 2                              # freeze the game so the screenshots show the same frame
        & $SimTool render aa off | Out-Null; Sim wait 1; $off = Shot 'aa-off'
        # with edge detection switched off the pass must reproduce the original frame exactly (this caught a screen-clearing bug)
        & $SimTool render aa smaa | Out-Null; & $SimTool render smaa 100 2 | Out-Null; Sim wait 2; $none = Shot 'aa-smaa-passthrough'
        $stn = ImageStats $off $none
        Check 'SMAA with edge detection off reproduces the original frame (under 0.05% of pixels differ)' ($stn.Changed -lt 0.0005) ('changed ' + [math]::Round($stn.Changed * 100, 3) + '%')
        & $SimTool render smaa 0.2 2 | Out-Null; Sim wait 1
        $smStatus1 = (& $SimTool render status) -join ' '; Sim wait 2; $smStatus2 = (& $SimTool render status) -join ' '
        $dA = if ($smStatus1 -match 'draws=(\d+)') { [long]$Matches[1] } else { 0 }; $dB = if ($smStatus2 -match 'draws=(\d+)') { [long]$Matches[1] } else { 0 }
        $smaa = Shot 'aa-smaa'; $st3 = ImageStats $off $smaa
        Check 'SMAA draws frames and stays healthy' (($dB -gt $dA) -and ($smStatus2 -match 'aa=smaa') -and ($smStatus2 -match 'broken=False')) $smStatus2
        Check 'SMAA changes edge pixels only (0.2% to 40% of the picture)' (($st3.Changed -gt 0.002) -and ($st3.Changed -lt 0.40)) ('changed ' + [math]::Round($st3.Changed * 100, 2) + '%')
        Check 'SMAA does not brighten or darken the picture' ([math]::Abs($st3.MeanSigned) -lt 1.0) ('mean change ' + [math]::Round($st3.MeanSigned, 3))
        $q = (& python -X utf8 $measure $off $smaa whole 2>&1) -join ' '
        if ($q -match 'lawn_sharpness ratio ([\d.]+)\s+edge_hardness ratio ([\d.]+)') {
            $sharp = [double]::Parse($Matches[1], [Globalization.CultureInfo]::InvariantCulture); $hardE = [double]::Parse($Matches[2], [Globalization.CultureInfo]::InvariantCulture)
            Check 'SMAA keeps texture detail (at least 93% of the sharpness)' ($sharp -ge 0.93) $q
            Check 'SMAA smooths edges (hard-edge pixels drop by at least 15%)' ($hardE -le 0.85) $q
        } else { Write-Host "  SKIP  SMAA quality numbers (python with Pillow and numpy not available): $q" -ForegroundColor Yellow }
        & $SimTool render aa off | Out-Null; Sim wait 1; $off2 = Shot 'aa-off-again'
        $st2 = ImageStats $off $off2
        Check 'turning SMAA off restores the original frame' ($st2.Changed -lt 0.001) ('changed ' + [math]::Round($st2.Changed * 100, 3) + '%')
        # the Options menu button (x = 1604) switches it and keeps the choice
        OpenMenu; Sim click 1604 985; Sim wait 2
        Check 'the Options button turns SMAA on' ((& $SimTool render status) -join ' ' -match 'aa=smaa') ((& $SimTool render status) -join ' ')
        Check 'the Options button is highlighted while SMAA is on' ((GreenCount (Shot 'aa-menu-on') 1604) -gt 150) ''
        Check 'the choice is saved for the next start' ((Get-Content $renderFile -Raw) -match 'aa=smaa') (Get-Content $renderFile -Raw)
        # SMAA keeps working through every graphics mode switch (the render targets are rebuilt each time)
        foreach ($m in '2d', 'arch', 'full3d', 'list') {
            ChooseMode $m 10
            $s1 = (& $SimTool render status) -join ' '; Sim wait 3; $s2 = (& $SimTool render status) -join ' '
            $d1 = if ($s1 -match 'draws=(\d+)') { [long]$Matches[1] } else { 0 }; $d2 = if ($s2 -match 'draws=(\d+)') { [long]$Matches[1] } else { 0 }
            if ($m -eq '2d') { Check "SMAA is still on and healthy in '$m'" (($s2 -match 'aa=smaa') -and ($s2 -match 'broken=False')) $s2 }
            else { Check "SMAA keeps drawing in '$m'" (($d2 -gt $d1) -and ($s2 -match 'broken=False')) "$s1 -> $s2" }
        }
        OpenMenu; Sim click 1604 985; Sim wait 2
        Check 'the Options button turns anti-aliasing off again' ((& $SimTool render status) -join ' ' -match 'aa=off') ((& $SimTool render status) -join ' ')
        & $SimTool render aa $aaBefore | Out-Null

        # dynamic lighting (prototype: bounce light on the lot's light map)
        Write-Host "`n== lighting (bounce)"
        Sim speed 0; Sim wait 2
        & $SimTool render light mode off | Out-Null; Sim wait 2; $lOff = Shot 'light-off'
        & $SimTool render light mode bounce | Out-Null; Sim wait 3; $lOn = Shot 'light-bounce'
        $ls = (& $SimTool render light status) -join ' '
        $lst = ImageStats $lOff $lOn
        Check 'the bounce pass runs and stays healthy' (($ls -match 'runs=[1-9]\d*') -and ($ls -match 'broken=False')) $ls
        Check 'bounce light changes the lit picture (1% to 60% of pixels)' (($lst.Changed -gt 0.01) -and ($lst.Changed -lt 0.60)) ('changed ' + [math]::Round($lst.Changed * 100, 2) + '%')
        Check 'bounce light only adds light (mean change 0 to 15)' (($lst.MeanSigned -gt 0) -and ($lst.MeanSigned -lt 15)) ('mean change ' + [math]::Round($lst.MeanSigned, 3))
        & $SimTool render light mode off | Out-Null; Sim wait 3; $lOff2 = Shot 'light-off-again'
        $lst2 = ImageStats $lOff $lOff2
        Check 'turning bounce light off restores the original lighting' ($lst2.Changed -lt 0.005) ('changed ' + [math]::Round($lst2.Changed * 100, 3) + '%')

        # radiance cascades, at night so the lamps matter
        Write-Host "`n== lighting (radiance cascades)"
        $measure = Join-Path $PSScriptRoot '..\Render\Measure-AA.py'
        # wait until it is really night: the light map's ambient level (first grid cell of the probe) must be dark, or the pass rightly does nothing
        & $SimTool render light mode rc | Out-Null
        $dark = $false
        for ($try = 0; $try -lt 4 -and -not $dark; $try++) {
            & $SimTool time 23 0 | Out-Null; Sim speed 1; Sim wait 8; Sim speed 0; Sim wait 3
            $pr = (& $SimTool render light probe) -join ' '
            if ($pr -match ': \| (\d+),(\d+),(\d+),') { $dark = ((0.299 * [int]$Matches[1] + 0.587 * [int]$Matches[2] + 0.114 * [int]$Matches[3]) / 255) -lt 0.35 }
        }
        Check 'the lot is dark for the lighting measurements' $dark $pr
        & $SimTool render light mode off | Out-Null; Sim wait 2; $nOff = Shot 'night-off'
        & $SimTool render light mode rc | Out-Null; & $SimTool render light walls on | Out-Null; Sim wait 3; $nRc = Shot 'night-rc'
        $rcs = (& $SimTool render light status) -join ' '
        $rst = ImageStats $nOff $nRc
        Check 'radiance cascades run and stay healthy' (($rcs -match 'light=rc') -and ($rcs -match 'runs=[1-9]\d*') -and ($rcs -match 'broken=False')) $rcs
        Check 'radiance cascades visibly change the night picture (1% to 85% of pixels)' (($rst.Changed -gt 0.01) -and ($rst.Changed -lt 0.85)) ('changed ' + [math]::Round($rst.Changed * 100, 2) + '%')
        Check 'radiance cascades only add light, and not too much (mean change 0.1 to 15)' (($rst.MeanSigned -gt 0.1) -and ($rst.MeanSigned -lt 15)) ('mean change ' + [math]::Round($rst.MeanSigned, 3))
        # walls must block the light: the same pass with every wall ignored floods far more of the picture
        & $SimTool render light walls off | Out-Null; Sim wait 3; $nNo = Shot 'night-rc-nowalls'
        $nst = ImageStats $nOff $nNo
        Check 'walls block the spilled light (ignoring walls adds at least 30% more light overall)' ($nst.MeanSigned -gt 1.3 * $rst.MeanSigned) ('mean added with walls ' + [math]::Round($rst.MeanSigned, 3) + ', ignoring walls ' + [math]::Round($nst.MeanSigned, 3))
        & $SimTool render light walls on | Out-Null
        & $SimTool render light mode off | Out-Null; Sim wait 3
        $rst2 = ImageStats $nOff (Shot 'night-rc-off-again')
        Check 'turning radiance cascades off restores the original lighting exactly' ($rst2.Changed -lt 0.0005) ('changed ' + [math]::Round($rst2.Changed * 100, 3) + '%')
        # the Options menu button after the anti-aliasing one (x = 1724)
        OpenMenu; Sim click 1724 985; Sim wait 3
        Check 'the Options button turns dynamic lighting on' ((& $SimTool render light status) -join ' ' -match 'light=rc') ((& $SimTool render light status) -join ' ')
        Check 'the dynamic lighting button is highlighted while on' ((GreenCount (Shot 'light-menu-on') 1724) -gt 150) ''
        Check 'the dynamic lighting choice is saved' ((Get-Content $renderFile -Raw) -match 'light=rc') (Get-Content $renderFile -Raw)
        OpenMenu; Sim click 1724 985; Sim wait 3
        Check 'the Options button turns dynamic lighting off again' ((& $SimTool render light status) -join ' ' -match 'light=off') ((& $SimTool render light status) -join ' ')
        & $SimTool time 10 30 | Out-Null
        Sim speed 1
    }
}
finally {
    # simtool itself can fail to start (out of memory): that must never skip the restore below
    try { & $SimTool disable | Out-Null; & $SimTool kill | Out-Null }
    catch { Write-Host "simtool failed during cleanup: $($_.Exception.Message)" -ForegroundColor Red; Get-Process Simitone.Windows -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$App\*" } | Stop-Process -Force }
    if (Test-Path $saveCopy) { Start-Sleep 2; Copy-Item (Join-Path $saveCopy '*') $saveDir -Recurse -Force; Remove-Item $saveCopy -Recurse -Force; Write-Host 'saved game restored' -ForegroundColor DarkGray }
    foreach ($f in $backup.Keys) { if ($null -ne $backup[$f]) { Set-Content $f $backup[$f] -NoNewline -Encoding ascii } else { Remove-Item $f -ErrorAction SilentlyContinue } }
}

Write-Host ""
if ($failures.Count -gt 0) { Write-Host "$($failures.Count) failed, $passed passed. Screenshots: $Shots" -ForegroundColor Red; $failures | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }; exit 1 }
Write-Host "All $passed end-to-end checks passed. Screenshots: $Shots" -ForegroundColor Green
