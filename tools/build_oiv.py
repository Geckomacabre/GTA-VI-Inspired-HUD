"""Build the GTA VI-Inspired HUD OIV packages.

    python tools/build_oiv.py legacy         --dlcpacks <folder> --frontend <frontend.xml> [--startscreen <folder>] [--out build]
    python tools/build_oiv.py enhanced       --dlcpacks <folder> --frontend <frontend.xml> [--startscreen <folder>] [--out build]
    python tools/build_oiv.py <edition> --loadingscreens --startscreen <folder> [--out build]
    python tools/build_oiv.py <edition> --uninstall --loadingscreens --startscreen <folder> [--out build]
    python tools/build_oiv.py <edition> --uninstall --frontend <frontend.xml> [--out build]

Settings layer (3.0 settings layer.md, phase 1): the inis in LAYER_INIS
don't ship as the live file. scripts\\<name> goes to scripts\\Hud\\Defaults\\<name> (the
defaults, D), with a first line "; HudSettings = <release>" (--release, else the
version in <tag>), so an install never overwrites the player's live ini; the DLL
builds the live ini from D and the player's own keys (Documents\\...\\GTA VI HUD\\
Settings) at its first start. Beside D:
  <name>.changed  keys whose default changed since the packages / inis given with
                  --previous ("Section/Key = old | old"): an old default found in a
                  player's live ini is dropped once, not kept as their setting.
  <name>.force    copied from oiv\\settings\\<name>.force when it's there (edited by
                  hand per release: "Section/Key = <release>", the keys this release
                  resets once).
--no-layer ships the live inis as before (for a DLL without the layer). The
uninstaller deletes D, .changed and .force and the live ini; never the player's
settings folder (Documents, or scripts\\Hud\\User).

--update: the same HUD package without ViMinimap's run-time caches (RUNTIME_CACHES: MiniMap.heights,
.levels, .water). They grow as the player plays, so an update must not put the seeds back over them; the
fresh-install package (no --update) ships the seeds.

--uninstall: the uninstaller (GTA-VI-Inspired-HUD-<version>-Uninstall-<Edition>.oiv,
from oiv/uninstall-<edition>.xml; the guides link to copies without the version
in extras/, so rebuild and copy them there when the HUD's file list changes).
It deletes every file the HUD package of this build installs, which takes in
every older version's (none was ever dropped), and takes the packs out of
dlclist.xml (oiv/unregister.xml, first).
The scripts DLLs and ViMinimap.asi go first, then the packs, then the rest, so
the HUD no longer loads even if a step after them stops. It leaves what the
package never installed (scripts\\Hud\\Save, logs), the files other mods share
(SHARED: LemonUI.SHVDN3.dll, the MiniMap.* data the standalone minimap mod
uses too), the raised gameconfig.xml pools (other mods may need them) and
the loading screens (they have an uninstaller of their own, below).
The OIV Package Installer copies a package's update\\ files into mods\\ but
deletes a path as written, from the game folder, so the Enhanced packs are
deleted as mods\\update\\...; OpenIV deletes them from where it installed them,
as Rebalanced Dispatch Enhanced's uninstaller does. OpenIV won't open a package
without a content folder ("Unable to find "content" folder"), so a package
with nothing to install carries content/PLACEHOLDER, as other uninstallers do.

--loadingscreens: the start screen on its own, as an optional package
(GTA-VI-Inspired-HUD-<version>-LoadingScreens-<Edition>.oiv, from
oiv/loadingscreens-<edition>.xml): no scripts, packs or registration. Neither
installer has a tick-box for one part of a package, so players who don't want
the GTA VI loading screens leave this one out; the HUD package is then built
without --startscreen.

--uninstall --loadingscreens: their uninstaller
(GTA-VI-Inspired-HUD-<version>-Uninstall-LoadingScreens-<Edition>.oiv, from
oiv/uninstall-loadingscreens-<edition>.xml; extras/ has it without the version).
--startscreen is then a folder of Rockstar's own movies, unchanged, taken from
the game's update\\update.rpf (not the mods copy): Legacy's landing_page.gfx,
loadingscreen_startup.gfx, loadingscreen_newgame.gfx and gtav_online.gfx;
Enhanced the same but landing_page.gfx, which its loading screens leave alone.
They go back over GTA6Hud's, and the VI pictures (LOADING_PICTURES) are deleted
from the archive. Deleting the movies instead would leave the game without
them, so putting them back means shipping Rockstar's. game_stream.gfx stays:
the HUD's, not the loading screens'.

<folder> holds one sub-folder per pack, each with its dlc.rpf: vihud, vihudfonts
and vihudanims. Legacy and Enhanced need different dlcpacks: the Enhanced ones
are converted to the gen9 resource format. The packages carry the scripts,
ViMinimap.asi and the HUD packs.

There are no Lucia packages any more: her model is someone else's paid work,
shared without their permission, so it isn't ours to publish (removed from
every release on 2026-10-22).

The HUD packages also register their packs, which the separate RegisterPatch
did up to 2.5.5: oiv/register.xml goes in place of <!-- REGISTER -->, after
every file. It raises four gameconfig.xml pools and MaxExtraPedModelInfos to
what the HUD needs, never lowering one a bigger mod set higher (Rebalanced
Dispatch Enhanced's are far higher): each value's element gets a scratch child,
the <replace> finds the value when it's lower and the scratch when it isn't,
and the <remove> takes whichever is left over (the scratch, or the second copy
the replace put in its place). It adds each pack to dlclist.xml
once. Each pack's <add> targets Paths when the pack isn't listed yet and an
empty <ViHudScratch /> when it is, and the scratch element is removed at the
end. That way every step finds its node: OpenIV calls the install FAILED when
one doesn't ("Unable to find XML Node"), which a plain guarded add did on
every update. The OIV installer for Enhanced runs all adds before the removes,
which this order needs too.

--frontend: Rockstar's common\\data\\ui\\frontend.xml, taken unchanged from the game's update\\update.rpf (the
same file for Legacy and Enhanced). The HUD packages and the HUD uninstallers need it.
- The HUD package installs a copy with GTA's own radar moved off the screen. The <minimap> entries minimap,
  minimap_mask, minimap_blur, bigmap, bigmap_mask, bigmap_blur and golf_courses get posX - 2.0, and the sizes stay
  ("Feed MUST match sizeX"). Story missions call DISPLAY_RADAR(true) every frame (Complications' main loop), which
  beats ViMinimap's DISPLAY_RADAR(false) when the mission's script runs later in the frame, so GTA's radar showed
  as a second, dark minimap next to the HUD's.
- The uninstaller puts Rockstar's file back.
- frontend.xml isn't well-formed XML (comments with "--", attributes with no space between them), so an OIV <xml>
  edit can't load it: the whole file goes in, as an <add> in register.xml / unregister.xml. Rockstar's file isn't
  in the repo; the build makes the HUD's copy from it.

--startscreen: every file in that folder goes into the game's
update\\update.rpf\\x64\\data\\cdimages\\scaleform_frontend.rpf (GTA6Hud's VI start
screen and our edits to Rockstar's movies). That archive is NG-encrypted, so
the package asks the installer (OpenIV, or the OIV Package Installer on
Enhanced) to do it, as the original package does: a nested <archive> in place
of <!-- STARTSCREEN --> in oiv/<edition>.xml. Legacy gets his landing page and
loading screens; Enhanced only the loading screens (its landing page is a
different movie), with the .ytd files in the gen9 format. A .ytd in the other
edition's format stops the build.

Both HUD packages are built with --startscreen too (Legacy from 2.7.2, Enhanced
from 2.8.0), a folder holding only the HUD's notification
movie: game_stream.gfx, taken from the vihud pack (dlc.rpf\\x64\\data\\cdimages\\
vihud.rpf; the same file for both editions). Legacy loads its feed movie from
this archive for the loading screen, before any pack, so the pack's copy alone
never replaced GTA's (the feed stayed under the 3D map). Enhanced did the same
once the loading screens were in that archive: its cards came out washed-out
grey (FeedBesideMap's numbers taken as background colours; seen 2026-11-05,
its mods copy held GTA's 28,854-byte game_stream.gfx). The loading screens
package adds other files to the same archive, so the two don't clash. With
NaturalVision Enhanced the game doesn't read the mods folder, so its players
copy that scaleform_frontend.rpf into onigiri\\platform\\data\\cdimages
(INSTALL-ENHANCED.md).

The package is a zip laid out like the original HUDs: assembly.xml and
icon.png at the top, the files under content/. assembly.xml comes from
oiv/<edition>.xml, with the <add> list generated from the files found here.

File names carry the version: the HUD packages the one in their <tag>
(GTA-VI-Inspired-HUD-2.5.5-Legacy.oiv).

Every file keeps its real modification time in the zip, and the installers
write that time. Script Hook V .NET loads scripts through .NET shadow copies
(%LOCALAPPDATA%\\assembly\\dl3) keyed on path and file time, so one fixed date
for every build made updates keep running the first version a game cached.
Only the standard library is used.
"""
import argparse
import hashlib
import os
import re
import sys
import time
import zipfile
from xml.sax.saxutils import escape

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
HUD_PACKS = ("vihud", "vihudfonts", "vihudanims", "vihudweapons")
# 3.0.0 beta test 4: the packs after those four, per edition, in dlclist order. The three skin packs hold GTA's own
# movies in VI's look (split out of vihud, build\c8_toggles\staged_vihudsplit); each also ships its dlc.rpf.off, the
# empty pack ViSetup.ps1 swaps in for GTA's own movie (it renames dlc.rpf to dlc.rpf.vi then). viphone is the white
# phone body (build\phone_white), Legacy only until its gen9 .ydr conversion.
SKIN_PACKS = ("vihudskin_hud", "vihudskin_pause", "vihudskin_switch")
MORE_PACKS = {"legacy": SKIN_PACKS + ("viphone",), "enhanced": SKIN_PACKS}
# Next to GTA5.exe / GTA5_Enhanced.exe. ViPreload.asi only loads DirectWrite and three Media Foundation helpers at game
# start (src/ViPreload): loaded mid-game, their static TLS could crash the game. ViSetup.ps1: switches the packs that
# can only change with the game closed (scripts\ViPacks.ini; run by hand from the GTA V folder).
ROOT_FILES = ("ViMinimap.asi", "ViPreload.asi", "ViSetup.ps1")


