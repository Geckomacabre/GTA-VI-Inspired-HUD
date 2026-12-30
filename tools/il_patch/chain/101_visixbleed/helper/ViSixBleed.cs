

using System;
using GTA;
using H = GTA6Hud.GTA6Hud;

public static class ViSixBleed
{
    public static bool _viSixBleedDone;

    static int _vsbCfgAt;
    static bool _vsbCfgRead;
    static bool _vsbOn;

    static bool VsbOn(H hud)
    {
        int now = H.VtTick();
        if (_vsbCfgRead && now - _vsbCfgAt < 2000 && now - _vsbCfgAt >= 0) return _vsbOn;
        _vsbCfgRead = true;
        _vsbCfgAt = now;
        _vsbOn = true;
        try { _vsbOn = hud.Settings.GetValue("Search", "NoBleedAtSixStars", true); }
        catch { }
        return _vsbOn;
    }

    public static void ViCore__UpdateSearchAreaCore(H hud, Ped player) { }
    public static void GTA6Hud__UpdateSearchAreaCore(H hud, Ped player)
    {
        if (hud._sixStar && VsbOn(hud)) hud._starBleed = 0f;   // one frame's time added after this can't reach 0.5 s
        ViCore__UpdateSearchAreaCore(hud, player);
    }
}
