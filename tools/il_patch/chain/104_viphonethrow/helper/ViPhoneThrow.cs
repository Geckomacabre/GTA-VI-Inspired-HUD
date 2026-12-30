

using System;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViPhoneThrow
{
    public static bool _viPhoneThrowDone;

    static int _ptCfgAt;
    static bool _ptCfgRead;
    static bool _ptOn;

    static bool PtOn(H hud)
    {
        int now = H.VtTick();
        if (_ptCfgRead && now - _ptCfgAt < 2000 && now - _ptCfgAt >= 0) return _ptOn;
        _ptCfgRead = true;
        _ptCfgAt = now;
        _ptOn = true;
        try { _ptOn = hud.Settings.GetValue("Interactions", "NoThrowWithPhone", true); }
        catch { }
        return _ptOn;
    }

    public static bool ViCore__UpdateMeleeThrowInput(H hud, Ped player) { return false; }
    public static bool GTA6Hud__UpdateMeleeThrowInput(H hud, Ped player)
    {
        if (!hud._throwPending && player != null && PtOn(hud)
            && Function.Call<bool>(Hash.IS_PED_RUNNING_MOBILE_PHONE_TASK, player))
            return false;
        return ViCore__UpdateMeleeThrowInput(hud, player);
    }
}