def edition_packs(edition):
    return HUD_PACKS + MORE_PACKS[edition]
# Already compressed, or too big to be worth deflating; the original packages store these.
STORED = {".rpf", ".png", ".mp3", ".ogg", ".dds", ".jpg"}
# Never packaged: player saves and caches the HUD writes at run time (_mirrored: GTA6Hud's flipped weapon icons;
# vi_ring: the slim jim ring frames GTA6Hud paints).
SKIP_DIRS = {"Save", ".muffled", "_mirrored", "vi_ring"}
# Never packaged either: logs and run-time files a scripts folder copied from a game would hold.
SKIP_SUFFIXES = (".log", ".tmp", ".bak", ".pdb", ".lastsystem.txt")
# Must never ship (debug tools): the build stops if one is in scripts\.
NEVER_SHIP = {"vimapprobe.dll"}
# A player's progress, which the mods write at run time outside the Save folders (SKIP_DIRS): never shipped, so an install
# can't overwrite it, and never in the uninstaller's deletes. The build stops if one turns up in scripts\ (a game's
# scripts folder copied into the repo). From the saves move (Documents\Rockstar Games\<edition>\GTA VI HUD) the mods
# write these there; the old copies in the game folder are only read once, to copy them over.
PLAYER_STATE = {
    "scripts\\hud\\challenges\\progress.txt", "scripts\\hud\\collectables\\found.txt",
    "scripts\\hud\\world\\compounds_state.txt", "scripts\\hud\\world\\goods.txt", "scripts\\hud\\weapons\\store_owned.txt",
    "scripts\\hud\\lucia\\state.txt", "scripts\\hud\\robbery\\state.txt", "scripts\\hud\\wardrobe\\owned.txt"}
