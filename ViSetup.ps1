<#
ViSetup: the install-time switches of the GTA VI-Inspired HUD (3.0), set in scripts\ViPacks.ini or in game in
HUD OPTIONS > PACKS. Run it with the game closed.

  powershell -ExecutionPolicy Bypass -File ViSetup.ps1            shows what it would change (nothing is changed)
  powershell -ExecutionPolicy Bypass -File ViSetup.ps1 -Apply     makes the changes (a backup first)
  -Game "<GTA V folder>"                                          when ViSetup.ps1 isn't in the GTA V folder

What it switches, by swapping files only (no archive is edited):
  [Packs] HudMovie     vihudskin_hud     GTA's HUD movie (hud.gfx) in VI's look (not the feed: see below)
  [Packs] PauseMovies  vihudskin_pause   GTA's own pause screens (the 13 pause_menu_* movies) in VI's look
  [Packs] SwitchMovie  vihudskin_switch  the switch wheel movie (player_switch.gfx) in VI's look
Each pack folder holds dlc.rpf (VI) and dlc.rpf.off (a pack that changes nothing). GTA = dlc.rpf set aside as
dlc.rpf.vi and dlc.rpf.off put in its place; VI = dlc.rpf.vi back. The game finds the same pack either way.

Not switched here: they sit in update.rpf, which needs OpenIV (or the OIV packages and their uninstallers):
  FeedMovie, Frontend, StartScreen, PhoneMovies. ViSetup lists what each needs.
  The feed movie (game_stream.gfx) is in none of the skin packs: GTA loads it at boot, before any pack's files are
  enabled, so a pack copy never takes. The VI feed is update.rpf's copy; HudMovie doesn't touch it.
#>
param([string]$Game = $PSScriptRoot, [switch]$Apply)
$ErrorActionPreference = 'Stop'

function Read-Packs([string]$path) {
    $v = @{}
    if (-not (Test-Path $path)) { return $v }
    $in = $false
    foreach ($raw in [IO.File]::ReadAllLines($path)) {
        $t = $raw.Trim()
        if ($t.StartsWith('[')) { $in = $t -ieq '[Packs]'; continue }
        if (-not $in -or $t.StartsWith(';') -or $t.IndexOf('=') -le 0) { continue }
        $k = $t.Substring(0, $t.IndexOf('=')).Trim()
        $x = $t.Substring($t.IndexOf('=') + 1)
        if ($x.IndexOf(';') -ge 0) { $x = $x.Substring(0, $x.IndexOf(';')) }
        $v[$k] = $x.Trim()
    }
    return $v
}

if (-not (Test-Path (Join-Path $Game 'GTA5.exe')) -and -not (Test-Path (Join-Path $Game 'GTA5_Enhanced.exe'))) {
    Write-Host "No GTA5.exe in '$Game'. Put ViSetup.ps1 in the GTA V folder, or pass -Game ""<GTA V folder>""."; exit 1
}
$running = Get-Process -Name GTA5, GTA5_Enhanced, PlayGTAV -ErrorAction SilentlyContinue
if ($running) { Write-Host "GTA V is running. Close the game first."; exit 1 }

$dlc = Join-Path $Game 'mods\update\x64\dlcpacks'
if (-not (Test-Path $dlc)) { $dlc = Join-Path $Game 'update\x64\dlcpacks' }
$ini = Join-Path $Game 'scripts\ViPacks.ini'
$want = Read-Packs $ini
Write-Host "GTA V: $Game"
Write-Host "Packs: $dlc"
Write-Host "Settings: $ini $(if (Test-Path $ini) { '' } else { '(not there: everything stays VI)' })"
Write-Host ""

$swaps = @(
    @{ Key = 'HudMovie';    Pack = 'vihudskin_hud';    What = "GTA's HUD movie" },
    @{ Key = 'PauseMovies'; Pack = 'vihudskin_pause';  What = "GTA's own pause screens" },
    @{ Key = 'SwitchMovie'; Pack = 'vihudskin_switch'; What = 'the switch wheel movie' }
)
$plan = @()
foreach ($s in $swaps) {
    $dir = Join-Path $dlc $s.Pack
    $gta = ($want[$s.Key] -ieq 'GTA')
    $label = "{0,-12} {1,-26}" -f $s.Key, $s.What
    if (-not (Test-Path $dir)) { Write-Host "$label  pack not installed ($($s.Pack)): skipped"; continue }
    $rpf = Join-Path $dir 'dlc.rpf'; $vi = Join-Path $dir 'dlc.rpf.vi'; $off = Join-Path $dir 'dlc.rpf.off'
    $nowGta = Test-Path $vi
    if ($gta -eq $nowGta) { Write-Host "$label  $(if ($gta) { 'GTA V' } else { 'VI' }) already"; continue }
    if ($gta -and -not (Test-Path $off)) { Write-Host "$label  dlc.rpf.off is missing: reinstall the pack"; continue }
    Write-Host "$label  $(if ($gta) { 'VI -> GTA V' } else { 'GTA V -> VI' })"
    $plan += @{ Dir = $dir; Rpf = $rpf; Vi = $vi; Off = $off; Gta = $gta; Pack = $s.Pack }
}

Write-Host ""
foreach ($k in 'FeedMovie', 'Frontend', 'StartScreen', 'PhoneMovies') {
    if ($want[$k] -ieq 'GTA') {
        switch ($k) {
            'FeedMovie'   { Write-Host "FeedMovie = GTA: needs Rockstar's game_stream.gfx back in update.rpf (x64\data\cdimages\scaleform_frontend.rpf), with OpenIV or the HUD's uninstaller. Until then the feed's GTA V look comes from HUD OPTIONS > MAP > NOTIFICATIONS: VI / GTA V." }
            'Frontend'    { Write-Host "Frontend = GTA: needs Rockstar's common\data\ui\frontend.xml back in update.rpf (OpenIV, or the HUD's uninstaller). It puts GTA's radar back on screen; turn ViMinimap off with it (MiniMap.settings Enabled = 0)." }
            'StartScreen' { Write-Host "StartScreen = GTA: the loading-screens uninstaller (OIV) puts GTA's start screen back." }
            'PhoneMovies' { Write-Host "PhoneMovies = GTA: the phone screens' uninstaller (OIV), once the phone pack ships." }
        }
    }
}

if ($plan.Count -eq 0) { Write-Host "Nothing to change."; exit 0 }
if (-not $Apply) { Write-Host ""; Write-Host "Nothing changed yet. Run again with -Apply to make these changes."; exit 0 }

$backup = Join-Path $Game ('ViSetup_backup\' + (Get-Date -Format 'yyyy-MM-dd_HH-mm-ss'))
foreach ($p in $plan) {
    $b = Join-Path $backup $p.Pack
    New-Item -ItemType Directory -Force $b | Out-Null
    Get-ChildItem $p.Dir -File | Copy-Item -Destination $b
    if ($p.Gta) {
        Move-Item $p.Rpf $p.Vi
        Copy-Item $p.Off $p.Rpf
    } else {
        Remove-Item $p.Rpf
        Move-Item $p.Vi $p.Rpf
    }
    Write-Host "$($p.Pack): $(if ($p.Gta) { 'GTA V' } else { 'VI' })"
}
Write-Host "Done. Backup: $backup"
