// GTA6Hud chain step 73 (2026-12-04, on 20cc6d27 = step 72): GTA's shops hold the pause only while their own list is
// open, not on any player-control-off or foreign script camera while the shop script runs (it runs the whole time
// you're in or near the shop). Same idea as step 72's wardrobe.
//
// The signal (calamity-inc decompiles):
//  - Every shop opens its list through the shared shop-menu helper. It loads its menu text into additional-text slot
//    9: REQUEST_ADDITIONAL_TEXT(<label>, 9) via Global_24569.f_6238.
//  - Closing the list clears slot 9 (CLEAR_ADDITIONAL_TEXT(9)), and so does the script's cleanup.
//  - The labels:
//      clothes_shop_sp  CLO_MNU   loaded only in browse (f_11 == 4, func_185)
//      hairdo_shop_sp   HAR_MNU   only in browse (f_11 == 4, func_23)
//      tattoo_shop      TAT_MNU   only in browse (case 4, func_276)
//      gunclub_shop     GUN_MNU   in browse (case 4, func_247), and pre-loaded while the player stands in the counter's
//                                 browse locate (func_1227), before E
//      carmod_shop      MOD_MNU   in browse (f_11 == 4, func_102), in the drive-in state (f_11 == 1, func_3447) and
//                                 func_3688
//  - So the text says "at the counter or in the list". While the list is up, each shop has player control off and its
//    own camera.
//
// The rule (ViGtaMenu replaced; wardrobes as step 72):
//  - A shop is in use while its script runs, its own menu text is loaded in slot 9, and the player has no control or a
//    script camera that isn't one of ours renders.
//  - At the gun club's counter (text pre-loaded, control on, no camera) and anywhere else in a shop, the VI pause
//    opens.
//  - Wardrobes (wardrobe_sp / wardrobe_mp): running and CLO_MNU loaded in slot 9 ("its list is open"), as step 72.
//  - pause.log as before: "pause held for GTA menu: <script> (<why>)".
using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViShopMenu
{
    public static bool _viShopMenuDone;

    // no static arrays: the copier doesn't bring a helper's static constructor along
    static string VsmShop(int s)
    {
        return s == 0 ? "clothes_shop_sp" : s == 1 ? "hairdo_shop_sp" : s == 2 ? "tattoo_shop" : s == 3 ? "gunclub_shop" : "carmod_shop";
    }

    static string VsmLabel(int s)
    {
        return s == 0 ? "CLO_MNU" : s == 1 ? "HAR_MNU" : s == 2 ? "TAT_MNU" : s == 3 ? "GUN_MNU" : "MOD_MNU";
    }

    static bool VsmOurCam(H hud, int cam)
    {
        if (hud == null || cam == -1) return false;
        Camera c;
        c = hud._wCam; if (c != null && c.Handle == cam) return true;
        c = hud._gsCam; if (c != null && c.Handle == cam) return true;
        c = hud._cCam; if (c != null && c.Handle == cam) return true;
        c = hud._shopCamera; if (c != null && c.Handle == cam) return true;
        return false;
    }

    // a shop's (or wardrobe's) menu text in additional-text slot 9, where GTA's shop menus keep theirs while up
    static bool VsmText9(string label)
    {
        return Function.Call<bool>(Hash.HAS_THIS_ADDITIONAL_TEXT_LOADED, label, 9);
    }

    static string VsmFind(H hud, Ped player)
    {
        for (int w = 0; w < 2; w++)
        {
            string name = w == 0 ? "wardrobe_sp" : "wardrobe_mp";
            if (!H.VwRunning(name)) continue;
            if (VsmText9("CLO_MNU"))
            {
                H._vwName = name;
                return "its list is open";
            }
        }
        string signal = null;
        for (int s = 0; s < 5; s++)
        {
            if (!H.VwRunning(VsmShop(s)) || !VsmText9(VsmLabel(s))) continue;
            if (signal == null)
            {
                bool noControl = !Function.Call<bool>(Hash.IS_PLAYER_CONTROL_ON, Game.Player.Handle);
                int cam = Function.Call<int>(Hash.GET_RENDERING_CAM);
                bool scriptCam = cam != -1 && !VsmOurCam(hud, cam);
                signal = noControl ? "its list is open, player control off" : scriptCam ? "its list is open, its camera" : "";
            }
            if (signal.Length == 0) return null;   // at the counter (text pre-loaded) but no list up
            H._vwName = VsmShop(s);
            return signal;
        }
        return null;
    }

    public static string GTA6Hud__ViGtaMenu(H hud, Ped player)
    {
        int frame = Game.FrameCount;
        if (frame == H._vwFrame) return H._vwWhy == null ? null : H._vwName;
        H._vwFrame = frame;
        H._vwWhy = null;
        try { H._vwWhy = VsmFind(hud, player); } catch { H._vwWhy = null; }
        string name = H._vwWhy == null ? null : H._vwName;
        if (name != H._vwLogged)
        {
            H._vwLogged = name;
            if (name != null && hud != null) hud.PauseLog("pause held for GTA menu: " + name + " (" + H._vwWhy + ")");
        }
        return name;
    }
}