PLAYER_STATE_MARKS = (".unreadable-", ".before_")
# Held back from the packages (2026-12-02): the 9 DLC weapon icons whose pictures have no confirmed origin. They stay in
# the repo; the uninstaller still deletes them, as 3.0.3 and earlier packages installed them.
HELD_BACK = {f"scripts\\hud\\weapons\\weapon_{w}.png" for w in (
    "battlerifle", "candycane", "compactemplauncher", "heavyrifle", "precisionrifle", "servicecarbine",
    "snowballlauncher", "tacticalsmg", "wm29pistol")}
# The 2.5 art is drawn from the vihudfonts pack's texture dictionaries (tools/build_txd.py);
# the PNGs those are built from stay in the repo, their manifests ship.
ART_PNGS = "scripts/ViExtras/Art/"
EDITIONS = ("legacy", "enhanced")
# The settings layer (see the notes at the top): the inis whose DLL syncs them (UsSync) before it reads them. Phase 1
# of 3.0 settings layer.md: GTA6Hud.ini (chain step 75), and ViExtras.ini, ViCustoms.ini, ViCrouch.ini and ViWasted.ini
# (src/Shared/ViUserSettings.cs through Base.cs; ViExtras bcd86ecc, ViCustoms abb340d5, ViCrouch b5f36edf, ViWasted
# 0337c174 on). An ini here without a syncing DLL would leave that DLL on code defaults (no live file on a fresh
# install). Not yet (phase 2): ViPacks.ini (ViSetup.ps1), MiniMap.settings, Hud\Radio\station_names.ini.
LAYER_INIS = ("GTA6Hud.ini", "ViExtras.ini", "ViCustoms.ini", "ViCrouch.ini", "ViWasted.ini")
DEFAULTS_DIR = "scripts\\Hud\\Defaults"
# <name>.force files (one per LAYER_INIS ini, edited by hand per release); a packaging script may point this elsewhere
FORCE_DIR = os.path.join(ROOT, "oiv", "settings")
STARTSCREEN_ARCHIVE = r"x64\data\cdimages\scaleform_frontend.rpf"
# --phone (3.0 beta 5): the VI phone (home screen, icons, wallpapers) as single files inside update.rpf's
# scaleform_generic.rpf, so the rest of GTA's 1726-file archive is never touched. The HUD package gets ours, the
# uninstaller GTA's own copies of the same files (the folder given to each).
PHONE_ARCHIVE = r"x64\data\cdimages\scaleform_generic.rpf"
# The VI pictures the GTA VI loading screens add to that archive (every version's), which their uninstaller deletes
LOADING_PICTURES = [f"viload_{i}.ytd" for i in range(12)] + ["viload_logo.ytd"]
# Never deleted by the uninstallers, which take off only what is the HUD's alone: other mods use LemonUI, and the
# standalone GTA VI MiniMap (3D Buildings) mod keeps its settings and learned map data in the same MiniMap.* files.
SHARED = {"scripts\\lemonui.shvdn3.dll", "scripts\\minimap.heights", "scripts\\minimap.levels",
          "scripts\\minimap.settings", "scripts\\minimap.water"}
