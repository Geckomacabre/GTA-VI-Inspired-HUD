

using System;
using GTA;
using H = GTA6Hud.GTA6Hud;

public static class ViSearchTip
{
    public static bool _viSearchTipDone;
    public static int _vstCfgAt;
    public static bool _vstCfgRead;
    public static bool _vstBox;

    static void VstCfg(H hud)
    {
        int now = Environment.TickCount;
        if (_vstCfgRead && now - _vstCfgAt < 2000 && now - _vstCfgAt >= 0) return;
        _vstCfgRead = true;
        _vstCfgAt = now;
        _vstBox = false;
        try
        {
            string v = hud.Settings.GetValue("Police", "SearchTip", "Feed");
            _vstBox = v != null && v.Trim().Equals("Box", StringComparison.OrdinalIgnoreCase);
        }
        catch { }
    }

    public static void ViCore__DrawPoliceSearchTipCore(H hud) { }

    public static void GTA6Hud__DrawPoliceSearchTipCore(H hud)
    {
        VstCfg(hud);
        if (_vstBox) { ViCore__DrawPoliceSearchTipCore(hud); return; }
        Wanted wanted = Game.Player.Wanted;
        GTA6Hud.PoliceMemory police = hud._police;
        bool on = wanted.WantedLevel > 0 && GTA6Hud.WantedSafe.LostSight(wanted) && police != null && police.HasAnything;
        if (on && !hud._searchTipActive)
        {
            try { H.Notify(VstText(police)); } catch { }
        }
        hud._searchTipActive = on;
        hud._searchTipTime = 0f;   // the box's 7 s: never started here
    }

    static string VstText(GTA6Hud.PoliceMemory police)
    {
        // no generics here: the step's copier can't import generic BCL members
        string[] known = new string[3];
        int n = 0;
        if (police.KnowsFace) known[n++] = "face";
        if (police.KnownOutfit >= 0) known[n++] = "outfit";
        if (police.KnownPlate != null) known[n++] = "car";
        string what = n == 0 ? "description" : known[0];
        for (int i = 1; i < n; i++) what += (i == n - 1 ? " and " : ", ") + known[i];
        return "The cops are searching for you. They know your " + what + ".";
    }
}
