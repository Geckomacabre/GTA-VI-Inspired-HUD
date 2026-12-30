

using System;
using H = GTA6Hud.GTA6Hud;

public static class ViLegendOthers
{
    public static bool _viLegendOthersDone;

    static int _vloCfgAt;
    static bool _vloCfgRead;
    static bool _vloOn;

    static bool VloOn(H hud)
    {
        int now = H.VtTick();
        if (_vloCfgRead && now - _vloCfgAt < 2000 && now - _vloCfgAt >= 0) return _vloOn;
        _vloCfgRead = true;
        _vloCfgAt = now;
        _vloOn = true;
        try { _vloOn = hud.Settings.GetValue("PauseMap", "LegendOtherBlips", true); }
        catch { }
        return _vloOn;
    }

    public static void ViCore__BuildLegend(H hud) { }
    public static void GTA6Hud__BuildLegend(H hud)
    {
        int sel = hud._legendSel;
        bool onOthers = sel >= 0 && sel < hud._legend.Count && hud._legend[sel].Item1 == 1;
        ViCore__BuildLegend(hud);
        if (!VloOn(hud)) return;
        int n = 0;
        var blips = hud._mapBlips;
        for (int i = 0; i < blips.Count; i++)
            if (blips[i].Sprite == 1) n++;
        if (n > 0)
        {
            hud._legend.Add((1, "OTHER PLACES", n));
            if (onOthers) hud._legendSel = hud._legend.Count - 1;
        }
    }

    public static bool ViCore__PmIconCoreCore(H hud, string key, float cx, float cy, float size, System.Drawing.Color c, float rot) { return false; }
    public static bool GTA6Hud__PmIconCoreCore(H hud, string key, float cx, float cy, float size, System.Drawing.Color c, float rot)
    {
        if (key != null && key.Length == 3 && key == "B:1" && VloOn(hud))
            return ViCore__PmIconCoreCore(hud, "I:disc", cx, cy, size * 0.6f, c, rot);
        return ViCore__PmIconCoreCore(hud, key, cx, cy, size, c, rot);
    }
}
