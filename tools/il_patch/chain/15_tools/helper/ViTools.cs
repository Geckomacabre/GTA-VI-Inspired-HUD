

using System;
using GTA;
using H = GTA6Hud.GTA6Hud;

public static class ViTools
{
    public static bool _viToolsDone;          // the patcher's marker

    static bool _vtCfg, _vtAlways;
    static int _vtCfgAt;

    static bool ViToolsAlways(H hud)
    {
        int now = Environment.TickCount;
        if (_vtCfg && (uint)(now - _vtCfgAt) < 2000u) return _vtAlways;
        _vtCfg = true;
        _vtCfgAt = now;
        _vtAlways = true;
        try
        {
            _vtAlways = hud.Settings.GetValue("KeyCloner", "AlwaysOwned", true);
        }
        catch
        {
        }
        return _vtAlways;
    }

    public static void ViCore__LoadTools(H hud) { }

    public static void GTA6Hud__LoadTools(H hud)
    {
        ViCore__LoadTools(hud);
        if (ViToolsAlways(hud)) hud._keyCloner = true;
    }

    public static void ViCore__ViCfLockHint(H hud, Vehicle car, bool slimJimNeeded) { }

    public static void GTA6Hud__ViCfLockHint(H hud, Vehicle car, bool slimJimNeeded)
    {
        if (ViToolsAlways(hud))
        {
            hud._keyCloner = true;   // an older save without it, or one loaded mid-session: owned all the same
            return;                  // nothing to buy, so no tip
        }
        ViCore__ViCfLockHint(hud, car, slimJimNeeded);
    }
}
