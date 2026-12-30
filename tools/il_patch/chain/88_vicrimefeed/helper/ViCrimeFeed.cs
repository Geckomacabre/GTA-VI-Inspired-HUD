

using System;
using GTA;
using H = GTA6Hud.GTA6Hud;

public static class ViCrimeFeed
{
    public static bool _viCrimeFeedDone;

    static int _cfCfgAt;
    static bool _cfCfgRead;
    static int _cfMode;   // 0 Feed, 1 Text, 2 Off

    static void CfCfg(H hud)
    {
        int now = H.VtTick();
        if (_cfCfgRead && now - _cfCfgAt < 2000 && now - _cfCfgAt >= 0) return;
        _cfCfgRead = true;
        _cfCfgAt = now;
        _cfMode = 0;
        try
        {
            string v = hud.Settings.GetValue("Police", "CrimeReported", "Feed");
            if (v != null)
            {
                v = v.Trim();
                if (v.Equals("Text", StringComparison.OrdinalIgnoreCase)) _cfMode = 1;
                else if (v.Equals("Off", StringComparison.OrdinalIgnoreCase)) _cfMode = 2;
            }
        }
        catch { }
    }

    public static void ViCore__DrawCrimeReportedCore(H hud) { }
    public static void GTA6Hud__DrawCrimeReportedCore(H hud)
    {
        CfCfg(hud);
        if (_cfMode == 1)
        {
            ViCore__DrawCrimeReportedCore(hud);
            return;
        }
        int wanted = Game.Player.Wanted.WantedLevel;
        if (wanted > hud._lastReportedWanted && _cfMode == 0)
        {
            try { GTA6Hud.WavSfx.Play("crime reported.WAV"); } catch { }
            try { H.Notify("Crime reported."); } catch { }
        }
        hud._lastReportedWanted = wanted;
        hud._crimeReportedAt = 0;   // the old line's 4.5 s: never started here
    }
}
