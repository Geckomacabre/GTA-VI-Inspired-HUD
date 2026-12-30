

using System;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViGuns
{
    static bool _viGunsDone;
    static bool _vgPaid;      // paid for something in the store since the last save request
    static bool _vgLeft;      // ... and the store has closed since: a save is wanted
    static int _vgLeftAt;

    // GsPay as it was; a payment made in the open store is noted
    public static bool ViCore__GsPay(H self, int price) { return false; }

    public static bool GTA6Hud__GsPay(H self, int price)
    {
        bool paid = ViCore__GsPay(self, price);
        try
        {
            _viGunsDone = true;
            if (paid && price > 0 && self._gsPhase != 0)
            {
                _vgPaid = true;
                _vgLeft = false;
            }
        }
        catch { }
        return paid;
    }

    // UpdateGunStore as it was, then the save request once the store is shut
    public static bool ViCore__UpdateGunStore(H self, Ped player) { return false; }

    public static bool GTA6Hud__UpdateGunStore(H self, Ped player)
    {
        bool busy = ViCore__UpdateGunStore(self, player);
        try { VgTick(self, player); }
        catch { VgDone(null); }
        return busy;
    }

    static void VgTick(H hud, Ped player)
    {
        if (!_vgPaid) return;
        if (hud._gsPhase != 0) { _vgLeft = false; return; }   // still in the store
        int now = H.VtTick();
        if (!_vgLeft)
        {
            _vgLeft = true;
            _vgLeftAt = now;
            return;
        }
        int age = now - _vgLeftAt;
        if (age < 0 || age > 30000)
        {
            VgDone("[GunStore] no autosave: no safe moment within 30 s of leaving the store");
            return;
        }
        bool on = true;
        try { on = hud.Settings.GetValue("Wheel", "GunStoreAutosave", true); }
        catch { }
        if (!on)
        {
            VgDone(null);
            return;
        }
        if (player == null || !player.Exists() || player.IsDead || Function.Call<bool>(Hash.IS_PLAYER_BEING_ARRESTED, Game.Player, true))
        {
            VgDone("[GunStore] no autosave: dead or arrested after leaving the store");
            return;
        }
        if (Game.IsMissionActive)
        {
            VgDone("[GunStore] no autosave: a mission is on");
            return;
        }
        if (age < 750) return;   // the store's fade in
        if (Game.Player.Wanted.WantedLevel > 0 || Game.IsPaused) return;
        if (!Function.Call<bool>(Hash.IS_SCREEN_FADED_IN) || Function.Call<bool>(Hash.GET_IS_LOADING_SCREEN_ACTIVE)
            || Function.Call<bool>(Hash.IS_PLAYER_SWITCH_IN_PROGRESS)
            || Function.Call<bool>(Hash.IS_CUTSCENE_PLAYING) || Function.Call<bool>(Hash.IS_AUTO_SAVE_IN_PROGRESS)) return;
        Function.Call(Hash.DO_AUTO_SAVE);
        VgDone("[GunStore] autosave asked for: paid in the gun store");
    }

    static void VgDone(string why)
    {
        _vgPaid = false;
        _vgLeft = false;
        if (why != null) H.ViLog(why);
    }
}
