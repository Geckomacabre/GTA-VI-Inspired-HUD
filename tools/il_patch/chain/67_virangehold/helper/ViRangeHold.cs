// GTA6Hud chain step 67 (2026-12-03, on 7e4e15ae = step 66): with our gun store on, step 66 held GTA's context (E)
// for the whole gun store visit, so the shooting range (stock gameplay) didn't take E either. The hold is now released
// at the range's entrance.
//
// The range (launcher_range.c / range_modern.c):
//  - launcher_range runs from a world point at the range entrance. With the player in a 2 m box around that point
//    (IS_ENTITY_AT_COORD, 2 / 2 / 2 m; SP only once the range is unlocked), it registers its own context intention
//    in the same table as gunclub_shop (func_54 -> Global_45696) and shows "PLAY_RANGE" with the price
//    (func_53: PLAY_RANGE + ADD_TEXT_COMPONENT_INTEGER(14)). context_controller sets the slot's f_4 on a just-pressed
//    (2, 51), as for the shops; launcher_range then turns control off and starts range_modern.
//  - The prompt shows while step 66's hold is on (the launcher doesn't read 51 to register), so it is the signal.
//
// Fix (step 66's VshHold, replaced whole; the latch rules are unchanged):
//  - In a gun store visit, the hold is released while:
//     - the PLAY_RANGE prompt shows (launcher_range running); the player's spot is learnt then (session only);
//     - launcher_range runs and the player is within 3 m of a learnt spot;
//     - range_modern runs (the range itself).
//  - Released, E is stock: context_controller sees 51 released, and the next E starts the range.
//  - Resumed only once the player is 3 m or more from the learnt spot, the range prompt has been gone 300 ms, and no
//    help message shows. The first held frame reads as a press to context_controller, so the hold must not come back
//    while any context intention could be registered; GTA's own browse at the counter registers with its help shown.
//    The cost: walking from the range straight into the counter's browse spot (no gap), GTA's browse can take E until
//    the player steps out of it.
//  - The visit latch stays while released: leaving the interior ends it as before.
//  - Clothes / barber are untouched.
//  - PauseMenu\pause.log: "GTA shop context released: shooting range" once per release.
using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViRangeHold
{
    public static bool _viRangeHoldDone;
    public static int _vrLauncherHash, _vrRangeHash;
    public static bool _vrReleased;
    public static int _vrNearAt;
    public static float[] _vrSpots;
    public static int _vrSpotCount;

    static bool VrHelp(bool price)
    {
        Function.Call(Hash.BEGIN_TEXT_COMMAND_IS_THIS_HELP_MESSAGE_BEING_DISPLAYED, "PLAY_RANGE");
        if (price) Function.Call(Hash.ADD_TEXT_COMPONENT_INTEGER, 14);
        return Function.Call<bool>(Hash.END_TEXT_COMMAND_IS_THIS_HELP_MESSAGE_BEING_DISPLAYED, 0);
    }

    // remembers where the range prompt showed (session only, up to 8 spots)
    static void VrLearn(Vector3 p)
    {
        if (_vrSpots == null) _vrSpots = new float[24];
        for (int i = 0; i < _vrSpotCount; i++)
        {
            float dx = _vrSpots[i * 3] - p.X, dy = _vrSpots[i * 3 + 1] - p.Y, dz = _vrSpots[i * 3 + 2] - p.Z;
            if (dx * dx + dy * dy + dz * dz < 1f) return;
        }
        int slot = _vrSpotCount < 8 ? _vrSpotCount++ : 7;
        _vrSpots[slot * 3] = p.X;
        _vrSpots[slot * 3 + 1] = p.Y;
        _vrSpots[slot * 3 + 2] = p.Z;
    }

    static bool VrNearSpot(Vector3 p)
    {
        for (int i = 0; i < _vrSpotCount; i++)
        {
            float dx = _vrSpots[i * 3] - p.X, dy = _vrSpots[i * 3 + 1] - p.Y, dz = _vrSpots[i * 3 + 2] - p.Z;
            if (dx * dx + dy * dy + dz * dz < 9f) return true;
        }
        return false;
    }

    // the range wants E this frame
    static bool VrRange(Ped player)
    {
        if (_vrLauncherHash == 0)
        {
            _vrLauncherHash = Game.GenerateHash("launcher_range");
            _vrRangeHash = Game.GenerateHash("range_modern");
        }
        if (H.VshRunning(_vrRangeHash)) return true;
        if (!H.VshRunning(_vrLauncherHash)) return false;
        Vector3 p = player.Position;
        if (VrHelp(true) || VrHelp(false))
        {
            VrLearn(p);
            return true;
        }
        return VrNearSpot(p);
    }

    public static void GTA6Hud__VshHold(H hud, Ped player)
    {
        string which = null;
        try
        {
            if (H._vshLatched != null && H.VshStillIn(hud, player)) which = H._vshLatched;
            else
            {
                H._vshLatched = null;
                which = H.VshWhich(hud, player);
                if (which != null)
                {
                    H._vshLatched = which;
                    H._vshLatchedHash = which == "clothes_shop_sp" ? H._vshClothesHash : which == "hairdo_shop_sp" ? H._vshHairHash : H._vshGunHash;
                }
            }
        }
        catch { which = null; H._vshLatched = null; }

        bool release = false;
        if (which == "gunclub_shop")
        {
            try
            {
                int now = Environment.TickCount;
                if (VrRange(player))
                {
                    _vrNearAt = now;
                    if (!_vrReleased)
                    {
                        _vrReleased = true;
                        try { hud.PauseLog("GTA shop context released: shooting range"); } catch { }
                    }
                }
                else if (_vrReleased)
                {
                    // back on only where no context intention can take the first held frame as a press
                    int since = now - _vrNearAt;
                    if (since >= 300 && !VrNearSpot(player.Position) && !Function.Call<bool>(Hash.IS_HELP_MESSAGE_BEING_DISPLAYED))
                        _vrReleased = false;
                }
                release = _vrReleased;
            }
            catch { release = _vrReleased; }
        }
        else _vrReleased = false;

        if (which != null)
        {
            if (!release) Function.Call(Hash.SET_CONTROL_VALUE_NEXT_FRAME, 2, 51, 1f);
            if (which != H._vshLogged)
            {
                H._vshLogged = which;
                try { hud.PauseLog("GTA shop context held: " + which); } catch { }
            }
        }
        else H._vshLogged = null;
    }
}