# ViMinimap's run-time caches: the repo's copies are seeds, and the files grow as the player plays (tag-checked, so a
# stale one is rebuilt). A fresh install ships the seeds; --update leaves them out so an update keeps the grown ones.
# Never take the game folder's copies into the repo.
RUNTIME_CACHES = {"scripts\\minimap.heights", "scripts\\minimap.levels", "scripts\\minimap.water"}
# What GTA6Hud 2.1 installed that no version since has (its VIHud-2.1-Legacy/Enhanced.oiv, compared file by file):
# deleted by the HUD package and the uninstaller. Its Lucia packs (luciaped, luciaolf) stay: the guides have players
# put their own Lucia in that same luciaped folder.
OLD_LEFTOVERS = [
    "scripts\\Hud\\Lighting\\base_gta5\\w_neutral.xml",
    "scripts\\Hud\\Music\\track1.mp3",
    "scripts\\Hud\\Music\\track2.mp3",
    "scripts\\Hud\\Radio\\CustomMusic\\Devil Woman by Cliff Richard (Lyrics) [AJwwIDCeqoU].mp3",
    "scripts\\Hud\\Radio\\CustomMusic\\Prefab Sprout - Cars and Girls (Official Video) [jEJdfDD4dVg].mp3",
    "scripts\\Hud\\Radio\\CustomMusic\\Se Me Nota (Agarrame) [-uj9b1qcf0Y].mp3",
    "scripts\\Hud\\Radio\\CustomMusic\\SG Lewis, Robyn & Channel Tres - Impact [AOYRWZYnz7o].mp3",
    "scripts\\Hud\\Radio\\CustomMusic\\Tate McRae - Sports Car (Lyrics) - Vibe Music.mp3",
    "scripts\\Hud\\Radio\\CustomMusic\\Wanderlust - The Weeknd - US-UK.mp3",
    # GTA6Hud's muffled copies of those songs (a cache it makes again for whatever songs are there)
    "scripts\\Hud\\Radio\\CustomMusic\\.muffled\\6f3b788d.mp3",
    "scripts\\Hud\\Radio\\CustomMusic\\.muffled\\937d7ce1.mp3",
    "scripts\\Hud\\Radio\\CustomMusic\\.muffled\\9b11a201.mp3",
    "scripts\\Hud\\Radio\\CustomMusic\\.muffled\\aa0c6e0b.mp3",
    "scripts\\Hud\\Radio\\CustomMusic\\.muffled\\d858b3c2.mp3",
    "scripts\\Hud\\Radio\\CustomMusic\\.muffled\\ec2d166f.mp3",
]
# An older minimap plugin (older installs, or the standalone 3D minimap mod): loaded beside ViMinimap.asi, the two
# draw over each other and the icons flicker (iliuha, 2026-11-01). The HUD package deletes it; the uninstaller leaves
# it, as it may be that other mod's.
OLD_MINIMAP = ["MiniMap.asi", "MiniMapHudPresent.asi", "scripts\\MiniMap.dll"]


# GTA's own radar, off the screen: these frontend.xml <minimap> entries move this far left (screen widths)
RADAR_ENTRIES = ("minimap", "minimap_mask", "minimap_blur", "bigmap", "bigmap_mask", "bigmap_blur", "golf_courses")
RADAR_SHIFT = -2.0
FRONTEND_CONTENT = "ui/frontend.xml"
# GTA's own help box (HUD_HELP_TEXT, top left at posY 0) sat under the HUD's status bars, which end about 125 px down
# at 1080p (four rows; GTA6Hud.ini [TopLeft]); its tips were hidden behind them (GitHub #14).
# Moved down to 0.12 of the screen, level with GTA6Hud's own help box ([HelpText] Top 96 = 154 px).
HELP_TEXT_POSY = "0.12"
# GTA's notification feed (3.0): GTA draws the HUD's feed movie (game_stream.gfx) in the frame <GameStream> gives it,
# Rockstar's the left 15 % of GTA's 16:9 box (posX 0.0, sizeX 0.150), which the movie's 191 x 720 stage filled; a feed
# moved right was cut off there (2026-10). 3.0's movie is 2560 x 720 and puts the posts in the bottom-right corner as in
# GTA VI, so its frame is twice the box, half a box out on each side: the same scale, and any screen up to 32:9 inside
# (vi hud\\feedmove_patch\\vi_feedright.py). <position> and <posloading> (the loading screen) both.
FEED_FRAME = {"posX": "-0.5", "sizeX": "2.0"}


def radar_offscreen(text):
    """Rockstar's frontend.xml with GTA's own radar moved off the screen (see --frontend)."""
    moved = []

    def shift(m):
        line = m.group(0)
        name = re.search(r'name="([^"]+)"', line).group(1)
        if name not in RADAR_ENTRIES:
            return line
        x = float(re.search(r'posX="([^"]+)"', line).group(1))
        moved.append((name, x))
        return re.sub(r'posX="[^"]+"', 'posX="%s"' % format(x + RADAR_SHIFT, ".6f").rstrip("0").rstrip("."), line, count=1)

    out = re.sub(r'<data name="[^"]+"[^>]*/>', shift, text)
    out, n = re.subn(r'(<component name="HUD_HELP_TEXT"[^>]*?posY=")[^"]*(")', r"\g<1>" + HELP_TEXT_POSY + r"\g<2>", out, count=1)
    if n != 1:
        sys.exit("frontend.xml: HUD_HELP_TEXT not found once")
    block = re.search(r"<GameStream>.*?</GameStream>", out, re.S)
    if not block:
        sys.exit("frontend.xml: no <GameStream> block")
    feed, n = block.group(0), 0
    for tag in ("position", "posloading"):
        def frame(m):
            line = m.group(0)
            for k, v in FEED_FRAME.items():
                line = re.sub(k + r'="[^"]*"', '%s="%s"' % (k, v), line, count=1)
            return line
        feed, k = re.subn(r"<%s\b[^>]*/>" % tag, frame, feed, count=1)
        n += k
    if n != 2:
        sys.exit("frontend.xml: <GameStream> without <position> and <posloading>")
    out = out[:block.start()] + feed + out[block.end():]
    if sorted(n for n, _ in moved) != sorted(RADAR_ENTRIES):
        sys.exit(f"frontend.xml: expected the {len(RADAR_ENTRIES)} radar entries once each, found {[n for n, _ in moved]}"
                 " (is it already the HUD's copy?)")
    if any(x < -1.0 for _, x in moved):
        sys.exit("frontend.xml: the radar is already off the screen; pass Rockstar's own file")
    note = ("\t\t<!-- GTA VI-Inspired HUD: GTA's own radar (and its big map / golf map) sits 2.0 screen widths off the left\n"
            "\t\t     edge, because the HUD's minimap draws the minimap and story missions switch GTA's radar back on every\n"
            "\t\t     frame. Original posX: " + ", ".join(f"{n} {x:g}" for n, x in moved) + ". -->\n")
    out, n = re.subn(r'(<minimap v="[^"]*">\r?\n)', lambda m: m.group(1) + note, out, count=1)
    if n != 1:
        sys.exit("frontend.xml: no <minimap> block")
    return out


