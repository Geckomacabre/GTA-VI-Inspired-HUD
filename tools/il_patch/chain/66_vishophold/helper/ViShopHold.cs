

using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViShopHold
{
    public static bool _viShopHoldDone;
    public static int _vshClothesHash, _vshHairHash, _vshGunHash;
    public static int _vshServesAt;
    public static bool _vshServes;
    public static int _vshServesModel;
    public static string _vshLogged;
    public static string _vshLatched;   // the shop held this visit, or null
    public static int _vshLatchedHash;

    static bool VshRunning(int hash)
    {
        return Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, hash) > 0;
    }

    // our wardrobe can dress this ped (as DrawWardrobePromptCore checks), re-read every 500 ms
    static bool VshServes(H hud, Ped player)
    {
        int now = Environment.TickCount;
        int model = player.Model.Hash;
        if (model == _vshServesModel && now - _vshServesAt < 500 && now - _vshServesAt >= 0) return _vshServes;
        _vshServesAt = now;
        _vshServesModel = model;
        _vshServes = false;
        try
        {
            if (H.PedKey(player) == null) return false;
            H.WSet s;
            if (!hud.TryWSet(player, out s)) return false;
            _vshServes = H.PackLoaded(player, s);
        }
        catch { _vshServes = false; }
        return _vshServes;
    }

    // the shop whose context is held this frame, or null
    static string VshWhich(H hud, Ped player)
    {
        if (player == null || !player.Exists() || player.IsDead || player.IsInVehicle()) return null;
        if (hud.MissionNeedsVanillaShops()) return null;
        if (Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, player) == 0) return null;
        if (_vshClothesHash == 0)
        {
            _vshClothesHash = Game.GenerateHash("clothes_shop_sp");
            _vshHairHash = Game.GenerateHash("hairdo_shop_sp");
            _vshGunHash = Game.GenerateHash("gunclub_shop");
        }
        if (!H._viWardrobeOff)
        {
            bool clothes = VshRunning(_vshClothesHash);
            bool hair = !clothes && VshRunning(_vshHairHash);
            if ((clothes || hair) && (hud._wPhase != 0 || VshServes(hud, player)))
                return clothes ? "clothes_shop_sp" : "hairdo_shop_sp";
        }
        if (!H._viGunStoreOff && !H.IsLucia(player) && VshRunning(_vshGunHash)) return "gunclub_shop";
        return null;
    }

    // the latched visit still holds: same shop thread, still inside, toggle still on, no vanilla-shop mission
    static bool VshStillIn(H hud, Ped player)
    {
        if (player == null || !player.Exists() || player.IsDead || player.IsInVehicle()) return false;
        if (hud.MissionNeedsVanillaShops()) return false;
        if (Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, player) == 0) return false;
        if (!VshRunning(_vshLatchedHash)) return false;
        if (_vshLatched == "gunclub_shop") return !H._viGunStoreOff;
        return !H._viWardrobeOff;
    }

    static void VshHold(H hud, Ped player)
    {
        string which = null;
        try
        {
            if (_vshLatched != null && VshStillIn(hud, player)) which = _vshLatched;
            else
            {
                _vshLatched = null;
                which = VshWhich(hud, player);
                if (which != null)
                {
                    _vshLatched = which;
                    _vshLatchedHash = which == "clothes_shop_sp" ? _vshClothesHash : which == "hairdo_shop_sp" ? _vshHairHash : _vshGunHash;
                }
            }
        }
        catch { which = null; _vshLatched = null; }
        if (which != null)
        {
            Function.Call(Hash.SET_CONTROL_VALUE_NEXT_FRAME, 2, 51, 1f);
            if (which != _vshLogged)
            {
                _vshLogged = which;
                try { hud.PauseLog("GTA shop context held: " + which); } catch { }
            }
        }
        else _vshLogged = null;
    }

    // UpdateWardrobe as before (the try / catch around UpdateWardrobeCore), the hold first. It runs every frame the
    // races and customs don't own (the tick's Races || Customs || Wardrobe || GunStore chain), our menus open or not.
    public static bool GTA6Hud__UpdateWardrobe(H hud, Ped player)
    {
        VshHold(hud, player);
        try
        {
            return hud.UpdateWardrobeCore(player);
        }
        catch
        {
            try { hud.ShutdownWardrobe(); } catch { }
            throw;
        }
    }

    // ---- step 61's GTA-menu check, with our own shop cameras left out of "script camera"

    static bool VshOurCam(H hud, int cam)
    {
        if (hud == null || cam == -1) return false;
        Camera c;
        c = hud._wCam; if (c != null && c.Handle == cam) return true;
        c = hud._gsCam; if (c != null && c.Handle == cam) return true;
        c = hud._cCam; if (c != null && c.Handle == cam) return true;
        c = hud._shopCamera; if (c != null && c.Handle == cam) return true;
        return false;
    }

    static string VshFind(H hud, Ped player)
    {
        bool noControl = !Function.Call<bool>(Hash.IS_PLAYER_CONTROL_ON, Game.Player.Handle);
        int cam = Function.Call<int>(Hash.GET_RENDERING_CAM);
        bool scriptCam = cam != -1 && !VshOurCam(hud, cam);
        string signal = noControl ? "player control off" : scriptCam ? "script camera" : null;
        Vector3 p = player != null && player.Exists() ? player.Position : Vector3.Zero;
        for (int w = 0; w < 2; w++)
        {
            string name = w == 0 ? "wardrobe_sp" : "wardrobe_mp";
            if (!H.VwRunning(name)) continue;
            if (signal != null)
            {
                if (player != null) H.VwLearn(p);
                H._vwName = name;
                return signal;
            }
            if (H.VwNear(p))
            {
                H._vwName = name;
                return "within 3 m of its spot";
            }
        }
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
        try { H._vwWhy = VshFind(hud, player); } catch { H._vwWhy = null; }
        string name = H._vwWhy == null ? null : H._vwName;
        if (name != H._vwLogged)
        {
            H._vwLogged = name;
            if (name != null && hud != null) hud.PauseLog("pause held for GTA menu: " + name + " (" + H._vwWhy + ")");
        }
        return name;
    }
}
