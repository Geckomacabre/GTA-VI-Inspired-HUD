GTA6Hud chain step 80: ViSearchTip (report B13). Written 2026-12-04 on step 78's output.

  80    80_visearchtip   ViSearchTip    21cff872 -> 0e60de64   (on 79; first tried on 78: 3c91e027 -> 22e42696)

CAUSE  GTA6Hud's 2.x police search tip, DrawPoliceSearchTipCore, draws its own box at the top left (canvas 18, 188) for
       7 s when the stars go grey and the police memory knows your face, outfit or car: a grey rect, ChaletLondon text
       "The cops are searching for you / and they have your description", the known icons and a red star. Not a feed
       card, so it is the "old style" wanted notice next to 3.0's notifications.
FIX    DrawPoliceSearchTipCore is replaced (its original kept as DrawPoliceSearchTipCoreCore; step 31's
       DrawPoliceSearchTip cover check stays in front). On the tip's rising edge it sends ONE note through GTA6Hud.Notify
       (its queue, its translation, ViExtras' feed card and sender): "The cops are searching for you. They know your
       face, outfit and car." (only what they know). No box. GTA6Hud.ini [Police] SearchTip = Box gives the old box
       back; Feed is the default (read every 2 s, also when the key is missing).
PATCHER step 78's copier with Helper/Marker changed (ViSearchTip / _viSearchTipDone) and step 78's three
       step-specific Redirect calls taken out. The helper uses no generic BCL members (this copier can't import them).

BUILD  (work folder = this folder; build\in = the input GTA6Hud.dll + ScriptHookVDotNet3.dll + LemonUI.SHVDN3.dll)
  dotnet build patcher -c Release -o patcher\bin\out
  patcher\bin\out\patcher.exe publicize build\in\GTA6Hud.dll build\ref\GTA6Hud.dll build\in
  dotnet build helper -c Release -o build\helper
  patcher\bin\out\patcher.exe patch build\in\GTA6Hud.dll build\helper\ViSearchTip.dll build\out\GTA6Hud.dll build\in
  -> "bodies replaced: GTA6Hud.DrawPoliceSearchTipCore; originals kept as: DrawPoliceSearchTipCoreCore;
      added to GTA6Hud: VstCfg, VstText; fields _viSearchTipDone, _vstCfgAt, _vstCfgRead, _vstBox"

CHECKS (on 79: 21cff872 -> 0e60de64; the same on 78 gave 70415 refs / 2298 JIT)
  il_check access: 70420 refs, 0 not allowed; wrappers: 165 pairs, 0 wrong; cycles: 4 = 4 baseline, 0 new;
  jit (with LemonUI beside it): 2299 compiled, 0 failed. Not tested in game.

INI (GTA6Hud.ini, top [Police] section, after "MemoryEnabled = ...", only if missing; LF endings like the live ini):
; SearchTip: when the cops lose sight of you but know your face, outfit or car. Feed = one notification (GTA VI's
; style); Box = the old box under the stars.
SearchTip = Feed
  (Missing key = Feed. MemoryEnabled = False means the police remember nothing, so the tip never shows at all.)