def read_frontend(path):
    raw = open(path, "rb").read()
    text = raw.decode("utf-8-sig")
    if "<minimap" not in text or "<frontend>" not in text:
        sys.exit(f"{path} isn't GTA's frontend.xml")
    return raw, text


def template(name):
    with open(os.path.join(ROOT, "oiv", f"{name}.xml"), encoding="utf-8") as f:
        return f.read()


def output_name(edition, part=""):
    xml = template(edition)
    m = re.search(r"<tag>[A-Z ]*?(\d+\.\d+\.\d+)</tag>", xml)
    if not m:
        sys.exit(f"oiv/{edition}.xml: no version in <tag>")
    return f"GTA-VI-Inspired-HUD-{m.group(1)}-{part}{edition.capitalize()}.oiv"


def collect_files(dlcpacks, edition):
    """Return (source path on disk, path inside content/, install path) for every file."""
    files = collect_scripts()
    add_packs(files, dlcpacks, edition_packs(edition))
    return files


def collect_scripts():
    """collect_files without the packs: the scripts and ViMinimap.asi."""
    files = []
    scripts = os.path.join(ROOT, "scripts")
    for dirpath, dirnames, filenames in os.walk(scripts):
        dirnames[:] = sorted(d for d in dirnames if d not in SKIP_DIRS)
        for name in sorted(filenames):
            src = os.path.join(dirpath, name)
            rel = os.path.relpath(src, ROOT).replace(os.sep, "/")
            if name.lower() in NEVER_SHIP:
                sys.exit(f"{rel} must not ship: take it out of scripts\\")
            if rel.replace("/", "\\").lower() in PLAYER_STATE or any(m in name.lower() for m in PLAYER_STATE_MARKS):
                sys.exit(f"{rel} is a player's progress (PLAYER_STATE): take it out of scripts\\")
            if name.lower().endswith(SKIP_SUFFIXES):
                continue
            if rel.startswith(ART_PNGS) and name.lower().endswith(".png"):
                continue
            if rel.replace("/", "\\").lower() in HELD_BACK:
                continue
            files.append((src, rel, rel.replace("/", "\\")))
    for name in ROOT_FILES:
        src = os.path.join(ROOT, name)
        if not os.path.isfile(src):
            sys.exit(f"missing {name}")
        files.append((src, name, name))
    return files


def ini_entries(data):
    """The settings of an ini as the layer reads them (UsParse): lower-case "section/key" -> trimmed value, the
    first of a duplicated key winning."""
    out = {}
    section = ""
    for raw in data.decode("latin-1").splitlines():
        line = raw.strip().lstrip("\u00ef\u00bb\u00bf\ufeff").strip()
        if not line or line.startswith((";", "#", "//")):
            continue
        if line.startswith("[") and "]" in line:
            section = line[1:line.index("]")].strip()
            continue
        if "=" not in line:
            continue
        key, value = line.split("=", 1)
        k = (section.strip() + "/" + key.strip()).lower()
        if k not in out:
            out[k] = (section.strip(), key.strip(), value.strip())
    return out


def previous_ini(path, name):
    """The live <name> a previous package shipped (an .oiv: content/scripts/<name>), or an ini file as it is."""
    if path.lower().endswith(".oiv"):
        with zipfile.ZipFile(path) as z:
            hits = [n for n in z.namelist() if n.replace("\\", "/").lower() == "content/scripts/" + name.lower()]
            if not hits:
                return None
            return z.read(hits[0])
    with open(path, "rb") as f:
        return f.read()


def changed_text(name, current, previous):
    """<name>.changed: every key whose value in a previous package's <name> differs from today's default."""
    now = ini_entries(current)
    olds = {}
    order = []
    for path in previous:
        data = previous_ini(path, name)
        if data is None:
            print(f"  {os.path.basename(path)}: no scripts\\{name}, skipped")
            continue
        for k, (sec, key, value) in ini_entries(data).items():
            if k not in now or now[k][2].lower() == value.lower():
                continue
            if k not in olds:
                olds[k] = (now[k][0], now[k][1], [])
                order.append(k)
            if value.lower() not in [v.lower() for v in olds[k][2]]:
                olds[k][2].append(value)
    lines = [f"; {name}: defaults that changed since the earlier packages (the settings layer drops an old default it",
             "; finds in a player's live ini once, instead of keeping it as their setting). Section/Key = old | old"]
    lines += [f"{olds[k][0]}/{olds[k][1]} = {' | '.join(olds[k][2])}" for k in order]
    return ("\r\n".join(lines) + "\r\n").encode("latin-1"), len(order)


