GTA6Hud.dll and ViMinimap.dll have no source here: fixes to them are IL patches, made from 2.8.2's DLLs.

gta6hud\    a stand-in GTA6Hud class: ViBoundKey, the key a GTA control is bound to, for the prompts
gta6hud_pause\  a stand-in GTA6Hud class: PmTxdReady + ViPmGiveUp, GTA's pause menu when vipause doesn't load (issue #4)
viminimap\  a stand-in MiniMap class: the route's start (SmoothFromCar, StartAtCar)
patcher\    copies a stub's methods into the real DLL (Mono.Cecil), maps every member to the real one by name, adds
            the fields the real class lacks, and can point a field store or a call at a new method, or wrap a
            prompt's key string in a call
..\render\keys.py  the key pictures the HUD has no picture for (scripts\Hud\Keys), in his style

The 4th argument is a folder holding ScriptHookVDotNet3.dll. The patcher stops if a method it adds is already there,
or if a method doesn't hold the number of key strings expected.

  dotnet build tools\il_patch\gta6hud -c Release
  dotnet build tools\il_patch\viminimap -c Release

  dotnet run --project tools\il_patch\patcher -c Release -- <2.8.2 GTA6Hud.dll> tools\il_patch\gta6hud\bin\Release\GTA6Hud.dll <out GTA6Hud.dll> D:\Games\GTAV GTA6Hud.GTA6Hud --add ViBoundKey,KeyName --wrapper ViBoundKey --wrap-key DrawVehiclePrompt:F:23:1,RunOpenTrunk:E:51:2,RunOpenTrunk:R:45:1,DrawCustoms:W:71:1,UpdateStoreHoldUpBag:RMB:25:1

  then on that output (57c4e929), the pause menu's fallback:
  dotnet build tools\il_patch\gta6hud_pause -c Release
  dotnet run --project tools\il_patch\patcher -c Release -- <57c4e929 GTA6Hud.dll> tools\il_patch\gta6hud_pause\bin\Release\GTA6Hud.dll <out GTA6Hud.dll> D:\Games\GTAV GTA6Hud.GTA6Hud --replace PmTxdReady --add ViPmGiveUp

  then on that output (43c07292), the story clothes pictures, the wardrobe camera and the stand prompt (-> ee88d36e):
  dotnet build tools\il_patch\gta6hud_thumbs -c Release
  dotnet run --project tools\il_patch\patcher -c Release -- <43c07292 GTA6Hud.dll> tools\il_patch\gta6hud_thumbs\bin\Release\GTA6Hud.dll <out GTA6Hud.dll> D:\Games\GTAV GTA6Hud.GTA6Hud --replace DrawThumb,UpdateWardrobeCamera --add ViStoryThumb,ViThumbSprite,ViJasonThumbTxd,ViStandPrompt --redirect-call DrawWardrobePrompt:DrawShopPrompt:ViStandPrompt
  The pictures themselves (vist_*.ytd) go into the vihudfonts pack: tools\storythumbs\addto.py.

  dotnet run --project tools\il_patch\patcher -c Release -- <2.8.2 ViMinimap.dll> tools\il_patch\viminimap\bin\Release\ViMinimap.dll <out ViMinimap.dll> D:\Games\GTAV MiniMap --add SmoothFromCar,StartAtCar --redirect-call FlushLine:SmoothLine:SmoothFromCar

  then on that output (7aca4c35), GTA VI's minimap by wanted state and the heat area (-> 4664f11a):
  dotnet build tools\il_patch\viminimap_wanted -c Release
  dotnet run --project tools\il_patch\patcher -c Release -- <7aca4c35 ViMinimap.dll> tools\il_patch\viminimap_wanted\bin\Release\ViMinimap.dll <out ViMinimap.dll> D:\Games\GTAV MiniMap --replace ViReadStars,ViWantedMode,ViWantedFill,ViWantedFillEase --add ViModeRgb,ViTint,ViSearchArea,ViUpdateSearchArea --redirect-call OnTick:UpdateSearchArea:ViUpdateSearchArea,ViPicMap:Renderer/DrawSearchAreaOnMap:ViSearchArea,Renderer/DrawMap:Renderer/DrawSearchAreaOnMap:ViSearchArea
  (--redirect-call: "Renderer/Method" is a method of the nested class; a static target can stand for an instance call
  when it takes the instance first; an optional 4th part is how many calls there are, all of them pointed)

  on GTA6Hud dbbbe687 (vi hud's barsvi_patch output), the pause map at night (-> bb496a73):
  dotnet build tools\il_patch\gta6hud_mapnight -c Release
  dotnet run --project tools\il_patch\patcher -c Release -- <dbbbe687 GTA6Hud.dll> tools\il_patch\gta6hud_mapnight\bin\Release\GTA6Hud.dll <out GTA6Hud.dll> D:\Games\GTAV GTA6Hud.GTA6Hud --add ViMapNightF,ViMapNightReady,ViMapTex,ViMapRect --redirect-call DrawPauseMap:PmTex:ViMapTex:2,DrawPauseMap:Rect:ViMapRect
  The night tiles (vix_mapnight.ytd: mn_/dn_, vi hud\mapnight_patch\night_map.py) go into the vihudfonts pack with
  tools\storythumbs\addto.py (Enhanced's converted to gen9 first).

3.0: the rest of the GTA6Hud chain (chain\NN_name, each a helper plus the patcher it was made with)
----------------------------------------------------------------------------------------------------
From bb496a73 on, each step is a "helper" project: its methods named GTA6Hud__Method replace GTA6Hud's Method, a
ViCore__Method stub stands for the original (kept as MethodCore), and everything else is added to GTA6Hud.GTA6Hud.
Each step keeps the patcher it was built with (chain\NN\patcher, Mono.Cecil): they differ only in the helper name and
the marker field that stops a second run ("already patched"). Steps 05 and 07 were stub patches with the patcher above.

Every helper step is the same four commands, run in a work folder holding a copy of chain\NN (helper\, patcher\) and
build\in\ with the step's input GTA6Hud.dll, ScriptHookVDotNet3.dll and LemonUI.SHVDN3.dll (any SHVDN 3 folder; the
game folder isn't needed):

  dotnet build patcher -c Release -o patcher\bin\out
  patcher\bin\out\patcher.exe publicize build\in\GTA6Hud.dll build\ref\GTA6Hud.dll build\in
  dotnet build helper -c Release -o build\helper
  patcher\bin\out\patcher.exe patch build\in\GTA6Hud.dll build\helper\<Helper>.dll build\out\GTA6Hud.dll build\in

Then check it: jit\ (copy the DLL next to ScriptHookVDotNet3.dll and LemonUI.SHVDN3.dll, run it from that folder:
jit GTA6Hud.dll GTA6Hud.GTA6Hud) JIT-compiles every method outside the game; "0 failed" is the bar.

  step  folder           helper         in -> out              what
  01    (above)          gta6hud_mapnight  dbbbe687 -> bb496a73  the pause map at night
  02    02_pausevi       ViPauseVi      bb496a73 -> 349c355e   GTA VI's pause menu (System menu, tabs, Help, Settings)
  03    03_barspeek      ViBarsPeek     349c355e -> 9e8029e6   the status bars only when they matter ([TopLeft] BarsWhenNotFull)
  04    04_microgame     ViSlimMeter    9e8029e6 -> b81f05db   GTA VI's meter microgame for the slim jim
  05    gta6hud_starlook (stub)         b81f05db -> bfdeb76c   the grey hollow Visual Lost star (look 7)
        dotnet build tools\il_patch\gta6hud_starlook -c Release
        dotnet run --project tools\il_patch\patcher -c Release -- <b81f05db> tools\il_patch\gta6hud_starlook\bin\Release\GTA6Hud.dll <out> <SHVDN folder> GTA6Hud.GTA6Hud --replace ViStarsRow --add _viStarGreyHollow
        (reconstructed from the stub's "added / replaced" sections; the original command wasn't kept)
  06    06_safedial      ViSafeDial     bfdeb76c -> d7e1f57a   GTA VI's safe dial, the meters' mauve track
  07    gta6hud_moneyvi  (stub)         d7e1f57a -> 2d7e3fdd   money rows only when they matter, pickup notes, loot prompts
        Replaced: UpdateCashState (its original kept as UpdateCashStateCore), DrawInventoryNotices. Added: ViMoneyConfig,
        ViNote, ViCashRows, ViLootFocused, ViLootKey, ViLootDots, ViIcon, ViLootLabel, with the calls in
        DrawTopRightCluster (DrawCashRow -> ViCashRows) and DrawWorldMarker (DrawFocusedWorldMarker -> ViLootFocused,
        DrawListDots -> ViLootDots) pointed at them. The "...Core" rename needs a ViCore__-style copier (any chain
        patcher from 08 on), not the stub patcher above; the original command wasn't kept.
  08    08_peekpreview   ViPeekPreview  2d7e3fdd -> 899de302   the HUD peek and the bars' item preview as fields (Vending)
  09    09_alpha11       ViAlpha11      899de302 -> 2e216df6   3.0 alpha 1.1: the character tab and skills, GTA's vehicle name, the
                                                               waypoint during WASTED, robbery blips, the wheel's ammo
  10    10_carfix        ViCarFix       2e216df6 -> 0fac987c   own cars, registering, the fence's price, locked-car hints, the counter
  11    11_mapsnap       ViMapSnap      0fac987c -> fe92cfec   the pause map's cursor snaps to blips
  12    12_compassrow    ViRowIcons     fe92cfec -> f57b4f46   HUD OPTIONS' COMPASS row; the vehicle icons as GTA VI shows them
                                                               ([VehicleCard] IconsAlways). JIT 1796 compiled, 0 failed.
  13    13_hud30         ViHud30        f57b4f46 -> d9ce44ea   3.0 alpha 2: the stars at GTA VI's 26 px with their slide-in and shake
                                                               ([TopRight] ViStarSize, StarMotion), the notes' 20 px slide-in, the
                                                               vehicle rings at 34 / 30, the card bottom-right while ViExtras' radio
                                                               menu is open (ViCardRightUntil), registering at half the fence's price
                                                               ([Fence] RegisterShare). JIT 1803 compiled, 0 failed.
  14    14_mapsize       ViMapSize      d9ce44ea -> 3ca98020   the minimap column at GTA VI's 302 px: the vehicle card and the stack over
                                                               the map follow MiniMap.settings Gta6Size (OverlayMapWidth 302, the map's
                                                               top 168.5 px over its bottom). JIT 1803 compiled, 0 failed.
  15    15_tools         ViTools        3ca98020 -> 2f093d1e   the key cloner always owned ([KeyCloner] AlwaysOwned), no buy tips.
                                                               JIT 1806 compiled, 0 failed.
  16    16_pausehold     ViPauseHold    2f093d1e -> c7077f88   Esc in another script's menu (Leonida Customs, vending, the radio menu)
                                                               doesn't open the VI pause menu (ViPauseHoldUntil). JIT 1807 compiled, 0 failed.
  17    17_quitgame      ViQuitGame     c7077f88 -> de2bbaf0   QUIT GAME at the bottom of the pause menu's GAME list: asks QUIT GAME? (Quit /
                                                               Cancel), then the game's own QUIT_GAME. JIT 1813 compiled, 0 failed.
  18    18_betafix       ViBetaFix      de2bbaf0 -> e6816712   beta B2: a dropped gun is never taken for a dropped hat (FindDroppedHat);
                                                               B7: the bag's look comes off only with a valid variation (ViBagOff).
                                                               B5: other mods' blips on the pause map, as discs (RefreshMapBlips).
                                                               The heat area on the pause map (DrawPauseMapCore).
                                                               JIT 1817 compiled, 0 failed.
  19    19_vi303         ViVi303        e6816712 -> e07dc570   3.0.3: the fridge hold on store drink shelves, GTA VI's map filter icons in the
                                                               INDEX, GTA VI's text sizes (vehicle name 26, prompts 26)
  20    20_microfeel     ViMicroFeel    e07dc570 -> 78395ffb   the slim jim meter fills only while you move the stick / mouse: full rate
                                                               on the spot, a quarter off it, none when still. JIT 1824 compiled, 0 failed.
  21    21_recfix        ViRecFix       78395ffb -> 26343270   3.0.3 recordings check (items 4, 8): the slim jim fills from the right end in
                                                               0.35 s while you work the stick on the spot, drains off it (a white sliver
                                                               off it, nothing untouched); the key cloner is GTA VI's full ring from 12 o'clock
                                                               round the R stick (white and slow off the spot, pink and fast on it,
                                                               the spot wanders and the fill drops back). Replaced: ViSlimStep,
                                                               ViSlimRing, ViCloneTick, ViCloneRing. JIT 1829 compiled, 0 failed.
  22    22_helpbars      ViHelpBars     26343270 -> a6b4f09a   the status bars stand aside while a help box is on screen (player report).
                                                               JIT 1830 compiled, 0 failed.
  23    23_keepdicts     ViKeepDicts    a6b4f09a -> 9511f511   the HUD's picture dictionaries asked for again once the game drops them (Alt-Tab); GTA6Hud.carry.log.
                                                               JIT 1834 compiled, 0 failed.
  24    24_gamerows      ViGameRows     9511f511 -> 3bc82f4e   beta 3 C2: the pause menu's GAME list loses LOAD GAME, NEW GAME and REPLAY MISSION (the rows that
                                                               handed over to the game's own menu); QUICK SAVE, SAVE GAME, QUIT GAME stay. Wraps BuildRowsCore
                                                               (step 17 holds BuildRows) and PageRows. JIT 1836 compiled, 0 failed.
  25    25_maphd         ViMapHd        3bc82f4e -> 527f0cbf   C7: the pause map's 4 px per unit tiles (vix_maphd h_r_c, vix_maphdn hn_r_c; tools
ender\pausemap_hd.py,
                                                               toolsuild_pausemap_hd.py, build\c7_study\TILE_SPEC.md) drawn in place of d_ by the ViMapTex wrapper,
                                                               handed back by ClosePauseMenu; [PauseMap] Map3D = False keeps the old tiles. JIT 1841 compiled, 0 failed.
  26    26_scrollmask    ViScrollMask   527f0cbf -> 4be014f3   players' reports: (1) the vehicle weapon scroll: the patcher (GateIdleDisables) points the four
                                                               per-frame DisableControlThisFrame(99, 100, 12, 13) in UpdateAndDrawWeaponWheelCore at ViIdleScrollOff,
                                                               which leaves them to the game while the wheel is closed in a vehicle with weapons (DOES_VEHICLE_HAVE_WEAPONS
                                                               / GET_CURRENT_PED_VEHICLE_WEAPON) or with [Wheel] Scroll = False (then ViWheelCycle and
                                                               UpdateEquipmentScroll skip the scroll too); GTA6Hud.wheel.log. (2) masks: ViIsMasked / ViMaskWhy, the one
                                                               check (ViFaceHidden, the MASKS tile via ViMaskCurrent / ViMaskSet, ViExtras by reflection): story masks in
                                                               comp 9 any texture, the story mask props (prop 0), online comp 1, [Masks] Extra; story comp 1 is beards.
                                                               Clothing.Toggle / Save / Load replaced: the tile puts back the exact mask taken off, per model
                                                               (clothing.txt mask_last_<model>). JIT 1863 compiled, 0 failed (Clothing 30, 0 failed).
  27    27_places        ViPlaces       4be014f3 -> 58f9cce0   the fence buys at its own places, Hud\World\places.txt (GTA6Hud.ini [Places] File):
                                                               CAR yards and GOODS fences, each a green map blip (686 / 687, tools\render\place_icons.py);
                                                               [Fence] GameBlips = True also keeps the old garage / car wash / repair blips. Replaces UpdateFence,
                                                               UpdateGoodsFence. JIT 1868 compiled, 0 failed.
  28    28_promptdoor    ViPromptDoor   58f9cce0 -> bc74b914   the in-world prompts' size ([Interact] PromptScale 0.65: DrawFocusedWorldMarker in a UiFx
                                                               scale round its anchor); the car door: the nearer front door only (NearestDoorPosition),
                                                               a 70 degree camera cone ([Interact] DoorCone, FacingDoor); GTA6Hud.doors.log.
                                                               JIT 1880 compiled, 0 failed.
  29    29_hudframe      ViHudFrame     bc74b914 -> 7942f412   the HUD frame on ultrawide ([Ultrawide] HudFrame; src\ViExtras\Core\HudFrame.cs): Lay.CanvasWidth 1920 when
                                                               framed, +X0 at the outputs (Scene writers, LemonUI, ScaledDraw, Function.Call DRAW_RECT /
                                                               DRAW_SPRITE / ARX / SET_CURSOR_POSITION), -X0 at the inputs (WorldToScreen, screen x reads);
                                                               the patcher's Frame() points the calls and prints the counts (231 / 42 / 6). The help box's
                                                               bottom for ViExtras (_viHelpBottom). JIT (GTA6Hud, Scene, Lay, UiFx) 1936 compiled, 0 failed.
                                                               tools\hudframe: the layout harness (renders, formula cross-checks).
  30    30_mapzoom       ViMapZoom      7942f412 -> 6564f9cd   the pause map's seams and zoom cells (C7 part 1): HdDraw (step 25's) replaced, the h_/hn_
                                                               tiles drawn UV-cropped 2/516..514/516 (the pack's tiles carry a 2-unit gutter: no wrap-blend line at
                                                               the edges); from zoom 5.5 the city's 64-unit cells vix_mz_/vix_mzn_<cy>_<cx> (1024 px, 15.75 px/unit,
                                                               UV 8/1024..1016/1024), on screen only, nearest first, cap 32, let go after 1 s off screen and on close
                                                               (ClosePauseMenuCore wrapped); [PauseMap] ZoomDetail; GTA6Hud.mapzoom.log. Tiles and cells: build\c7_zoom
                                                               (gutter.py, cells.py, packs.py). il_check access 0 / wrappers 0 wrong / 0 new cycles; JIT 1904, 0 failed.
  31    31_cover         ViCover        6564f9cd -> 5dda7da3   nothing of GTA6Hud's own HUD over a full-screen view: 13 draw methods behind ViCovered() (once a
                                                               frame: the phone's browser appinternet or camera appcamera running, IS_WARNING_MESSAGE_ACTIVE,
                                                               GET_IS_LOADING_SCREEN_ACTIVE). DrawTopLeftBars/VehicleCard/FootWaypoint were wrappers already (22, 13, 09):
                                                               their XCore gets the check (-> XCoreCore). Hidden's clean-up not run; its own menus and cameras untouched.
                                                               il_check access 0 / wrappers 74, 0 wrong / 0 new cycles; JIT 1918, 0 failed.
  (steps 13 and 14 were rebuilt on 2026-11-29 with GTA VI's 0.2 s note fades: 13 -> d9ce44ea, 14 -> 3ca98020)

ViMinimap, after 4664f11a (viminimap_wanted), the map at GTA VI's size (-> 45581657):
  dotnet build tools\il_patch\viminimap_size -c Release -p:ShvdnDir=<SHVDN folder>
  dotnet run --project tools\il_patch\patcher -c Release -- <4664f11a ViMinimap.dll> tools\il_patch\viminimap_size\bin\Release\ViMinimap.dll <out ViMinimap.dll> <SHVDN folder> MiniMap --add ViLayout,ViSizeSettings --redirect-call Renderer/Render:Renderer/Layout:ViLayout,Overlay/RenderMain:Renderer/Layout:ViLayout,ApplySettingsFile:ViMapSettings:ViSizeSettings
  JIT (types MiniMap, MiniMap+Renderer, MiniMap+Overlay): 272 compiled, 0 failed (4664f11a: 270).
  MiniMap.settings Gta6Size=1: 201.33 x 112.33 units (302 x 168.5 px at 1080p); 0 or missing: 208 x 115 as before.
  Pairs with GTA6Hud step 14, which reads the same key.

ViMinimap, after 45581657 (viminimap_size), the map in the HUD frame on ultrawide (-> 04f70f9e):
  dotnet build tools\il_patchiminimap_frame -c Release -p:ShvdnDir=<SHVDN folder>
  dotnet run --project tools\il_patch\patcher -c Release -- <45581657 ViMinimap.dll> tools\il_patchiminimap_framein\Release\ViMinimap.dll <out ViMinimap.dll> <SHVDN folder> MiniMap --add ViFrameMode,ViMinimapShift,ViSubmit,ViUlw --redirect-call "Overlay/RenderMain:Present/Submit:ViSubmit,Overlay/RenderMain:UpdateLayeredWindow:ViUlw"
  JIT (MiniMap, +Renderer, +Overlay): 276 compiled, 0 failed (45581657: 272).

ViMinimap, after 04f70f9e (viminimap_frame), the map hides whenever something covers the screen (-> 7b5e690e):
  dotnet build tools\il_patch\viminimap_cover -c Release -p:ShvdnDir=<SHVDN folder>
  dotnet run --project tools\il_patch\patcher -c Release -- <04f70f9e ViMinimap.dll> tools\il_patch\viminimap_cover\bin\Release\ViMinimap.dll <out ViMinimap.dll> <SHVDN folder> MiniMap --add ViHideReason,ViCoverWhy,ViRunning --redirect-call OnTick:HideReason:ViHideReason
  JIT (MiniMap, +Renderer, +Overlay): 279 compiled, 0 failed (04f70f9e: 276). OnTick asks ViExtras.ScreenCover.Why (src\ViExtras\Core\ScreenCover.cs)
  before HideReason; without ViExtras, the phone's browser and camera and IS_HUD_HIDDEN.

ViMinimap, after 7b5e690e (viminimap_cover), 3D interiors on the minimap (-> d30be4a4):
  dotnet build tools\il_patch\viminimap_interior -c Release -p:ShvdnDir=<SHVDN folder>
  dotnet run --project tools\il_patch\patcher -c Release -- <7b5e690e ViMinimap.dll> tools\il_patch\viminimap_interior\bin\Release\ViMinimap.dll <out ViMinimap.dll> <SHVDN folder> MiniMap --add ViIntAltZoom,ViIntBind,ViIntPicZoom,ViIntFrame,ViIntRoutes,ViIntDraw,ViIntProject,ViIntSides,ViIntTop,ViIntOn,ViIntLog --redirect-call "OnTick:ViAltZoom:ViIntAltZoom,Renderer/Render:ViPicZoom:ViIntPicZoom,Renderer/Render:ViFrame:ViIntFrame,Renderer/DrawMap:Renderer/DrawRoutes:ViIntRoutes"
  JIT (MiniMap, +Renderer, +Overlay): 290 compiled, 0 failed (7b5e690e: 279). il_check: access 0, types 0 new, cycles 0 new. Off: MiniMap.settings Interiors=0; InteriorZoom=<percent> (default 200, 50..500) scales the indoor zoom.
  Log: scripts\ViMinimap.interiors.log (interior id, MLO hash, positions, heading, floor, player local coords).
  Inside an interior ViMap3D has a plan for (ViMap3D.Interiors.MinimapPlan, bound by reflection; data ViInteriors.bin.gz from
  build\c7_int\pack.py), the map draws that floor: floor, walls 0.9 m, furniture 0.45 m in VI's greys, the outside veiled dark; zoom = the fit of the
  floor to ~70% of the frame (x2..x4) x InteriorZoom (default x2: VI's close view), the player moves to the middle, both eased 0.4 s.
  Only the current floor is held.

(The live ViMinimap after that, 4b504fcb, also has the 1:1 pass in InteriorVi.cs: ViMapAlpha, ViRounded, ViRoundedSdf,
ClockFade, ViModeRgb. Its recipe wasn't written down; the next step starts from that DLL.)

ViMinimap, after 4b504fcb (live), the 2026-12-04 fixes B9 / B10 / B11 / P12 + the TickCount pattern (-> 96e19b63):
  dotnet build tools\il_patch\viminimap_fixes -c Release -p:ShvdnDir=<SHVDN folder>
  dotnet run --project tools\il_patch\patcher -c Release -- <4b504fcb ViMinimap.dll> tools\il_patch\viminimap_fixes\bin\Release\ViMinimap.dll <out ViMinimap.dll> <SHVDN folder> MiniMap --replace ViIntAltZoom,ViIntBind,ViCoverWhy,ViIntPicZoom,ViMapAlpha --add ViNow,ViIntWork,ViIntTake,ViFixSettings,ViFixAltAir,ViPeekTick --redirect-call ViAltGather:ViAltZoom:ViFixAltAir
  Goes with ViMap3D 3123a4b5 (Interiors: lock, decoded interior kept) and ViExtras df86b835 (HUD OPTIONS rows).
  Decompile diff vs 4b504fcb: only those 5 bodies, the 6 new methods, the new fields and ViAltGather's one call.
  il_check access 8064/0, cycles 1 = 1, wrappers 0 wrong; vml scriptcheck 353/0 (4b504fcb: 347).
  MiniMap.settings: MapOpacity (85) / MapOpacityNight (50) percent; PeekZoomOut (200, 100 off: a tap of Z / d-pad down);
  IndoorZoom (200, 100 off: on foot in a room with no plan); HeightIndoors (0: no height view in any interior).

Paths: <SHVDN folder> is any folder holding ScriptHookVDotNet3.dll (and LemonUI.SHVDN3.dll for the GTA6Hud steps);
the game folder isn't needed. The older recipes above name D:\Games\GTAV for it: any such folder works.

The art these steps draw comes from tools\render: microgame_art.py (mg_*), pausevi_art.py (pm_ico_*, pm_v_mark),
compass_art.py (compass_nav_dark), into scripts\ViExtras\Art and from there the vihudfonts pack.

  32    32_aimray        ViAimRay       5dda7da3 -> a17ff0dd   the focused prompt follows the camera's aim: one ray a
                                                               frame (8 m; map, vehicles, objects, pickups) also focuses a point within 0.45 m of the hit, a
                                                               door when the ray hits its car within 1.8 m, and the front door nearest the hit point
                                                               (wraps Focused, FacingDoor, NearestDoorPosition; [Interact] AimRay). osm-target's approach.
  33    33_promptgap     ViPromptGap    a17ff0dd -> ce77c1e0   the focused prompt's gaps scale by sqrt(PromptScale) (GTA VI's 44 px key to label at 1080p):
                                                               the patcher's Gaps() feeds DrawFocusedWorldMarkerCore's 26 / 22 / 42 / 64 through ViPgGap.
  36    36_hudlang       ViHudLang      ce77c1e0 -> 05bddec1   GTA6Hud's last English-only text through ViTr; the patcher's Filters() puts a string filter
                                                               in four places: ShowTip translates its text before it is wrapped (it was wrapped in English and
                                                               each line looked up alone), the fence / gym blips' names, the "pause menu's art isn't loaded"
                                                               notice, and VpLoadHelp's file through ViHelpPath (Hud\Lang\<code>\help.txt when there is one,
                                                               else Hud\PauseMenu\help.txt). Built on 33's top; 37 goes on top of it.
  37    37_promptbadge   ViPromptBadge  05bddec1 -> 5a3562e1   the focused prompt's key disc to GTA VI's size: the patcher's Sizes() changes the badge
                                                               diameter in DrawFocusedWorldMarkerCore from 29 to 24.5 reference px (x 1.6024 x PromptScale
                                                               0.65: from about 30 to about 25.5 px at 1080p). Prepared as 35, built after 36.
                                                               34_map3d is not in the chain. Not seen in game yet.
  38    38_quietfeed     ViQuietFeed    5a3562e1 -> 4628904b   fewer routine notifications: wraps Notify (NotifyCore kept); a message on
                                                               Hud\Data\quietfeed.txt (= whole, ^ start, $ end; English, colour codes ignored) is dropped
                                                               while GTA6Hud.ini [Notifications] CutRoutine = true (default). ViExtras calls ViQfCut too.
                                                               JIT 2017 compiled, 0 failed. Not seen in game yet.
  39    39_inventory     ViInventory    4628904b -> 914be519   inventory phase 2 (3.0 inventory plan): a BAG tab in the wheel while ViExtras says a stash
                                                               bag is worn, tabs at an open trunk (WEAPONS | OUTFITS | ACCESSORIES | BAGS; Q or LB / RB),
                                                               and spare guns to the personal vehicle's trunk before the drop. GTA6Hud draws the tab strips
                                                               and keeps public static state (_viBagWorn, _viBagTab, _viTrunkTabs, _viTrunkTab, ...; the
                                                               contract is in the helper's header); ViExtras draws the bag page and the trunk panels. Every
                                                               field starts at 0 = the old behaviour. Wraps HandleWheelTabInput, HandleWheelMouse,
                                                               CloseWheel, DrawWheelCore, DrawWheelTabs, RunOpenTrunk; replaces EnforceWheelSlots.
                                                               JIT 1960 compiled, 0 failed (4628904b: 1947, same tool). Not seen in game yet.

  40    40_map3d         ViMap3DStep    914be519 -> 4c5e9238   the 3D pause map (C7 B1; written as 34, held): DrawPauseMapCoreCore wrapped calls ViMap3D.Map3D.Frame
                                                               by reflection (io[9] = _pmPaused: never in live play); while fresh (150 ms wall clock) the 2D map art
                                                               stands aside and every MapScreenX/Y, ScreenToMapX/Y pair goes through its projection (Fuse); input:
                                                               pan along the view, Q/E turn, R/F tilt, C reset; zoom limit Map3D.MaxZoomAt (14, deeper over a room).
                                                               [PauseMap] Map3DLive (True), Map3DBudget (6000). Needs scripts\ViMap3D.dll (4b73da92); without it the 2D map.
                                                               il_check access 0 / wrappers 91 of 91 / types 0 new / cycles 0 new; JIT 1980 compiled, 0 failed. Not seen in game yet.
  41    41_vimatch       ViMatch        4c5e9238 -> 52c87be8   closer to GTA VI's own HUD :
                                                               world prompt gaps x VI/ours as measured at the shipped PromptScale (0.841; dots 0.78, 0.882), never
                                                               larger; money cap 12.2 / disc 34 / pitch 38.1 and a count-up (0.17 s wait, 0.33 s); vehicle card
                                                               watermark 200 x 200 at alpha 26 cut to the top 72, the make dim (186) and the model white; wheel
                                                               diagonal slots +-162 and bottom +271.5 (Ref.SlotDY set in place, scale-safe); wheel centre name in
                                                               the wheel's glow colour for weapons, throwables and equipment. Replaces ViPgGap, DrawKitMoneyLine,
                                                               DrawCashRow, DrawVehicleCardCoreCore, DrawWheelCenterLabels. Pair: ViExtras Nitrous\Gta6HudCard.cs.
                                                               il_check access 0 / wrappers 91 of 91 / types 0 new / cycles 0 new; JIT 1983 compiled, 0 failed;
                                                               literals byte-identical. Not seen in game yet.
  42    42_mapframe      ViMapFrame     52c87be8 -> 9ffd7e5a   the pause map page as GTA VI's : MAP tab band 92 px (50,58,65),
                                                               time only, pink active tab without underline; money pitch 39; the INDEX as a 74 px icon strip (the named list on
                                                               select / hover); prompts EXIT, SET DESTINATION, ADD MARKER (square / M: one marker blip), 2D VIEW (R3 / V: pitch 89,
                                                               north up), RECENTER (L3 / C); no zone box; VI's player marker (disc, arrow, ring) and a d-pad pad cursor. Wraps
                                                               DrawPauseMapCoreCoreCore, PauseMapInputCoreCore, PmIconCore, PmLabelText, V3Pitch, DrawLegendCore, VpTabBar; replaces
                                                               VpMapMoney, VpStackPrompt. il_check access 0 / wrappers 98 of 98 / types 0 new / cycles 0 new; JIT 1993 compiled,
                                                               0 failed (base 1983). Not seen in game yet.
  43    43_vinotes       ViNotes        9ffd7e5a -> f9c8f4ee   GTA VI's side notes (1to1 #19): Notify hands the messages in Hud\Data\sidenotes.txt to the notes on
                                                               the right (InventoryNotice / ViNote) instead of the feed, on every edition; an icon after '|' (wallet, bag, health
                                                               hud_bar_health, engine hud_gauge_engine, fuel hud_gauge_fuel) drawn right of the text; ViSnTake is also called by
                                                               ViExtras (Core\SideNotes.cs); GTA6Hud.ini [Notifications] SideNotes. ViCashRows pitch 38.1 / 34 high (#9 rest). Help
                                                               box (#13): wrap 408, the box fitted to the text + 2 x 18 (a 3-slice of hud_tooltip, 24 px ends), pitch 30, the
                                                               context key (Ref.HelpContextButton) in the 'B' face; the closure is a static ViHelpDraw over static fields
                                                               (new Action(...): a method group would be cached in a <>O class the patcher refuses). Replaces Notify,
                                                               DrawInventoryNoticesCore, ViCashRows, UpdateAndDrawHelpTextCore. No TryGetValue in helpers (the patcher can't import
                                                               its out !1). il_check access 0 / wrappers 98 of 98 / types 0 new / cycles 0 new; JIT 2000 compiled, 0 failed (base
                                                               1993); literals of the replaced methods kept. Not seen in game yet.
  44    44_viwheel       ViWheel        f9c8f4ee -> 5e6b188f   the weapon wheel as GTA VI's (Rec 8 0:35.5 measured; menus.md 1.3 / 1.6): the centre name in VI's
                                                               teal (98,255,217) with the class line (SIDEARM / LONGARM / MELEE / THROWABLE / EQUIPMENT, IN HAND when held);
                                                               the stats card (#26) 432 wide, right 32 / bottom 80, a 72 px header (teal name over the class), DAMAGE / ACCURACY /
                                                               HANDLING (GTA's fire-rate stat) / RANGE 0-9.9 in dark value boxes with 12 px bars and a 6 x 21 nub, pips + R3
                                                               badge, R3 / C pages to the ammo (no maker logo: no art). [GunInfo] StatsCard (True); the old box is ViOldBox.
                                                               Help box: HelpText.Accept keeps GTA's ~h~ words aside (_viHbBold; Text unchanged) and ViHelpDraw / ViHbMeasure
                                                               draw them in 'B' (else the context key). Accept's ~h~ scan is inline: HelpText may not call GTA6Hud's privates.
                                                               Replaces DrawWheelCenterLabels, DrawGunInfoBox, HelpText.Accept, ViHbMeasure, ViHelpDraw. il_check access 0 /
                                                               wrappers 98 of 98 / types 0 new / cycles 0 new; JIT 2012 + HelpText 9 compiled, 0 failed. Not seen in game yet.
  45    45_vibrief       ViBrief        5e6b188f -> a2df4501   the pause menu's BRIEF page as GTA VI's (#28; menus.md 2.7): a session log, newest first, of
                                                               dialogue (GTA6Hud's subtitles, with the speaker: the player's character in blue, Lucia pink, "Cops" orange, "Local"),
                                                               help (help box and tips) and objectives (_briefLines[0]); max 60, empty each session. Left list All / Dialogue /
                                                               Help Text / Objective Text; Left / Right or a click change it, Up / Down scroll as before (no on-screen FILTER prompt).
                                                               Wraps DrawSubtitles (logs) and ReadPauseInput (filter keys on page 1); replaces VpDrawBrief. il_check access 0 /
                                                               wrappers 100 of 100 / types 0 new / cycles 0 new; JIT 2018 compiled, 0 failed. Not seen in game yet.
  46    46_viprogress    ViProgress     a2df4501 -> 85857e8f   PROGRESS (challenges) carousel counter as GTA VI's (#29): "n /  m" (card picked of all) centred
                                                               under the card row at 960 / 906, n at 90 %, "/  m" at 50 %; cards view of tab 0 only, 2+ cards. No VI tiles (no art,
                                                               most of the 13 pages don't exist). Wraps DrawChallengesPage. il_check access 0 / wrappers 101 of 101 / types 0 new /
                                                               cycles 0 new; JIT 2020 compiled, 0 failed; no new literals. Not seen in game yet.
  47    47_vivehcard     ViVehCard      85857e8f -> 25db24e9   vehicle info card page 2 (#27; bottom.md stat info panel): two page pips + R3 badge (C) above the
                                                               kit card, left of the rent / buy dots; R3 / C (control 26, disabled while shown) flips; each opening starts on page 1.
                                                               Page 2: banner rows 48 (TYPE = VEH_CLASS_n, SEATS, BODY CONDITION % of the shop's / nearest same-named car), a 1.5 px
                                                               line between, then RATING as page 1. Not made: ERA / STORAGE / SPECIALIST (no data), the openers (hood, d-pad hold,
                                                               radio: the corner is the vehicle card's in a car; no d-pad peek), row / bar sizes. Wraps DrawKitStatPanel. il_check
                                                               access 0 / wrappers 102 of 102 / types 0 new / cycles 0 new; JIT 2024 compiled, 0 failed. Not seen in game yet.
  48    48_vicast        ViCast         25db24e9 -> 6445b6ab   the character page (JASON & LUCIA tab, #21; HR README 7): two 684 x 760 panels 32 from the sides,
                                                               top 176: you (left) and your partner (right: the last other character the page saw, else Michael for Franklin,
                                                               Franklin for the rest). Each: name row + arrow + YOU / PARTNER chip, a 196 px portrait, CRIMINAL PROFILE (tier +
                                                               face, yours) and CASH, SKILLS and RECORD side by side (partner's from SPn_ stats, read once a second). Portraits:
                                                               the player's ped headshot (REGISTER_PEDHEADSHOT, one kept), the partner's CHAR_ contact picture, Lucia a letter; no
                                                               3D render. Bottom chip: the pair, BuckMe, cash, progress (no relationship data in GTA V). No story character: the
                                                               old page (VpDrawStatsCore). Replaces VpDrawStats. il_check access 0 / wrappers 102 of 102 / types 0 new / cycles 0
                                                               new; JIT 2033 compiled, 0 failed. Not seen in game yet.
  49    49_vipeek        ViPeek         6445b6ab -> f6ccbbb4   GTA VI's HUD peek: Z / d-pad down (control 20, read disabled) held sets ViHudPeekUntil 2.5 s
                                                               ahead (bars; money and ViMinimap / ViExtras key on the control); in a vehicle the peek draws the vehicle info
                                                               card (#27, page 2 on R3 / C) with its bottom 60 above _vehCardTop (stats cached per car, 1 s). Not with the wheel,
                                                               HUD settings or a trunk open. Also lets go of step 48's ped headshot once the pause menu is closed (_pmState 0).
                                                               Wraps UpdateTurnNavigation. il_check access 0 / wrappers 103 of 103 / types 0 new / cycles 0 new; JIT 2035
                                                               compiled, 0 failed; no new literals. Not seen in game yet.
  50    50_viobjective   ViObjective    f6ccbbb4 -> 03b23665   the mission objective at GTA VI's height (1to1 decision 4): footage + game files put it
                                                               bottom-centre ("Jump off the ramp", Screen Recording 2026-11-13 045040 0:20: cap top ~1029, baseline ~1047 at
                                                               1080p); the kit line's box 1000 -> 1016 (shadow 1001.5 -> 1017.5), nothing else. Replaces DrawObjectiveCore. il_check
                                                               access 0 / wrappers 103 of 103 / types 0 new / cycles 0 new; JIT 2035 compiled, 0 failed; no new literals.
  51    51_vipins        ViPins         03b23665 -> f4f1f762   the pause map's blips as GTA VI's pin badges (vimap_6 / vimap_10): a rounded
                                                               square with a dark outline and a tail whose tip is the spot, filled pink (clothes, barbers, tattoo), green (robbery
                                                               targets, dealer) or pale blue-white, the icon a black glyph; the picked blip 1.3x with cyan arcs. Needs vihudfonts'
                                                               vipause with pin_badge + blip0k (blip0 as black glyphs, same UVs) and atlas.txt's I:pin_badge line; without that
                                                               line both draw as before. Retargets, in DrawPauseMapCoreCoreCoreCore, PmIcon("B:"..) -> ViPinBlip and the first
                                                               PmIcon("I:target_ring"..) -> ViPinRing (the pad cursor's is left). Patcher Open() also passes a by-ref generic
                                                               parameter (TryGetValue's out TValue&). il_check access 0 / wrappers 103 of 103 / types 0 new / cycles 0 new;
                                                               JIT 2040 compiled, 0 failed. Not seen in game yet.
  52    52_vitoggles     ViToggles      f4f1f762 -> 4ef9b780   every HUD piece and menu switchable on its own, "off" = GTA V's own piece
                                                               (keys: 3.0 toggles GTA6Hud.md, "Keys for HUD OPTIONS"; a [Hud]/[Menus] key wins,
                                                               else the old key, else the default). Forced-on fix: Ref.Load's SetValue([VehicleCard] /
                                                               [Notifications] Enabled, true) and EnsureAssets' SetValue([Settings] MinimapMode /
                                                               StatusBars / InteractMarkers) go to no-op ViNoSetB/ViNoSetI (made internal), and the
                                                               player's values are read after. Both Ref.Load calls (EnsureAssets, F10) -> ViRefLoad.
                                                               UpdateNativeShops' hides 3/4/13 -> ViHide, its DISPLAY_CASH -> ViCallMoney (the exact
                                                               one-argument overload; il_check types caught the array form). Gated: stars / money /
                                                               weapon rows and hides, Z (20) left to GTA V with money off, the VI captions, the
                                                               weapon wheel, help box (tips go to GTA V's help when off), gun store / wardrobe / locker
                                                               prompts; GTA V's minimap bars come back (SETUP_HEALTH_ARMOUR 1, MINIMAP.as; no
                                                               IS_BIGMAP_ACTIVE: FiveM's only) when StatusBars or HideVanillaBars goes off after GTA6Hud hid them this
                                                               session. Replaces EnsureAssets, LoadCustoms, ViceLoadSettings, SettingsToggle,
                                                               HideVanillaHudNowCore, HideVanillaHealthBars, DrawTopRightClusterCore, DrawSubtitles,
                                                               UpdateAndDrawWeaponWheel, UpdateAndDrawHelpText, Draw{GunStore,Wardrobe,Locker}Prompt.
                                                               il_check access 0 / wrappers 110 of 110 / types 0 new / cycles 0 new; JIT 2056
                                                               compiled, 0 failed (Ref 12); decompile (InputArgument[])(object) 0. Not seen in game yet.
  53    53_vigameplay    ViGameplay     4ef9b780 -> fbdc4d51   the gameplay switches, "off" = GTA V's behaviour with what the feature left behind
                                                               undone once: [Gameplay] PoliceLoadouts, BlockTalkButton, LockedCarBreakIn, Robbery, CarjackStruggle, BodyLoot,
                                                               CrashShake; [Fence] SiteBlips; [Lucia] AutoEnable. Mix fixes: [Weather] Enabled off restores GTA V's weather /
                                                               clouds / wind and skips the timecycle clear; AmbientMelee off stops the armed-ped tracker; [Search] off stops the
                                                               star bleed; [WeaponsOnBack] off stops the one-hand aim (not while carrying a body) and the off-hand long gun; fuel
                                                               burns only with [FuelStation] Enabled; [Cripple] off gets crippled peds up; GTA V's special-ability bar is back
                                                               with the VI bars off (the two "unknown" natives were SET_ALLOW_ABILITY_BAR / SET_ABILITY_BAR_VISIBILITY). No
                                                               switch for Surrender (can't start in this build) or Overpower (an item effect). Patcher Redirect(): one call to a
                                                               helper with exactly the call's stack (checked): PoliceLoadouts.Update, Fuel.Update, the two ability-bar natives, the
                                                               two JOLT_SHAKE, UpdateMeleeWorld's GetNearbyPeds(120), UpdateFence's ViPlBlipsOn. il_check access 0 / wrappers 125
                                                               of 125 / types 0 new / cycles 0 new; JIT 2079 compiled, 0 failed; decompile 0. Not seen in game yet.
  53b   53b_vikeys       ViKeys         fbdc4d51 -> 2ba4b17d   the slim jim / key cloner rings on keyboard: [SlimJim] / [KeyCloner] TurnLeft (A),
                                                               TurnRight (D), Confirm (W: held works the spot, as left mouse; the mouse no longer has to keep moving), Cancel
                                                               (Back; Escape too, and the same Escape no longer opens the pause menu), MouseTurns. Every control off while a ring
                                                               is up (the key cloner only blocked 1/2/24: the camera turned). [KeyRemap] <key> = <key>: every Game.IsKeyPressed
                                                               in the DLL (92) -> ViKeyDown, every Btn label (84) -> ViBtn2/3, so prompts and their labels follow it. Replaces
                                                               ViSlimStep, RfCloneStep, ViSlimBackOut; wraps ViSlimRing, ViCloneRing, ViSlimTick. il_check access 0 / wrappers
                                                               128 of 128 / types 0 new / cycles 0 new; JIT 2091 compiled, 0 failed; decompile 0. Not seen in game yet.
  54    54_vilive        ViLive         2ba4b17d -> 674a569e   GTA6Hud.ini read again while playing: every second its write time; changed by
                                                               anyone but GTA6Hud's own save -> loaded and applied as F10 does (no notification; the key sections follow, they
                                                               re-read when the settings object changes). ViSaveSettings now writes only the keys GTA6Hud changed since it loaded
                                                               the file, onto the file as it is (an edit made meanwhile is kept, and loaded by the next poll). ALL OPTIONS row
                                                               (28) when ViExtras.dll is next to GTA6Hud.dll: sets ViExtras.HudOptionsBridge.OpenRequested (reflection); the
                                                               hold-V menu stays shut while HudOptionsBridge.IsOpen. Redirects: the static constructor's ViMenuLabels / ViMenuRows,
                                                               ViMenuValue, both SettingsToggle calls. Wraps ViSaveSettings, UpdateAndDrawSettingsMenu (the poll lives there: it
                                                               runs every tick). il_check access 0 / wrappers 130 of 130 / types 0 new / cycles 0 new; JIT 2106 compiled, 0
                                                               failed; decompile 0. Save merge simulated on a test ini. Not seen in game yet.
  55    55_vibrand       ViBrand        674a569e -> f6d992f5   [Branding] Style = VI | V (default VI), read again whenever the settings object
                                                               changes (load, F10, the step 54 reload). V: word swaps on every string through ViTr (Leonida, Vice City, BuckMe,
                                                               Wyman, Bank of Liberty, WAiNK, "VI RADIO WHEEL" / "VI WANTED STARS", Grand Theft Auto VI; "GTA VI HUD" kept);
                                                               first tab fallback = the character; partner never Lucia / Jason; GTA V radio names (SELF RADIO for the custom
                                                               station); swap wheel without Lucia; textures <name>_v when the pack has them, else Maze Bank marks from GTA V's
                                                               char_bank_maze, no VI logo / mark, photo tiles unchanged. [SettingsMenu] Key parsed again (hold-V key live).
                                                               Wraps ViTr, VpTabLabel, ViCaPartner, get_SwapCount, PmTex, PmTexAt, ViMoneyTex, DrawSpriteCentred, SpriteRect, VpArt;
                                                               replaces RadioUi.DisplayName; AtmPoly's "atm_welcome" -> ViBrandWelcome(). Added methods are internal (RadioUi
                                                               calls them). il_check access 0 / wrappers 140 of 140 / types 0 new / cycles 0 new; JIT 2127 compiled, 0 failed;
                                                               decompile 0. Not seen in game yet.
  56    56_viring        ViRing         f6d992f5 -> 31a25d51   slim jim / key cloner rings as in the GTA VI clip 12-02_045610: on the car door
                                                               (nearest handle, a third towards the hinge, projected; old fixed spots as fallback), faint outline, white -> pink
                                                               fill (236,138,188 as recorded), 30.5 px disc leaning to the stick, pink + glow at the end and no "KEY CLONED";
                                                               keyboard key hints bottom right (TURN / HOLD / CANCEL from [SlimJim] / [KeyCloner], [KeyRemap]). Replaces
                                                               ViSlimRingCore / ViCloneRingCore (step 53b's wraps still lock the controls). il_check access 0 / wrappers 140 of 140 /
                                                               types 0 new / cycles 0 new; JIT 2138 compiled, 0 failed; decompile 0. Offline preview only; not seen in game yet.
  55b   (texture pack)   build\c8_gta6hud_55b   vihudfonts dlc.rpf, Legacy c0dd4313 -> 46d0ef6a, Enhanced b98f94c3 -> 8ba0f953 (gen9 via
                                                               ytd_to_gen9). The _v textures step 55 looks for: 29 in vipause.ytd (h_/t_/c_ photos from GTA V's loading screens,
                                                               logo_v, atm_welcome_v / atm_logo_v / atm_mark_v / hud_money_buckme_v from the Maze Bank art) and pm_v_mark_v in
                                                               vix_pausevi.ytd. rpf_diff per base: 2 files differ, nothing else. GTA6Hud unchanged. Not seen in game yet.
  57    57_vilaw         ViLaw          31a25d51 -> fd0cfc35   beta 4 police / clothes bugs: no TASK_COMBAT_PED left on released cops (SpawnWaitingPolice,
                                                               UpdateStandoff -> CLEAR_PED_TASKS; EndJob / ReleaseJob unblock + clear standoff cops); PoliceDetention's 0-star
                                                               taser shot -> Escalate (1 star); PoliceBrain.Restore undoes Tune (CA 46/5, alertness). Shop prompts also disable
                                                               (2,51) (2,201) (ViShopCtx, 3 sites); groups 0 and 2 off while the wardrobe is open or fading. il_check access 0 /
                                                               wrappers 143 of 143 / types 0 new / cycles 0 new; JIT 2143 compiled, 0 failed; decompile 0. Not seen in game yet.
  58    58_viident       ViIdent        fd0cfc35 -> 2a74f323   identification needs sight: [Wanted] IdentifySeconds (5; 0 = at once). Sight meter in UpdateStarState (1 s/s
                                                               with a cop's line of sight, +0.5 per further cop up to 2x, drains at half speed; identified until wanted 0);
                                                               public static _viIdentified / _viIdFill for ViExtras. PoliceMemory.Update learns face / outfit only once identified
                                                               (plate, weapon at once). GTA6Hud's own stars hollow while seen but unidentified (_viStarLook 0). il_check access 0 /
                                                               wrappers 144 of 144 / types 0 new / cycles 0 new; JIT 2147 compiled, 0 failed; decompile 0. Not seen in game yet.
  59    59_visaves       ViSaves        2a74f323 -> 76a94afc   progress in Documents\Rockstar Games\GTA V (or GTAV Enhanced)\GTA VI HUD, same layout as scripts\; copied on first
                                                               use per file, never moved; [Saves] Folder (empty = Documents, Game = old paths, or a full path); probe + fallback
                                                               (GTA6Hud.saves.log, one feed line). Replaces HudPaths.Save; the 8 progress files outside Save via ViStateP2/P3
                                                               (9 sites); public static properties HudPaths.SaveRoot / SaveRootShown resolve on first read (for ViExtras).
                                                               il_check access 0 / wrappers 145 of 145 / types 0 new / cycles 0 new; JIT 2158 compiled, 0 failed; decompile 0.
                                                               Offline harness: copy / no recopy / Game / fallback OK. Not seen in game yet.
  60    60_vitabs        ViTabs         76a94afc -> d2359677   VpPillTabs draws no Q / E (L1 / R1) badges when the row has one tab (the Settings page's HUD OPTIONS:
                                                               they did nothing). Replaces VpPillTabs. il_check access 0 / wrappers 145 of 145 / types 0 new / cycles 0 new;
                                                               JIT 2158 compiled, 0 failed; decompile 0. Not seen in game yet.
  61    61_viwardrobe    ViWardrobe     d2359677 -> 8280ed7a   GTA's own wardrobe (wardrobe_sp / wardrobe_mp) and shop menus hold back the VI pause: a player's
                                                               Esc at Franklin's wardrobe opened our menu over its list. Wraps ViTakeoverAllowedCore and UpdatePauseMenuCore
                                                               (skipped while our menu is closed, so no hijack). Signal: no player control or a script camera; wardrobe fallback
                                                               3 m from a learnt spot (any wardrobe thread until one is learnt). pause.log line per opening. il_check access 0 /
                                                               wrappers 147 of 147 / types 0 new / cycles 0 new; JIT 2165 compiled, 0 failed; decompile 0. Not seen in game yet.
  62    62_viitems       ViItems        8280ed7a -> 5a2accaa   ITEMS wheel (helper by the phone worker): a story mask on head prop 0 isn't a hat (CurrentIndex
                                                               -1, NoteWornProps skips it, OwnedList drops it); EquipmentOwned lists the flashlight only (binoculars are ViExtras'),
                                                               and an empty list gives a plain tile. OwnedList's foreach became an index loop (the copier can't import
                                                               SortedSet<int>.Enumerator). il_check access 0 / wrappers 147 of 147 / types 0 new / cycles 0 new; JIT 2167
                                                               compiled, 0 failed; decompile 0. Not seen in game yet.
  63    63_vipagetabs    ViPageTabs     5a2accaa -> 6bcca6c8   VI pause Settings page: ViExtras' HUD OPTIONS pages as tabs next to ON SCREEN, through
                                                               ViExtras.HudOptionsApi v1 by reflection (one tab without it). LB / RB, [HudOptions] PagePrev / PageNext, badge and
                                                               tab clicks; rows with Activate / SetKey (key capture; page keys can't be Esc / Enter / Backspace); cache on Revision /
                                                               tab / 500 ms; G6 duplicates of ON SCREEN hidden. Wraps VpDrawSettings, VpPillTabs, PageInput, PauseMenuInputCore.
                                                               il_check access 0 / wrappers 151 of 151 / types 0 new / cycles 0 new; JIT 2192 compiled, 0 failed; decompile 0;
                                                               harness 22 of 22 (fake API), resolves against live ViExtras 6576f6aa. Not seen in game yet.
  64    64_vishopprompt  ViShopPrompt   6bcca6c8 -> 8e883c00   Shop / service prompts only near the door (helper by the phone worker, folder renamed from
                                                               63_vishopprompt): [Interact] ShopPromptRange 2 m (flat, 3 m height) and ShopPromptFadeMs 200. Replaces
                                                               DrawInteractMarkers; drops the prompt's EchoMark while it fades; alpha in index-looped lists. install.ps1 adds
                                                               the two ini keys when missing (restore takes them out). il_check access 0 / wrappers 151 of 151 / types 0 new /
                                                               cycles 0 new; JIT 2196 compiled, 0 failed; decompile 0. Not seen in game yet.
  65    65_vipausepress  ViPausePress   8e883c00 -> 6f6da9c9   One Esc / P / Start opens the VI pause (helper by the phone worker): UpdatePauseMenu replaced
                                                               whole; a press in state 0 / 3 is kept 900 ms and opens once every gate allows; _pmReopenAt cleared once done or
                                                               after 2.5 s; step 61's VwNear only near a learnt spot (control-off / script-cam signals kept). il_check access 0 /
                                                               wrappers 151 of 151 / types 0 new / cycles 0 new; JIT 2199 compiled, 0 failed; decompile 0. Not seen in game yet.
  66    66_vishophold    ViShopHold     6f6da9c9 -> 7e4e15ae   GTA's shop list can't open over ours: in a clothes / barber shop (VI clothing
                                                               on, our wardrobe can dress the ped) or a gun store (ours on, not Lucia), SET_CONTROL_VALUE_NEXT_FRAME(2, 51, 1)
                                                               holds E for the whole visit, so context_controller never sees a press; step 61's GTA-menu check leaves our own
                                                               shop cameras out. il_check access 0 / wrappers 151 of 151 / types 0 new / cycles 0 new; JIT 2206 compiled,
                                                               0 failed; decompile 0. Not seen in game yet.
  67    67_virangehold   ViRangeHold    7e4e15ae -> 69b53b10   Step 66's gun store hold is released at the shooting range: while its
                                                               PLAY_RANGE prompt shows, within 3 m of where it showed, or while range_modern runs; back on 3 m away once no
                                                               help shows. il_check access 0 / wrappers 151 of 151 / types 0 new / cycles 0 new; JIT 2210 compiled, 0 failed;
                                                               decompile 0. Not seen in game yet.
  68    68_vistockhold   ViStockHold    69b53b10 -> 0c4aa7af   GTA's own store hold-up plays again (helper by 0c6d): while shoprobberies
                                                               runs and its clerk is within 15 m, our hold-up stands aside (no task, no stars) and only counts GTA's;
                                                               gunpoint reactions skip clerks; [Robbery] StockStoreHoldUp (install adds it). Needs the ViExtras build with
                                                               ReplaceStoreHoldUps opt-in. il_check access 0 / wrappers 152 of 152 / types 0 new / cycles 0 new; JIT 2217
                                                               compiled, 0 failed; decompile 0. Not seen in game yet.
  69    69_vimapmid      ViMapMid       0c4aa7af -> 39888a05   2D pause map middle level (C7 ZDRAW_MID_SPEC): vix_mm_ / vix_mmn_ 128-unit
                                                               tiles fade in zoom 3 -> 3.5 between hd and cells, skipped under four full cells from 6; cells fade 5.5 -> 6.0;
                                                               Cap 48; "none loaded" per family. il_check access 0 / wrappers 152 of 152 / types 0 new / cycles 0 new; JIT
                                                               2219 compiled, 0 failed; decompile 0. Not seen in game yet.
  70    70_viholdv       ViHoldV        39888a05 -> e0a4af0f   Hold V opens F9 HUD OPTIONS (no pause; without ViExtras the pause Settings
                                                               page); the old hold-V panel is retired; ViOptGet / ViOptSet for ViExtras (10 keys, live side effects); pause
                                                               tabs drop rows by an explicit alias key list. il_check access 0 / wrappers 152 of 152 / types 0 new / cycles 0
                                                               new; JIT 2225 compiled, 0 failed; decompile 0. Not seen in game yet.
  71    71_vipanrule     ViPanRule      e0a4af0f -> 3c1d35ac   Pause map pans only while zoomed in past [PauseMap] PanMinZoom
                                                               (0.703125: the map taller than the screen); below it no drag / arrows / stick / snap, the wheel zooms about
                                                               the centre, the map eases back to centre; 3D turns with the mouse no more (pad only; Q/E, R/F). Written by
                                                               the extras worker. il_check access 0 / wrappers 152 of 152 / types 0 new / cycles 0 new; JIT 2229 compiled,
                                                               0 failed; decompile 0. Not seen in game yet.
  72    72_viwardmenu    ViWardMenu     3c1d35ac -> 7a163007   A safehouse wardrobe holds the pause only while its list is open
                                                               (wardrobe_sp running + CLO_MNU loaded in additional-text slot 9); no control / camera guess or learnt spot for
                                                               wardrobes (Esc gave GTA's pause for ~10 min, 2026-12-03). il_check access 0 / wrappers 152 of 152 / types 0
                                                               new / cycles 0 new; JIT 2232 compiled, 0 failed; decompile 0. Not seen in game yet.
  73    73_vishopmenu    ViShopMenu     7a163007 -> 3a1f9d8c   GTA's shops hold the pause only while their list is open: the shop's
                                                               own menu text in additional-text slot 9 (CLO / HAR / TAT / GUN / MOD_MNU) plus control off or its camera, not
                                                               any control-off / camera while the shop script runs. il_check access 0 / wrappers 152 of 152 / types 0 new /
                                                               cycles 0 new; JIT 2237 compiled, 0 failed; decompile 0. Not seen in game yet.
  74    74_vipadhold     ViPadHold      3a1f9d8c -> da95ab06   pad hold for HUD OPTIONS off by default (report B1: pad Back is also GTA's Interaction
                                                               Menu, both opened): [SettingsMenu] PadHold = False, PadControl = 0 (the control); keyboard V
                                                               as before. il_check access 0 / wrappers 152 of 152 / types 0 new / cycles 0 new; JIT 2239
                                                               compiled, 0 failed; decompile 0. Not seen in game yet.
  75    75_viusersettings ViUserSettings da95ab06 -> d06d601c the settings layer (src\Shared\ViUserSettings.cs): GTA6Hud.ini synced
                                                               (defaults + the player's overlay) on the first tick, the first Settings read, every
                                                               ScriptSettings.Load of it (10 redirected), VsInit, ViFrameMode, ViJasonModel; captured after
                                                               ViSaveSettingsCore and every Save (4). Off until scripts\Hud\Defaults\GTA6Hud.ini exists.
                                                               il_check access 0 / wrappers 158 of 158 / types 0 new / cycles 0 new; JIT 2277 compiled,
                                                               0 failed; decompile 0; harness 35/35. Not seen in game yet.
  76    76_vishoproom    ViShopRoom     d06d601c -> 0b470350   step 66's shop E hold only in that shop's own interior (report B3: shop scripts run within
                                                               120 m, shop_controller func_127, and the hold took any interior, so GTA's E prompts, save
                                                               beds etc., were dead nearby): a stand rack of the kind within 40 m in the player's interior,
                                                               or an Ammu-Nation clerk within 30 m in it. il_check access 0 / wrappers 158 of 158 / types 0
                                                               new / cycles 0 new; JIT 2279 compiled, 0 failed; decompile 0. Not seen in game yet.
  77    77_vioutfit      ViOutfit       0b470350 -> 92871a92   the wheel's saved-outfit slot crashed Michael (P4; written by the phone
                                                               worker): one saved outfit for every character, and Clothing.Apply set drawables unchecked.
                                                               Outfits per ped model in Hud\Save\outfits.txt (HudPaths.Save); every component / prop
                                                               range- and validity-checked before it is set. The patcher widens the private Clothing members
                                                               the copied helpers use to internal (step 26's Widen). il_check access 0 / wrappers 159 of 159 /
                                                               types 0 new / cycles 0 new; JIT 2286 compiled, 0 failed; decompile 0. Not seen in game yet.
  78    78_vidrawfirst   ViDrawFirst    92871a92 -> a9685c6b   report B5-B8. The pause map's top bar and places box, and the
                                                               wheel's stats card, are drawn first at draw order 5 ([PauseMap] BarFirst, [GunInfo]
                                                               CardFirst): both reports fit late draws being dropped. The kit text outline is drawn in 4
                                                               corner passes ([Text] KitOutlinePasses; 8 = old). pause.log gets per-frame draw-count highs
                                                               ([PauseMap] DrawCountLog). No 2D VIEW prompt while 3D is off. The Help body starts at x 800
                                                               and wraps in the safe zone. il_check access 0 / wrappers 164 of 164 / types 0 new / cycles
                                                               0 new; JIT 2295 compiled, 0 failed; decompile 0. Not seen in game yet.
  79    79_vitick        ViTick         a9685c6b -> ddbd35d7   report P1 (Esc / P did nothing): Environment.TickCount is negative
                                                               after 24.9 days of Windows uptime, and 'TickCount - _pmClosedAt < 250' (0 until the first
                                                               close) then held the pause shut every frame. All 147 TickCount reads in GTA6Hud go to VtTick,
                                                               a session Stopwatch clock from 1,000,000 ms. il_check access 0 / wrappers 164 of 164 / types 0
                                                               new / cycles 0 new; JIT 2296 compiled, 0 failed; decompile 0. Not seen in game yet.
  80    80_visearchtip   ViSearchTip    ddbd35d7 -> 8f8dde35   report B13: the police search tip
                                                               (stars grey, the cops know your face / outfit / car) is one Notify instead of 2.x's box;
                                                               [Police] SearchTip = Box for the old box (the install adds the key). il_check access 0 /
                                                               wrappers 165 of 165 / types 0 new / cycles 0 new; JIT 2299 compiled, 0 failed; decompile 0.
                                                               Not seen in game yet.
  81    81_vilockfeel    ViLockFeel     8f8dde35 -> e41c5644   report P6 + B16: a greyed SLIM
                                                               JIM says why (NEEDS SLIM JIM / ELECTRONIC LOCK); the key cloner's mouse is a stick, A / D
                                                               ramp up, the sweet spot glides in smaller jumps ([KeyCloner] / [SlimJim] keys, the install
                                                               adds them). il_check access 0 / wrappers 166 of 166 / types 0 new / cycles 0 new; JIT 2303
                                                               compiled, 0 failed; decompile 0. Not seen in game yet.
  82    82_viequiptile   ViEquipTile    e41c5644 -> c07b32ef   one EQUIPMENT tile on the WEAPONS
                                                               tab: flashlight and binoculars, left / right or the scroll picks; ships with the ViExtras
                                                               build that hands its binoculars to it. [Wheel] EquipmentTile = False: as before (the
                                                               install adds the keys). il_check access 0 / wrappers 170 of 170 / types 0 new / cycles 0
                                                               new; JIT 2314 compiled, 0 failed; decompile 0. Not seen in game yet.
  83    83_viworldpeds   ViWorldPeds    c07b32ef -> 99468ac8   report P8: NPCs walked into walls / froze / vanished. Released
                                                               peds kept keep-task and event blocking (now off), the runner used GO_STRAIGHT (now the
                                                               navmesh), carjacking / Cripple / the patrol clean-up took or deleted other scripts' peds
                                                               and bodies in view (now left alone). [World] SafePeds = False: as before. il_check access
                                                               0 / wrappers 171 of 171 / types 0 new / cycles 0 new; JIT 2323 compiled, 0 failed;
                                                               decompile 0. Not seen in game yet.
  84    84_vilspdfr      ViLspdfr       99468ac8 -> 14b09b1b   report P9: the smart police stay off when LSPD First Response is
                                                               installed (plugins\LSPD First Response.dll or plugins\lspdfr; one world.log line).
                                                               [Police] SmartAiWithLspdfr = True keeps them on. il_check access 0 / wrappers 171 of 171
                                                               / types 0 new / cycles 0 new; JIT 2325 compiled, 0 failed; decompile 0. Not seen in game.
  85    85_vishopfix     ViShopFix      14b09b1b -> b92f58a4   report P10: the shopkeeper camera went 0.82 m from the clerk with
                                                               no collision test (in the counter / a wall): now a clear spot by ray. Shelf BUY prompts
                                                               flicked between dense spots and left fading echoes (blurry / laggy): hysteresis, no echo.
                                                               [Consumables] ShopCameraClear / ShelfPromptSteady = False: as before. il_check access 0 /
                                                               wrappers 173 of 173 / types 0 new / cycles 0 new; JIT 2332 compiled, 0 failed; decompile 0.
                                                               Not seen in game.
  86    86_viwaypoint    ViWaypoint     b92f58a4 -> 30f01701   report P11: the waypoint clears within [Map] WaypointClearRadius
                                                               (15 m; 0 = GTA V's own), once you've been further away. il_check access 0 / wrappers 174
                                                               of 174 / types 0 new / cycles 0 new; JIT 2335 compiled, 0 failed; decompile 0. Not seen in
                                                               game.
  87    87_vinoammo      ViNoAmmo       30f01701 -> 598d0623   report P3: guns emptied by GTA's
                                                               busted rule said nothing; picking / EQUIPping one with no ammo now says so. [Wheel]
                                                               NoAmmoNote = False: as before. il_check access 0 / wrappers 176 of 176 / types 0 new /
                                                               cycles 0 new; JIT 2339 compiled, 0 failed; decompile 0. Not seen in game.
  88    88_vicrimefeed   ViCrimeFeed    598d0623 -> babe302a   report B13: "Crime reported" is one
                                                               notification, not 2.x's line under the stars; the install also adds 2 Police rules to
                                                               Hud\Data\senders.txt. [Police] CrimeReported = Text / Off. il_check access 0 / wrappers
                                                               177 of 177 / types 0 new / cycles 0 new; JIT 2341 compiled, 0 failed; decompile 0. Not
                                                               seen in game.
  89    89_vileftpeds    ViLeftPeds     babe302a -> f749fb6d   The peds LeaveInWorld leaves after a switch (Lucia, ViSwitch's
                                                               Jason / stand-ins) were mission entities for good; past 90 s, when far or off screen,
                                                               they go back to the game (never Lucia's ped, her host or you). [Swap] ReleaseLeftPeds =
                                                               False: as before. il_check access 0 / wrappers 179 of 179 / types 0 new / cycles 0 new;
                                                               JIT 2347 compiled, 0 failed; decompile 0. Not seen in game.

Checks after every build (2026-12-02, after the 3cebd263 crash), besides the JIT check:
  tools\il_check\bin\Release\net48\il_check.exe access <dll> <ref dir>      members used from a type that may not use them
      (FieldAccessException / MethodAccessException in game; the publicized ref hides them at build). Must be 0.
  il_check wrappers <dll>        every wrapper X calls its kept original XCore, and XCore never calls X. Must be 0 wrong.
  il_check types <dll> <baseline dll> <ref dir>   a call argument whose type can't be the parameter's (on straight-line
      IL), new against the baseline. Must be 0. It flags b8bf24ad (227 new: step 29 had sent SHVDN's fixed-arity
      Function.Call overloads to ViNative(Hash, InputArgument[]): AccessViolation in game). Step 29 now retargets only
      exact signatures, and Function.Call only with a constant DRAW_RECT / DRAW_SPRITE / ARX / SET_CURSOR_POSITION hash,
      to the overload of the same arity (ViNative / ViNative1..16).
  il_check cycles <dll> <previous dll>   call cycles (with closures and overrides) the previous DLL doesn't have. Known,
      bounded: DrawFocusedWorldMarker <-> its EchoMark closure (step 28; the echo replays only when not replaying).
  Step 26's patcher makes private members used from another type internal (Widen): Clothing.Save, Consumables.Save
  (the latter a latent MethodAccessException since before step 26).

ViMinimap, after b0f58c2b (the live DLL of beta 11), the 3D city map (-> 1d0590f1; beta 12, not seen in game yet):
  dotnet build tools\il_patch\viminimap_city -c Release -p:ShvdnDir=<SHVDN folder>
  dotnet run --project tools\il_patch\patcher -c Release -- <b0f58c2b ViMinimap.dll> tools\il_patch\viminimap_city\bin\Release\ViMinimap.dll <out ViMinimap.dll> <SHVDN folder> MiniMap --add ViCityMap,ViCityBind,ViCitySettings,ViCityRoutes --redirect-call "Renderer/DrawMap:ViPicMap:ViCityMap"
  With MiniMap.settings CityMap=1 the map picture comes from ViMap3D.CityMap.Draw (src\ViMap3D\CityMap.cs, bound by
  reflection), which calls scripts\ViMap3D\vimap.dll (tools\vimap: its own off-screen Direct3D 11 device) on
  scripts\ViMap3D\city.bin, ground.bin and masks.bin (tools\mapbake: Los Santos's far-distance models, roads, water, sand,
  greenery, hill shading). The old View's camera is passed through unchanged. Wanted colour, search area, opacity and
  routes stay the old code's; the route is then taken back out CityRouteBehind percent where a building stands in
  front. CityMap=0, a world map mod's pictures, missing files or a failed draw: the old map, frame by frame.
  Keys: CityMap, CityColours (0 live, 1 GPS, 2 soft), CityHeight, CityShadows, CityOutlines, CityHaze, CityHills,
  CityRouteBehind, CityQuality (CityVi.cs's header).
  Checks: jit 297 compiled, 0 failed (b0f58c2b: 293); il_check access 8242/0, cycles 1 = 1.
  tools\vimap\hooktest runs the patched DLL's own Renderer.Render outside the game: with CityMap=0 its picture is
  identical, pixel for pixel, to b0f58c2b's; with CityMap=1 the whole Render takes 4.5 ms at 1080p (old map: 10.9 ms).
  tools\vimap\previews.py and truepreviews.py make the preview sheets.

Beta 13. From tools\il_patch\chain\124_viinput with step 123, LemonUI and ScriptHookVDotNet3 in build\in, and build\ref and build\out created:
  dotnet build patcher -c Release
  patcher\bin\Release\net48\patcher.exe publicize build\in\GTA6Hud.dll build\ref\GTA6Hud.dll build\in
  dotnet build helper -c Release
  patcher\bin\Release\net48\patcher.exe patch build\in\GTA6Hud.dll helper\bin\Release\net48\ViInput.dll build\out\GTA6Hud.dll build\in
ViMinimap from b0f58c2b, from the repository root:
  dotnet build tools\il_patch\viminimap_route -c Release -p:ShvdnDir=<SHVDN folder>
  dotnet run --project tools\il_patch\patcher -c Release -- <input DLL> tools\il_patch\viminimap_route\bin\Release\ViMinimap.dll <output DLL> <SHVDN folder> MiniMap --replace ViWantedMode --add V13Route,V13Stars --redirect-call "OnTick:StepRoute:V13Route,ViGather:ViReadStars:V13Stars"

Beta 14. tools\il_patch\chain\125_vifinish on step 124's output, same four commands as beta 13 (helper ViFinish.dll). GTA6Hud e24eb0e8 (md5).
ViMinimap on beta 13's 453790bc:
  dotnet build tools\il_patch\viminimap_edge -c Release -p:ShvdnDir=<SHVDN folder>
  dotnet run --project tools\il_patch\patcher -c Release -- <beta 13 DLL> tools\il_patch\viminimap_edge\bin\Release\ViMinimap.dll <output DLL> <SHVDN folder> MiniMap --add V14Icon,V14Load,V14Shop --redirect-call "EvalBlip:TryAddGameIcon:V14Icon"
Decimals: ScriptSettings.GetValue<float> reads the PC's own format (0.35 = 35 on a comma PC). In our sources use Config.Get; never GetValue(.., 0.5f).
build\pkg_b14\tests\ has the decimal and 3D map ground tests.

Beta 15. tools\il_patch\chain\126_vilight on step 125's output, same four commands (helper ViLight.dll, patcher also redirects 20 vix_map* names to V15Map). GTA6Hud 6de1c93c (md5).
ViMinimap: city map (viminimap_city) on beta 14's e7fcab91; the exact command is in build\b15_city\patch.sh. Result 63a63339.
City style of the pause map: tools\mapbake\citytiles.py bakes the tiles, build\b15_city\pack.py packs them (vic_*), tools\build_hudfonts_pack.py --ytd puts them in vihudfonts (Enhanced: gen9 folder).
build\b15_city\pausesim draws the pause map outside the game with the real tiles, old and new.
