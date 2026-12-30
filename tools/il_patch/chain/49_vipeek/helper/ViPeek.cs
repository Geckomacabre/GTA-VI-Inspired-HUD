

using System;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;
using HN = GTA6Hud;

public static class ViPeek
{
    static bool _viPeekDone;   // the patcher's marker

    static int _viPkVeh;
    static int _viPkAt;
    static HN.VehStats _viPkStats;
    static string _viPkMake;
    static string _viPkName;

    static void ViCore__UpdateTurnNavigation(H hud, Ped player) { }

    public static void GTA6Hud__UpdateTurnNavigation(H hud, Ped player)
    {
        ViCore__UpdateTurnNavigation(hud, player);
        try { ViPkTick(hud, player); }
        catch { }
    }

    static void ViPkTick(H hud, Ped player)
    {
        if (H._viCaShot != 0 && hud._pmState == 0)
        {
            Function.Call(Hash.UNREGISTER_PEDHEADSHOT, H._viCaShot);
            H._viCaShot = 0;
        }
        int now = Game.GameTime;
        bool ui = hud._wheelOpen || hud._settingsOpen || hud._trunkOpen;
        if (!ui && Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 20))
        {
            int until = now + 2500;
            if (H.ViHudPeekUntil < until || H.ViHudPeekUntil - now > 10000) H.ViHudPeekUntil = until;
        }
        if (ui || !H.ViPeekOn(now) || player == null || !player.IsInVehicle()) return;
        Vehicle v = player.CurrentVehicle;
        if (v == null || !v.Exists() || hud._vehCardTop <= 0f) return;
        if (v.Handle != _viPkVeh || now - _viPkAt > 1000 || now < _viPkAt)
        {
            Model m = v.Model;
            _viPkVeh = v.Handle;
            _viPkAt = now;
            _viPkStats = H.WithParts(H.BaseStats(m), HN.PerfLevels.Of(v));
            _viPkMake = H.MakeName(m);
            _viPkName = H.ModelName(m);
        }
        hud.DrawStatPanel(hud._vehCardTop - 60f, _viPkMake, _viPkName, _viPkStats, null, 0, 0, false);
    }
}
