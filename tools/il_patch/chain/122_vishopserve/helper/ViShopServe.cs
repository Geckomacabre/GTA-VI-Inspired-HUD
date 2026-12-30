

using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViShopServe
{
    static bool _viShopServeDone;
    static bool _vsgCfgRead;
    static int _vsgCfgAt;
    static bool _vsgOn;
    static int _vsgRoom;          // the interior the notes below are about
    static int _vsgRoomModel;
    static bool _vsgRoomNone;     // nothing for this character in this store: the key is GTA's until they leave
    static bool _vsgGave;         // the key was given back at a stand the HUD has nothing at
    static bool _vsgAreaSeen;
    static int _vsgAreaAt;        // the last tick inside any stand's area
    static bool _vsgDenied;       // the hold is wanted by VshWhich's own rules and kept off by this step's
    static int _vsgDeniedAt;
    static bool _vsgScanRead;
    static int _vsgScanAt;
    static bool _vsgIn;           // inside a stand's area
    static bool _vsgInServed;     // ... one the HUD's prompt can come up at
    static string _vsgLogged;

    static bool VsgOn(H hud)
    {
        int now = H.VtTick();
        if (_vsgCfgRead && now - _vsgCfgAt < 2000 && now - _vsgCfgAt >= 0) return _vsgOn;
        _viShopServeDone = true;
        _vsgCfgAt = now;
        _vsgOn = true;
        if (hud == null) return _vsgOn;
        _vsgCfgRead = true;
        try { _vsgOn = hud.Settings.GetValue("Menus", "ShopKeyWhenServed", true); }
        catch { }
        return _vsgOn;
    }

    static void VsgNote(H hud, string line)
    {
        if (line == _vsgLogged) return;
        _vsgLogged = line;
        try { hud.PauseLog(line); }
        catch { }
    }

    // the prompt's own test (DrawWardrobePromptCore): this kind of stand, a name for it and at least one rack
    static bool VsgStandOk(H hud, int i, string ped, H.WSet s, bool lj, bool hair)
    {
        string key = H.ShopStands[i].Key;
        if (!lj && (key == "BARBER") != hair) return false;
        string online;
        if (hud.StandLabel(key, ped, out online) == null) return false;
        return ((System.Collections.ICollection)hud.BuildRacks(key, ped, s)).Count > 0;
    }

    // what the prompt needs before it looks at stands; false: it can't come up at all
    static bool VsgCan(H hud, Ped player, out string ped, out H.WSet s, out bool lj, out bool hair)
    {
        s = null;
        lj = false;
        hair = false;
        ped = H.PedKey(player);
        if (ped == null || !hud.TryWSet(player, out s) || s == null) return false;
        lj = H.ViIsLuciaOrJason(player);
        bool clothes = lj || hud.InShopScript("clothes_shop_sp");
        hair = !lj && hud.InShopScript("hairdo_shop_sp");
        if (!clothes && !hair) return false;
        return H.PackLoaded(player, s);
    }

    // _vsgIn / _vsgInServed, with the prompt's own reach (6 m of the rack, inside the stand's area)
    static void VsgScan(H hud, Ped player)
    {
        int now = H.VtTick();
        if (_vsgScanRead && now - _vsgScanAt < 150 && now - _vsgScanAt >= 0) return;
        _vsgScanRead = true;
        _vsgScanAt = now;
        _vsgIn = false;
        _vsgInServed = false;
        string ped;
        H.WSet s;
        bool lj, hair;
        bool can = VsgCan(hud, player, out ped, out s, out lj, out hair);
        Vector3 pos = player.Position;
        int n = H.ShopStands.Length;
        for (int i = 0; i < n; i++)
        {
            Vector3 rack = H.ShopStands[i].Rack;
            if (Vector3.Distance2D(pos, rack) > 6f) continue;
            Vector3 a = H.ShopStands[i].A;
            Vector3 b = H.ShopStands[i].B;
            if (!Function.Call<bool>(Hash.IS_ENTITY_IN_ANGLED_AREA, player, a.X, a.Y, a.Z, b.X, b.Y, b.Z, H.ShopStands[i].Width, false, true, 0)) continue;
            _vsgIn = true;
            if (can && VsgStandOk(hud, i, ped, s, lj, hair))
            {
                _vsgInServed = true;
                break;
            }
        }
        if (_vsgIn)
        {
            _vsgAreaSeen = true;
            _vsgAreaAt = now;
        }
    }

    // a stand of this store the prompt can come up at for this character (the stands VsrScan counts: 40 m, same interior)
    static bool VsgRoomServed(H hud, Ped player, int room)
    {
        string ped;
        H.WSet s;
        bool lj, hair;
        if (!VsgCan(hud, player, out ped, out s, out lj, out hair)) return false;
        Vector3 pos = player.Position;
        int n = H.ShopStands.Length;
        for (int i = 0; i < n; i++)
        {
            Vector3 rack = H.ShopStands[i].Rack;
            if (Vector3.Distance2D(pos, rack) > 40f) continue;
            if (Function.Call<int>(Hash.GET_INTERIOR_AT_COORDS, rack.X, rack.Y, rack.Z) != room) continue;
            if (VsgStandOk(hud, i, ped, s, lj, hair)) return true;
        }
        return false;
    }

    static void VsgRoomIs(Ped player)
    {
        int room = Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, player);
        int model = player.Model.Hash;
        if (room == _vsgRoom && model == _vsgRoomModel) return;
        _vsgRoom = room;
        _vsgRoomModel = model;
        _vsgRoomNone = false;
        _vsgGave = false;
        _vsgAreaSeen = false;
        _vsgScanRead = false;
        _vsgLogged = null;
    }

    static bool VsgDeny()
    {
        _vsgDenied = true;
        _vsgDeniedAt = H.VtTick();
        return true;
    }

    // true: the hold must not begin now
    static bool VsgHoldOff(H hud, Ped player)
    {
        VsgRoomIs(player);
        if (_vsgRoomNone) return VsgDeny();
        VsgScan(hud, player);
        int now = H.VtTick();
        if (_vsgIn) return VsgDeny();
        if (_vsgAreaSeen && now - _vsgAreaAt < 300 && now - _vsgAreaAt >= 0) return VsgDeny();
        if (_vsgGave)
        {
            if (!Function.Call<bool>(Hash.IS_PLAYER_CONTROL_ON, Game.Player.Handle)) return VsgDeny();
            if (Function.Call<bool>(Hash.IS_HELP_MESSAGE_BEING_DISPLAYED)) return VsgDeny();
        }
        if (!VsgRoomServed(hud, player, _vsgRoom))
        {
            _vsgRoomNone = true;
            VsgNote(hud, "GTA shop context left to GTA: the HUD has no stand for this character here");
            return VsgDeny();
        }
        if (_vsgGave) VsgNote(hud, "GTA shop context taken back: away from the stands");
        _vsgGave = false;
        return false;
    }

    // ---------------------------------------------------------------- VshWhich: where the hold begins

    public static string ViCore__VshWhich(H hud, Ped player) { return null; }

    public static string GTA6Hud__VshWhich(H hud, Ped player)
    {
        string r = ViCore__VshWhich(hud, player);
        try
        {
            if (r != "clothes_shop_sp" && r != "hairdo_shop_sp")
            {
                _vsgDenied = false;
                return r;
            }
            if (!VsgOn(hud) || hud._wPhase != 0 || !hud._wLoaded)
            {
                _vsgDenied = false;
                return r;
            }
            if (VsgHoldOff(hud, player)) return null;
            _vsgDenied = false;
            return r;
        }
        catch
        {
            _vsgDenied = false;
            return r;
        }
    }

    // ---------------------------------------------------------------- VshStillIn: where the hold goes on

    public static bool ViCore__VshStillIn(H hud, Ped player) { return false; }

    public static bool GTA6Hud__VshStillIn(H hud, Ped player)
    {
        bool r = ViCore__VshStillIn(hud, player);
        if (!r) return false;
        try
        {
            string held = H._vshLatched;
            if (held != "clothes_shop_sp" && held != "hairdo_shop_sp") return true;
            if (!VsgOn(hud) || hud._wPhase != 0 || !hud._wLoaded) return true;
            VsgRoomIs(player);
            VsgScan(hud, player);
            if (_vsgIn && !_vsgInServed)
            {
                _vsgGave = true;
                VsgNote(hud, "GTA shop context given back: the HUD has nothing at this stand");
                return false;
            }
            return true;
        }
        catch
        {
            return true;
        }
    }

    // ---------------------------------------------------------------- the wardrobe prompt while the key is GTA's

    public static void ViCore__DrawWardrobePromptCore(H self, Ped player) { }

    public static void GTA6Hud__DrawWardrobePromptCore(H self, Ped player)
    {
        if (_vsgDenied)
        {
            int since = H.VtTick() - _vsgDeniedAt;
            if (since >= 0 && since < 1000) return;   // GTA's own shop answers E here: no second menu on the same press
        }
        ViCore__DrawWardrobePromptCore(self, player);
    }
}
