

using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViStockHold
{
    public static bool _viStockHoldDone;
    public static bool _vstLoaded;
    public static bool _vstStock;
    public static int _vstScriptHash;
    public static int _vstShopkeep;
    public static int _vstScanAt;
    public static Ped _vstClerk;        // GTA's clerk near the player while its script runs, or null
    public static bool _vstAside;

    static void VstLoad(H hud)
    {
        if (_vstLoaded) return;
        _vstLoaded = true;
        _vstScriptHash = Game.GenerateHash("shoprobberies");
        _vstShopkeep = Game.GenerateHash("mp_m_shopkeep_01");
        try
        {
            ScriptSettings s = hud.Settings;
            _vstStock = s.GetValue("Robbery", "StockStoreHoldUp", true);
            s.SetValue("Robbery", "StockStoreHoldUp", _vstStock);
            H.ViSaveSettings(s);
        }
        catch
        {
            _vstStock = true;
        }
    }

    // GTA's store script is running and its clerk is near: re-read every 250 ms
    static Ped VstStockClerk(Ped player)
    {
        int now = Environment.TickCount;
        if (now - _vstScanAt >= 0 && now - _vstScanAt < 250)
        {
            if (_vstClerk == null || (_vstClerk.Exists() && !_vstClerk.IsDead)) return _vstClerk;
        }
        _vstScanAt = now;
        _vstClerk = null;
        if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, _vstScriptHash) <= 0) return null;
        Ped[] near = World.GetNearbyPeds(player.Position, 15f);
        for (int i = 0; i < near.Length; i++)
        {
            Ped p = near[i];
            if (p != null && p.Exists() && !p.IsDead && p.Model.Hash == _vstShopkeep)
            {
                _vstClerk = p;
                break;
            }
        }
        return _vstClerk;
    }

    static bool VstShopkeep(Ped p)
    {
        return p != null && p.Exists() && p.Model.Hash == _vstShopkeep;
    }

    // a hold-up of ours already on a shopkeeper: let him go once, so GTA's script has him
    static void VstStandAside(H hud)
    {
        try
        {
            if (VstShopkeep(hud._threatClerk)) hud.ReleaseThreatClerk();
        }
        catch { }
        try
        {
            if (hud._holdState != H.HoldUp.None && VstShopkeep(hud._holdClerk)) hud.StopHoldUp(false);
        }
        catch { }
        hud._threatAimSince = 0;
    }

    // GTA's own hold-up is on: count it for the HUD once per store per 15 min, as UpdateStoreHoldUpCore does
    static void VstExtras(H hud, Ped player, Ped clerk)
    {
        if (!hud.Armed(player)) return;
        if (Vector3.Distance(player.Position, clerk.Position) > 12f) return;
        bool held = Function.Call<bool>(Hash.IS_ENTITY_PLAYING_ANIM, clerk, "mp_am_hold_up", "handsup_base", 3)
            || Function.Call<bool>(Hash.IS_ENTITY_PLAYING_ANIM, clerk, "mp_am_hold_up", "holdup_victim_20s", 3);
        if (!held) return;
        long key = H.StoreKey(clerk.Position);
        int now = Game.GameTime;
        if (hud._storesHeld.TryGetValue(key, out int at) && now - at < 900000) return;
        hud._storesHeld[key] = now;
        hud.ChEvent("holdup", 1);
        hud.OnStoreHoldUp(clerk);
    }

    public static bool GTA6Hud__UpdateStoreHoldUp(H hud, Ped player)
    {
        if (H._viGpRobOff)
        {
            H.RobOff(hud);
            return false;
        }
        VstLoad(hud);
        if (_vstStock && player != null && player.Exists() && !player.IsDead)
        {
            Ped clerk = VstStockClerk(player);
            if (clerk != null)
            {
                if (!_vstAside)
                {
                    _vstAside = true;
                    VstStandAside(hud);
                }
                VstExtras(hud, player, clerk);
                return false;
            }
        }
        _vstAside = false;
        return hud.UpdateStoreHoldUpCore(player);
    }

    static bool VstAimingAtClerk()
    {
        if (!Function.Call<bool>(Hash.IS_PLAYER_FREE_AIMING, Game.Player)) return false;
        OutputArgument o = new OutputArgument();
        if (!Function.Call<bool>(Hash.GET_ENTITY_PLAYER_IS_FREE_AIMING_AT, Game.Player, o)) return false;
        Ped p = Entity.FromHandle(o.GetResult<int>()) as Ped;
        return p != null && p.Exists() && H.IsClerk(p);
    }

    public static void ViCore__UpdateGunpointReactions(H hud, Ped player) { }
    public static void GTA6Hud__UpdateGunpointReactions(H hud, Ped player)
    {
        if (VstAimingAtClerk()) return;
        ViCore__UpdateGunpointReactions(hud, player);
    }
}
