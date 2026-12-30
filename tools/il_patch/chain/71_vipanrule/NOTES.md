# GTA6Hud step 71 (ViPanRule): the pause map moves only while zoomed in

Written 2026-12-04 by the extras worker for 663d to build and stage (as c8_gta6hud_71). Base: step 70, live
GTA6Hud.dll md5 0FF8E6C5.

**The bug.** `3.0 refs\bug_2026-12-04_pausemap_moves.mp4`. The author: "it moves when I move around; it should only move
when I click and drag, and only when zoomed in far enough."

**The cause.**
- In 3D (step 40), PauseMapInputCore turned and tilted the view from GET_DISABLED_CONTROL_NORMAL 220 / 221, the right
  stick's script axes. On PC those two are the mouse, so every mouse move turned and tilted the view.
- In 2D, the map never moved on plain mouse movement:
  - the drag needs control 237 held;
  - the arrows / stick pan is 30 / 31.
- But 2D panned at every zoom, and the wheel zoom moved the centre even at the widest zoom.

**The rule** (ViPanRule.cs; 2D and 3D):
- The map pans only while max(zoom, zoom target) >= `[PauseMap] PanMinZoom`.
- PanMinZoom is the zoom where the map first runs past the top and bottom of the screen: 1080 canvas px / 1536 map
  units = **0.703125**. The widest zoom is MapMinZoom 0.646875 (the map 994 px tall). With step 49's photo map, the
  value is scaled to the map's height.
- Below it:
  - no drag (a click without moving still sets the waypoint);
  - no arrow / WASD / stick pan;
  - no pad snap to blips;
  - the wheel zooms about the centre, not the cursor;
  - the map eases back to its own centre.
- Above it: as before.
- Recentre (C, pad recentre in both places) always works. It puts the player in the middle, and from below PanMinZoom
  it zooms back in to the opening zoom 2.4, so the recentre isn't undone.
- 3D:
  - 220 / 221 are read only with UsingPad(); the mouse turns with Q / E and tilts with R / F.
  - A recentre takes the core's centre as it is. It used to be turned by the heading like a pan.
  - 3D stays off (Map3DLive = False).

**Replaced whole:** PauseMapInput, PauseMapInputCore (step 40), PauseMapInputCoreCore (step 42), and
PauseMapInputCoreCoreCore (the 2D input). They were copied from the decompile of 0ff8e6c5, with only the rule added.

**Added:**
- VprMin, VprOk, VprCentre, VprRecentre;
- fields _viPanRuleDone, _vprMin, _vprAt, _vprRecentred.

**The ini line.** GTA6Hud.ini [PauseMap]. The code default is the same, so the line is optional:

    ; How far in the pause map must be zoomed before it can be moved (drag, arrows, stick).
    ; 0.703125 = as soon as the map is taller than the screen; at the widest zoom it stays centred.
    PanMinZoom = 0.703125

## Check build (here, 2026-12-04; 663d's build is the one that ships)

| Check | Result |
|---|---|
| out GTA6Hud.dll | md5 0759FE1B43A16BA1AE80F6C3A01C38A0 |
| il_check access | 69523 checked, 0 not allowed |
| il_check wrappers | 152 of 152 |
| il_check types | 0 new |
| il_check cycles | 4 = baseline 4, 0 new |
| JIT GTA6Hud.GTA6Hud | 2229 compiled, 0 failed |
| Decompile vs 0ff8e6c5 | only the 4 methods, the 4 new fields and the 4 new methods; 0 `(InputArgument[])(object)` |

Not seen in game.