def layer_files(files, release, previous):
    """The HUD package's files with each LAYER_INIS ini moved to Hud\\Defaults (D, .changed, .force): bytes in place of
    a source path for the generated ones."""
    out = []
    for src, content, install in files:
        name = install.split("\\", 1)[1] if install.lower().startswith("scripts\\") and install.count("\\") == 1 else None
        hit = next((n for n in LAYER_INIS if name and n.lower() == name.lower()), None)
        if hit is None:
            out.append((src, content, install))
            continue
        with open(src, "rb") as f:
            data = f.read()
        nlb = b"\r\n" if b"\r\n" in data else b"\n"
        bom = data.startswith(b"\xef\xbb\xbf")
        body = data[3:] if bom else data
        d = (b"\xef\xbb\xbf" if bom else b"") + f"; HudSettings = {release}".encode("ascii") + nlb + body
        base = f"{DEFAULTS_DIR}\\{hit}"
        out.append((d, base.replace("\\", "/"), base))
        changed, n = changed_text(hit, data, previous)
        out.append((changed, base.replace("\\", "/") + ".changed", base + ".changed"))
        force = os.path.join(FORCE_DIR, hit + ".force")
        if os.path.isfile(force):
            out.append((force, base.replace("\\", "/") + ".force", base + ".force"))
        print(f"  settings layer: {hit} -> {base} (release {release}; {n} changed defaults"
              f"{'; .force' if os.path.isfile(force) else ''})")
    return out


def uninstall_paths(edition):
    """What the uninstaller deletes, in order: ViMinimap.asi and the scripts DLLs, the packs, then everything else."""
    files = [install for _, _, install in collect_scripts() if install.lower() not in SHARED]
    first = [f for f in files if "\\" not in f or (f.count("\\") == 1 and f.lower().endswith(".dll"))]
    prefix = "mods\\" if edition == "enhanced" else ""
    packs = [f"{prefix}update\\x64\\dlcpacks\\{pack}\\dlc.rpf" for pack in edition_packs(edition)]
    # the skin packs' other two names: the empty stub, and the VI pack while ViSetup has it switched to GTA's movie
    packs += [f"{prefix}update\\x64\\dlcpacks\\{pack}\\dlc.rpf.{ext}" for pack in SKIN_PACKS for ext in ("off", "vi")]
    held =sorted("scripts\\Hud\\Weapons\\" + p.rsplit("\\", 1)[1] for p in HELD_BACK)
    layer = [f"{DEFAULTS_DIR}\\{n}{ext}" for n in LAYER_INIS for ext in ("", ".changed", ".force")]
    return first + packs + [f for f in files if f not in first] + layer + held + OLD_LEFTOVERS


def add_packs(files, dlcpacks, packs):
    for pack in packs:
        src = os.path.join(dlcpacks, pack, "dlc.rpf")
        if not os.path.isfile(src):
            sys.exit(f"missing {src}")
        files.append((src, f"dlcpacks/{pack}/dlc.rpf",
                      f"update\\x64\\dlcpacks\\{pack}\\dlc.rpf"))
        if pack in SKIN_PACKS:
            off = src + ".off"
            if not os.path.isfile(off):
                sys.exit(f"missing {off}")
            files.append((off, f"dlcpacks/{pack}/dlc.rpf.off", f"update\\x64\\dlcpacks\\{pack}\\dlc.rpf.off"))


# resource version in a .ytd's RSC7 header: Legacy's format, and Enhanced's gen9 one
YTD_VERSION = {"legacy": 13, "enhanced": 5}


def collect_startscreen(edition, folder):
    """(source path, path inside content/, name inside scaleform_frontend.rpf) for every start screen file."""
    names = sorted(n for n in os.listdir(folder) if os.path.isfile(os.path.join(folder, n)))
    if not names:
        sys.exit(f"no files in {folder}")
    for n in names:
        if n.lower().endswith(".ytd"):
            with open(os.path.join(folder, n), "rb") as f:
                head = f.read(8)
            version = int.from_bytes(head[4:8], "little") if head[:4] == b"RSC7" else None
            if version != YTD_VERSION[edition]:
                sys.exit(f"{n} is resource version {version}; {edition} needs {YTD_VERSION[edition]}")
    return [(os.path.join(folder, n), f"startscreen/{n}", n) for n in names]


def collect_phone(edition, folder):
    """(source path, path inside content/, name inside scaleform_generic.rpf): same checks as the start screen."""
    return [(src, "phone/" + n, n) for src, _, n in collect_startscreen(edition, folder)]


def more_adds(edition):
    """dlclist.xml adds for the edition's extra packs (MORE_PACKS), in register.xml's scratch pattern: no duplicate
    line if one is already there."""
    return "\n".join(
        f"        <add xpath=\"/SMandatoryPacksData/Paths[not(Item[.='dlcpacks:/{p}/'])] | /SMandatoryPacksData/ViHudScratch\" "
        f"append=\"Last\">\n          <Item>dlcpacks:/{p}/</Item>\n        </add>" for p in MORE_PACKS[edition])


