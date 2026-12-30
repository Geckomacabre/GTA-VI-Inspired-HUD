// GTA6Hud chain step 72 (2026-12-04, on 0759fe1b = step 71): Esc gave GTA's pause for ~10 min in a safehouse while no
// wardrobe was open (PauseMenu\pause.log 2026-12-03 22:56-23:05; 3.0 refs\bug_2026-12-04_title_says_vi.png).
//
// Cause (steps 61 / 66, ViGtaMenu -> VshFind):
//  - wardrobe_sp runs the whole time the player is in a safehouse (it waits for the wardrobe's trigger), not only
//    while its list is open.
//  - So any "player control off" or foreign script camera there counted as the wardrobe's menu, and VwLearn stored
//    the player's position as "the wardrobe's spot".
//  - From then on, "within 3 m of its spot" held the pause wherever the player stood near it. pause.log: 22:56:08
//    script camera (learnt), 22:56:23 / 22:56:35 within 3 m, 23:01:22 player control off, 23:05:31-38 five Esc presses
//    refused.
//
// The signal (wardrobe_sp.c, calamity-inc decompile):
//  - Opening the list (func_10, browse state 0) runs func_6905("CLO_MNU"): REQUEST_ADDITIONAL_TEXT("CLO_MNU", 9), and
//    opens once HAS_THIS_ADDITIONAL_TEXT_LOADED (player control off, its camera, the list).
//  - Closing it runs func_284(1, -1): CLEAR_ADDITIONAL_TEXT(9). So does the script's cleanup.
//  - So the list is open (or opening) exactly while CLO_MNU is loaded in additional-text slot 9.
//
// Fix: ViGtaMenu replaced.
//  - A wardrobe (wardrobe_sp / wardrobe_mp) counts only while it runs and CLO_MNU is loaded in slot 9: "its list is
//    open".
//  - Player control and script cameras no longer count for wardrobes, and no spot is learnt or used. VwLearn / VwNear
//    stay in the DLL, uncalled.
//  - Shops (clothes_shop_sp, hairdo_shop_sp, tattoo_shop, gunclub_shop, carmod_shop) as before: running, plus player
//    control off or a script camera that isn't one of ours (_wCam, _gsCam, _cCam, _shopCamera).
//  - pause.log line as before: "pause held for GTA menu: <script> (<why>)".
using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViWardMenu
{
    public static bool _viWardMenuDone;

    static bool VwmOurCam(H hud, int cam)
    {
        if (hud == null || cam == -1) return false;
        Camera c;
        c = hud._wCam; if (c != null && c.Handle == cam) return true;
        c = hud._gsCam; if (c != null && c.Handle == cam) return true;
        c = hud._cCam; if (c != null && c.Handle == cam) return true;
        c = hud._shopCamera; if (c != null && c.Handle == cam) return true;
        return false;
    }

    // a safehouse wardrobe's list is open: wardrobe_sp loads its menu text (CLO_MNU) into slot 9 while the list is up
    static bool VwmListOpen()
    {
        return Function.Call<bool>(Hash.HAS_THIS_ADDITIONAL_TEXT_LOADED, "CLO_MNU", 9);
    }

    static string VwmFind(H hud, Ped player)
    {
        for (int w = 0; w < 2; w++)
        {
            string name = w == 0 ? "wardrobe_sp" : "wardrobe_mp";
            if (!H.VwRunning(name)) continue;
            if (VwmListOpen())
            {
                H._vwName = name;
                return "its list is open";
            }
        }
        bool noControl = !Function.Call<bool>(Hash.IS_PLAYER_CONTROL_ON, Game.Player.Handle);
        int cam = Function.Call<int>(Hash.GET_RENDERING_CAM);
        bool scriptCam = cam != -1 && !VwmOurCam(hud, cam);
        string signal = noControl ? "player control off" : scriptCam ? "script camera" : null;
        if (signal == null) return null;
        for (int s = 0; s < 5; s++)
        {
            string name = s == 0 ? "clothes_shop_sp" : s == 1 ? "hairdo_shop_sp" : s == 2 ? "tattoo_shop" : s == 3 ? "gunclub_shop" : "carmod_shop";
            if (H.VwRunning(name))
            {
                H._vwName = name;
                return signal;
            }
        }
        return null;
    }

    public static string GTA6Hud__ViGtaMenu(H hud, Ped player)
    {
        int frame = Game.FrameCount;
        if (frame == H._vwFrame) return H._vwWhy == null ? null : H._vwName;
        H._vwFrame = frame;
        H._vwWhy = null;
        try { H._vwWhy = VwmFind(hud, player); } catch { H._vwWhy = null; }
        string name = H._vwWhy == null ? null : H._vwName;
        if (name != H._vwLogged)
        {
            H._vwLogged = name;
            if (name != null && hud != null) hud.PauseLog("pause held for GTA menu: " + name + " (" + H._vwWhy + ")");
        }
        return name;
    }
}
