# AGENTS.md: GTA VI-Inspired HUD

Handoff notes for whoever takes this project over, person or coding agent. Updated 2026-12-30.

## What this is

A mod for **GTA V single player on PC** (Legacy and Enhanced editions) that makes the game look and play like GTA VI:
HUD, minimap, weapon wheel, pause menu and 3D pause map, phone, wanted system and police, car break-ins and the fence,
talking to people (Greet / Antagonize / Defuse), inventory, shops, robberies and more. Made by Geckomacabre. It builds on
FBICat's original VI HUD (`GTA6Hud.dll`), used with permission.

- Releases: **3.0 beta 14** is Latest; **3.0 beta 15** is a pre-release and has not been played; **2.8.2** is the last finished version.
- It runs on Script Hook V and Script Hook V .NET (nightly, API 3.7). Scripts are .NET Framework 4.8, x64.

## Read this first

1. **`main` holds beta 15:** source, tools, inis, art and the exact DLLs of the beta 15 packages.
2. **Two DLLs have no source.** `GTA6Hud.dll` and `ViMinimap.dll` are closed binaries. Every change to them is an IL
   patch: a small C# helper compiled and copied into the DLL with a Mono.Cecil patcher. See "Patching the closed DLLs".
3. **`build\` is not in git.** Paths below that start with `build\` are work folders: package scripts, game packs
   (`dlcpacks`), baked map data. They come in a separate handoff archive. Without it, take the packs out of the released OIVs.
4. **First job: play beta 15.** Its city minimap (on by default, `MiniMap.settings CityMap=1`) and the pause map in the
   same style have never run in the game. It adds a second D3D11 device, and there are unexplained driving crashes with
   `d3d11.dll` in the log. Test FPS with it on and off, a long city drive, alt-tab, a resolution change and both pause maps.

| DLL | Source | Beta 11 build (sha256 prefix, for reference) |
|---|---|---|
| `GTA6Hud.dll` | none; `tools\il_patch\chain\NN_name` (last step `123_vibeta11`) | `597d218f` |
| `ViMinimap.dll` | none; `tools\il_patch\viminimap*` | `b0f58c2b` |
| `ViExtras.dll` | `src\ViExtras` | `4daf0978` |
| `ViMap3D.dll` | `src\ViMap3D` | `743e4e2d` |
| `ViSwitch.dll`, `ViWasted.dll`, `ViCustoms.dll`, `ViCrouch.dll` | `src\<name>` | see `build_final.py` |

## Layout

| Path | What |
|---|---|
| `src\` | Our own C# projects. `ViExtras` is the big one (Memory, Wanted, Inventory, Phone, Radio, Robbery, Core\HudMenu = the F7 HUD OPTIONS menu). `ViMap3D` is the 3D pause map and the bridge to the city minimap renderer. |
| `scripts\` | What the packages install: inis, `MiniMap.settings`, `Hud\` (art, `Lang\` translations, `World\places.txt`). |
| `tools\il_patch\` | The patcher, the patch chain for `GTA6Hud.dll`, the `viminimap*` stubs, `jit\` (JIT check) and `README.txt` (every step and command, in order). |
| `tools\il_check\` | Checks a patched DLL for members it may not access and for new call cycles. |
| `tools\vimap\` | Native D3D11 renderer for the new city minimap (`vimap.dll`), an offline preview program, `hooktest` (runs the minimap's own draw code outside the game) and the preview-sheet scripts. |
| `tools\mapbake\` | Bakes the city (buildings, ground, masks) from the game's files for `vimap`. |
| `tools\build_oiv.py` | Builds the OIV packages from `oiv\*.xml` and `scripts\`. |
| `tools\lang\` | `english.txt`, the strings the translations key on. |
| `oiv\` | Install and uninstall scripts for both editions; `register.xml` (dlclist and gameconfig pools). |
| `build\` | Work folders. `pkg_bNN\` = one beta's package build. `b12_city\` = the staged city minimap. `mapbake\` = baked city data. |
| `CHANGELOG.md` | Player-facing list of every change, newest first. Every fix names its ini switch. |

## Building

- **Our DLLs:** `dotnet build src\<Project> -c Release` (.NET Framework 4.8). `src\Directory.Build.props` strips debug paths.
- **A new `GTA6Hud.dll` step:** copy the newest `tools\il_patch\chain\NN_name` to a new number, write the helper, then the
  four commands in `tools\il_patch\README.txt` (build patcher, `publicize`, build helper, `patch`). Input is the current
  head DLL; output becomes the new head.
- **Checks on every patched DLL, before it goes anywhere:**
  - `tools\il_patch\jit`: JIT-compiles every method outside the game. The bar is `0 failed`.
  - `tools\il_check`: no disallowed access, no new call cycles against the previous head.
- **Packages:** copy `build\pkg_b11\build_final.py` to a new `pkg_bNN`, update the md5 table, run it with `--dry` first.
  It writes four OIVs (Legacy, Enhanced and both uninstallers) to `out_final`.
- **Before anything is published:** `blocklist_scan.py` (in the handoff archive) on the OIVs (its header gives the arguments; it needs the
  `vml` scanner it names). Nothing private may ship.

### Patching the closed DLLs: rules that bite

- Helper method named `GTA6Hud__X` replaces `GTA6Hud.X`; `ViCore__X` stands for the original (kept as `XCore`); anything
  else is added to the class as static.
- The copier cannot take lambdas, LINQ, iterators, string switches, field initializers, static constructors, `foreach`
  over a `List`, `List.ToArray()` or `Dictionary.TryGetValue`. Write plain loops.
- Each step has a marker field so it cannot be applied twice.
- The minimap draws on a background thread (`Overlay.RenderMain` → `Renderer.Render`). No game natives there.

## Project rules (from the original author)

- **Everything is switchable.** Each feature and each behaviour change gets its own ini key, with the old behaviour as
  one of its values ("False: as before"), and every key is rebindable. The player must be able to go back to plain
  GTA V piece by piece.
- **The public 3.0 is the exact files of a beta that testers ran and confirmed,** repackaged. Never ship an untested build.
- **Never say "fixed in game" without seeing it in the game.** Say "built and checked offline" when that is the truth.
- **No commits, pushes, releases, pull requests, issues or comments** unless the owner asks for that one action.
- **Back up before writing into the game folder.** Do not launch the game or send it input without the owner's OK.
- **Privacy:** no tester names, quotes, logs, saves or personal paths in this repo, the inis, the changelog, code
  comments or packages.
- **Credits:** ported work is credited and keeps its licence (see `LICENSE` and the README's list).
- Settings must survive updates: the inis ship as defaults under `scripts\Hud\Defaults\` and the live ini is built from
  them plus the player's own keys (`tools\build_oiv.py`, top comment).
- The FiveM version is a separate repo and is on hold.

## State on 2026-12-30

- **Beta 14** (Latest): posted to testers on 12-27.
- **Beta 15** (`tools\il_patch\chain\126_vilight`, top of `CHANGELOG.md`): notifications, the wanted minimap by day and the
  giant phone were seen fixed in the game on Legacy. Everything else in it was checked offline only: patched DLLs JIT clean,
  install / reinstall / uninstall pass on Legacy. Enhanced was not run at all.
- **City map:** renderer `tools\vimap` (own off-screen D3D11 device), game side `src\ViMap3D\CityMap.cs`, ViMinimap patch
  `tools\il_patch\viminimap_city`, data `scripts\ViMap3D\*.bin` baked by `tools\mapbake`. If it fails it draws the old map.
  Colours come from Project IV6 (CC BY-NC-SA 4.0, credited in the README).
- **Still open:** driving crashes, Enhanced stutter or crash in the city with NVE, a one-off 4 second freeze in
  `InteractMarkers`, the mask shop and shops with no staff, HUD OPTIONS rows and translations for the newest keys.
- **Asked for, not built:** a switch for the bank and robbery systems, safe cracking, a body armour slot, raising honor in game.

## Older list: where beta 11 still needed work

Beta 13 to 15 worked on several of these; check `CHANGELOG.md` before starting on one.

**Blocking the public 3.0**
1. Find out why beta 11's key fixes fail for a tester: E / D-pad Right at GTA's own spots (barbers, wardrobes, beds),
   character switch in a vehicle on a pad, headlights on a tap, the punch camera. `src\ViExtras` was read and no longer
   takes the key on foot outside its own prompts, so look at `GTA6Hud.dll`'s own prompts (steps 122 and 123) and at the
   tester's install and logs.
2. Crashes after seconds to minutes while driving or in traffic, reported by several players. The two who sent logs
   are on 2.8.x; the others did not give a version. Not diagnosed.
   The minimap's own D3D11 presenter is the first suspect. Settle this before shipping the city map, which adds a
   second D3D11 device.
3. Two possible beta 11 regressions in `src\ViExtras\Memory`: no Greet / Antagonize at all (check `TalkWhileWanted`),
   and no spoken line on a second greet (check `PlayerLinesVary` and its miss counting in `MemoryUtil.cs`).
4. Then a beta 12, a tester pass, and only then the public package from those same files.

## Every open report, as of 2026-12-20

Thirty-six items from testers and players. None has been reproduced in the game. "b12" marks the four that the
beta 12 test build (`build\pkg_b12`, made 2026-12-20, not seen in game, not posted) tried to fix; treat those as
attempts until a tester confirms them. Items 1 to 4, 9, 10 and 34 block the public 3.0.

**Keys and controller**
1. E / D-pad Right does nothing at GTA's own spots (barber, tattoo, wardrobe, bed, couch and TV, bong, golf, tennis).
   Reported still broken on beta 11, Legacy, Xbox pad. `src\ViExtras` no longer takes the key; look at `GTA6Hud.dll`'s
   own prompts (chain steps 122, 123). b12: `[Switcher] RespectHelp` (pad, on foot, while a help message shows).
2. Character switch in a vehicle on a pad (D-pad Right + RB) still fails. `src\ViSwitch`, `[Switcher] PadVehicleRbSteps`.
3. Headlights need a hold instead of a tap of D-pad Right. `[WeaponWheel] HeadlightsOnTap`. b12: `ReleaseTap`.
4. The punch camera is still wrong (no detail given).
5. An LT / RT camera bug (no detail given).
6. Keyboard: Right arrow opened the weapon wheel while driving. Fixed in beta 11 (`[Wheel] VehicleOpenPadOnly`); unconfirmed.
7. HUD keys fire while GTA's cheat box is open (typing "up" opened the options menu). b12: `[HudOptions] RespectTyping`,
   options menu only; other hotkeys not checked.
8. On an Xbox pad the pause menu and map prompts still use PlayStation art.

**Talking to people** (`src\ViExtras\Memory`)
9. No Greet / Antagonize at all for one tester. Check `TalkWhileWanted` and the "focus: nobody picked" log line.
10. No spoken line on a second greet or antagonize. b12: `[Memory] KeepSpeechRetries`.

**Vehicles and money**
11. Vehicle menu: changing seat makes the radio play for a moment, then cut out.
12. Front-trunk cars (Adder, 9F): the trunk prompt is at the engine end.
13. Outfits and accessories show only at the personal vehicle's trunk; players think the option is gone.
14. The $20,000 wallet cap: the ATM says "wallet is full", and on 2.8.2 it blocks registering dearer cars.
15. A registered car is not stored anywhere; players ask how to keep it or put it in a garage.

**Police and the world**
16. "The police perform poorly" (one tester, no detail).
17. Bodies stay on the ground a long time. `GTA6Hud.ini [Bodies]`.
18. A bank customer stuck kneeling in a Fleeca lobby.
19. Picking up a body pushed the player through a wall into a closed building.
20. Body armour cannot be bought at the gun store.
21. "The phone crashes the game" (no detail).
22. GTA V's own wanted music cannot be chosen.

**HUD and menus**
23. The VI pause menu sometimes gives way to GTA's own (one tester, as Franklin).
24. Notifications drawn too high on the left, or not at all, for some players.
25. `GTA6Hud.ini StatusBars = False` flips back to True at the next start.
26. The status bars overlap GTA's top-left help text.
27. VI pause map: no purchasable-business blips, no character mission blips, no names on waypoints.
28. With GTA V branding on, the ATM background still says BuckMe.
29. The weapon wheel does not fit every weapon slot (no detail).
30. No weapons shown on the character's back (one report, version unclear).

**Minimap**
31. The route is slow after a waypoint is set, shows turns late, vanishes for a second, or points the wrong way.
32. While the stars flash the whole minimap stays dark blue.
33. "Improve the map": several people ask for the look the staged city minimap gives.

**Stability and install**
34. Crashes after seconds to minutes while driving or in traffic (seven reports; see item 2 under "Blocking").
35. The uninstaller leaves the font and the email background.
36. Black screen and crash on load next to VisualV, Menyoo and a world-expansion mod (one report, no log).

**Requests, not bugs:** plain GTA V HUD with only the VI interactions; one key straight to the map; hide the VI shop UI
in stores and Los Santos Customs on keyboard; a 3D pause map; a switch for airport guards; hit markers that
incapacitate; Jason / Lucia menu art; air suspension at Los Santos Customs.

## How to verify without the game

Most of this project is checked offline: launching the game needs the owner's OK, and the in-game pass is the testers'.
- jit and il_check for patched DLLs (above).
- `tools\vimap\hooktest`: runs `ViMinimap.dll`'s real draw code to a PNG; compare patched against unpatched.
- `tools\hudframe`: an offline model of where each HUD block lands on a screen (see `hudframe.csproj` for how to run it).
- OIV packages: build with `--dry`, read the log, then test-install into a copy of a game folder, never the real one.

State plainly which of these you ran and that the result was not seen in the game.