def assembly_xml(edition, files,startscreen, name=None, deletes=(), startscreen_deletes=(), phone=()):
    xml = template(name or edition)
    # 2026-12-08 (ERR_SYS_INVALIDRESOURCE_5 after the wrong edition's package): the OIV Package Installer
    # (CodeWalker.OIVInstaller, Enhanced's installer) reads <gameversion> (any depth, "enhanced"/"legacy") and then
    # opens the Enhanced folder it saved, and marks a Legacy folder "Package requires GTA V Enhanced" (a warning: it
    # still installs if the player insists). Enhanced packages only: OpenIV (Legacy's installer) is untested with it.
    if edition == "enhanced" and "<gameversion>" not in xml:
        if xml.count("<metadata>") != 1:
            sys.exit(f"oiv/{name or edition}.xml: expected one <metadata>")
        xml = xml.replace("<metadata>", "<metadata>\n    <gameversion>Enhanced</gameversion>", 1)
    if phone:
        lines = ['    <archive path="update\\update.rpf" createIfNotExist="True" type="RPF7">',
                 f'      <archive path="{PHONE_ARCHIVE}" createIfNotExist="False" type="RPF7">']
        lines += [f'        <add source="{escape(content.replace("/", chr(92)))}">{escape(n)}</add>' for _, content, n in phone]
        lines += ['      </archive>', '    </archive>']
        i = xml.rfind("  </content>")
        if i < 0:
            sys.exit(f"oiv/{name or edition}.xml has no </content>")
        xml = xml[:i] + "\n".join(lines) + "\n" + xml[i:]
    if "<!-- UNREGISTER -->" in xml:
        with open(os.path.join(ROOT, "oiv", "unregister.xml"), encoding="utf-8") as f:
            xml = xml.replace("    <!-- UNREGISTER -->", f.read().rstrip("\n"))
        # adds first (scratch pattern), so each remove finds its line even where a pack was never registered
        xml = xml.replace("        <!-- MORE ADDS -->", more_adds(edition))
        xml = xml.replace("        <!-- MORE PACKS -->", "\n".join(
            f"        <remove xpath=\"/SMandatoryPacksData/Paths/Item[.='dlcpacks:/{p}/']\" />" for p in MORE_PACKS[edition]))
    if "<!-- DELETES -->" in xml:
        xml = xml.replace("    <!-- DELETES -->", "\n".join(f"    <delete>{escape(d)}</delete>" for d in deletes))
    if "<!-- FILES -->" in xml:
        lines = [f'    <add source="{escape(content.replace("/", chr(92)))}">{escape(install)}</add>'
                 for _, content, install in files]
        xml = xml.replace("    <!-- FILES -->", "\n".join(lines))
    if "<!-- STARTSCREEN -->" in xml:
        block = ""
        if startscreen:
            lines = ['    <archive path="update\\update.rpf" createIfNotExist="True" type="RPF7">',
                     f'      <archive path="{STARTSCREEN_ARCHIVE}" createIfNotExist="False" type="RPF7">']
            lines += [f'        <add source="{escape(content.replace("/", chr(92)))}">{escape(name)}</add>'
                      for _, content, name in startscreen]
            # after the adds: the game's movies are back even if an installer stops at a delete
            lines += [f'        <delete>{escape(name)}</delete>' for name in startscreen_deletes]
            lines += ['      </archive>', '    </archive>']
            block = "\n".join(lines)
        xml = xml.replace("    <!-- STARTSCREEN -->", block)
    elif startscreen:
        sys.exit(f"oiv/{edition}.xml has no <!-- STARTSCREEN --> place for --startscreen")
    if "<!-- REGISTER -->" in xml:
        with open(os.path.join(ROOT, "oiv", "register.xml"), encoding="utf-8") as f:
            xml = xml.replace("    <!-- REGISTER -->", f.read().rstrip("\n"))
        xml = xml.replace("        <!-- MORE ADDS -->", more_adds(edition))
    elif name is None:
        sys.exit(f"oiv/{edition}.xml has no <!-- REGISTER --> place for the pack registration")
    return xml


def zip_time(src=None):
    t = time.localtime(os.path.getmtime(src) if src else time.time())
    return (max(t.tm_year, 1980), t.tm_mon, t.tm_mday, t.tm_hour, t.tm_min, t.tm_sec)


def write_entry(zf, arcname, data=None, src=None):
    ext = os.path.splitext(arcname)[1].lower()
    info = zipfile.ZipInfo(arcname, date_time=zip_time(src))
    info.compress_type = zipfile.ZIP_STORED if ext in STORED else zipfile.ZIP_DEFLATED
    info.external_attr = 0o644 << 16
    if data is not None:
        zf.writestr(info, data)
        return
    info.file_size = os.path.getsize(src)
    with open(src, "rb") as fin, zf.open(info, "w", force_zip64=info.file_size > 0x7FFFFFFF) as fout:
        while True:
            chunk = fin.read(1 << 22)
            if not chunk:
                break
            fout.write(chunk)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("edition", choices=EDITIONS)
    ap.add_argument("--dlcpacks", help="folder with vihud/, vihudfonts/, vihudanims/ and vihudweapons/")
    ap.add_argument("--startscreen", help="folder of files for update.rpf's scaleform_frontend.rpf")
    ap.add_argument("--phone", help="folder of files for update.rpf's scaleform_generic.rpf (ours for the HUD "
                                    "package, GTA's own for the uninstaller)")
    ap.add_argument("--loadingscreens", action="store_true", help="build the optional loading screens package only")
    ap.add_argument("--uninstall", action="store_true", help="build the uninstaller")
    ap.add_argument("--frontend", help="Rockstar's common/data/ui/frontend.xml from the game's update.rpf "
                                       "(the HUD package and the HUD uninstaller)")
    ap.add_argument("--out", default=os.path.join(ROOT, "build"))
    ap.add_argument("--name", help="the package's file name (e.g. 3.0_beta_test_Legacy.oiv) instead of the versioned one")
    ap.add_argument("--update", action="store_true", help="an update package: leave out ViMinimap's run-time caches "
                                                         "(RUNTIME_CACHES) so a player's grown copies stay")
    ap.add_argument("--release", help="the settings layer's release name (\"; HudSettings = <release>\" in each "
                                      "Hud\\Defaults ini); default: the version in <tag>")
    ap.add_argument("--previous", nargs="*", default=[], help="earlier packages (.oiv) or their live inis, for "
                                                               "Hud\\Defaults\\<name>.changed")
    ap.add_argument("--no-layer", action="store_true", help="ship the live inis as before (no Hud\\Defaults)")
    args = ap.parse_args()
    if not os.path.abspath(args.out).startswith(os.path.join(ROOT, "build")):
        ap.error("--out must be inside the repo's build folder")

    startscreen = []
    deletes = []
    startscreen_deletes = []
    part = ""
    if args.update and (args.uninstall or args.loadingscreens):
        ap.error("--update is for the HUD package only")
    if args.uninstall and args.loadingscreens:
        if not args.startscreen or args.dlcpacks:
            ap.error("--uninstall --loadingscreens needs --startscreen (Rockstar's movies) and no --dlcpacks")
        files = []
        name = f"uninstall-loadingscreens-{args.edition}"
        startscreen_deletes = LOADING_PICTURES
        part = "Uninstall-LoadingScreens-"
    elif args.uninstall:
        if args.startscreen or args.dlcpacks:
            ap.error("--uninstall takes no --dlcpacks or --startscreen")
        files = []
        name = f"uninstall-{args.edition}"
        deletes = uninstall_paths(args.edition)
        part = "Uninstall-"
    elif args.loadingscreens:
        if not args.startscreen:
            ap.error("--loadingscreens needs --startscreen")
        files = []
        name = f"loadingscreens-{args.edition}"
        part = "LoadingScreens-"
    else:
        if not args.dlcpacks:
            ap.error(f"{args.edition} needs --dlcpacks")
        # The notification movie (see the notes at the top): the 3.0 / 3.0.1 beta packages were built without it, and
        # Legacy's feed went back under the 3D map. A HUD package can't be built without it now.
        if not args.startscreen or not os.path.isfile(os.path.join(args.startscreen, "game_stream.gfx")):
            ap.error(f"{args.edition} needs --startscreen <folder holding game_stream.gfx from the vihud pack>")
        files = collect_files(args.dlcpacks, args.edition)
        if args.update:
            files = [f for f in files if f[2].lower() not in RUNTIME_CACHES]
        if not args.no_layer:
            release = args.release or re.search(r"(\d+\.\d+\.\d+)", output_name(args.edition)).group(1)
            files = layer_files(files, release, args.previous)
        name = None
        # A skin pack ViSetup switched to GTA's movie has the old VI pack as dlc.rpf.vi. ViSetup reads that name as
        # "switched to GTA", so after this package writes the new dlc.rpf (and resets ViPacks.ini to VI) it would move
        # the old pack back over the new one. The update starts every skin at VI: the stale .vi goes.
        prefix = "mods\\" if args.edition == "enhanced" else ""
        deletes = OLD_MINIMAP + OLD_LEFTOVERS + [f"{prefix}update\\x64\\dlcpacks\\{p}\\dlc.rpf.vi" for p in SKIN_PACKS]
    if args.startscreen:
        startscreen = collect_startscreen(args.edition, args.startscreen)
    phone = []
    if args.phone:
        if args.loadingscreens:
            ap.error("--phone is for the HUD package and its uninstaller")
        phone = collect_phone(args.edition, args.phone)
    # the HUD package and its uninstaller carry frontend.xml (register.xml / unregister.xml add it to update.rpf)
    frontend = None
    if not args.loadingscreens:
        if not args.frontend:
            ap.error("--frontend (Rockstar's frontend.xml from update.rpf) is needed for the HUD package and its uninstaller")
        raw, text = read_frontend(args.frontend)
        if "GTA VI-Inspired HUD" in text:
            ap.error("--frontend is the HUD's copy; pass Rockstar's own (from the game's update.rpf, not the mods copy)")
        frontend = raw if args.uninstall else radar_offscreen(text).encode("utf-8")
    elif args.frontend:
        ap.error("--loadingscreens packages don't take --frontend")

    os.makedirs(args.out, exist_ok=True)
    out = os.path.join(args.out, args.name or output_name(args.edition, part))
    tmp = out + ".part"
    with zipfile.ZipFile(tmp, "w", allowZip64=True) as zf:
        write_entry(zf, "assembly.xml", data=assembly_xml(args.edition, files, startscreen, name, deletes, startscreen_deletes, phone).encode("utf-8"))
        write_entry(zf, "icon.png", src=os.path.join(ROOT, "oiv", "icon.png"))
        for src, content, _ in files + startscreen + phone:
            if isinstance(src, bytes):
                write_entry(zf, "content/" + content, data=src)
            else:
                write_entry(zf, "content/" + content, src=src)
        if frontend is not None:
            write_entry(zf, "content/" + FRONTEND_CONTENT, data=frontend)
        if not files and not startscreen and not phone and frontend is None:
            write_entry(zf, "content/PLACEHOLDER", data=b"OpenIV needs a content folder; this package installs nothing.\r\n")
    os.replace(tmp, out)

    sha = hashlib.sha256()
    with open(out, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 22), b""):
            sha.update(chunk)
    extra_note = f" + {len(startscreen)} start screen" if startscreen else ""
    if phone:
        extra_note += f" + {len(phone)} phone"
    if deletes or startscreen_deletes:
        extra_note += f" + {len(deletes) + len(startscreen_deletes)} deletes"
    print(f"{out}  {os.path.getsize(out):,} bytes  {len(files)} files{extra_note}  sha256 {sha.hexdigest()}")


if __name__ == "__main__":
    main()
