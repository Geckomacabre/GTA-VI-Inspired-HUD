

using System;
using System.Diagnostics;
using System.IO;
using GTA;
using H = GTA6Hud.GTA6Hud;
using R = GTA6Hud.Ref;

public static class ViLspdfr
{
    public static bool _viLspdfrDone;
    public static int _vlState;      // 0 not looked yet, 1 LSPDFR found (smart police off), 2 on

    public static bool VlBrainOn()
    {
        if (!R.PoliceBrainEnabled) return false;
        if (_vlState == 0)
        {
            H hud = H._vwHud;
            if (hud == null) return false;   // the settings aren't at hand yet (the first frame): look next frame
            VlLook(hud);
        }
        return _vlState != 1;
    }

    static void VlLook(H hud)
    {
        _vlState = 2;
        try
        {
            string game = null;
            try { game = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName); } catch { }
            if (string.IsNullOrEmpty(game)) game = Directory.GetCurrentDirectory();
            string dll = Path.Combine(game, "plugins", "LSPD First Response.dll");
            string dir = Path.Combine(game, "plugins", "lspdfr");
            bool hasDll = File.Exists(dll), hasDir = Directory.Exists(dir);
            if (!hasDll && !hasDir) return;
            string rph = "unknown";
            try
            {
                rph = "no";
                ProcessModuleCollection mods = Process.GetCurrentProcess().Modules;
                for (int i = 0; i < mods.Count; i++)
                {
                    string n = mods[i].ModuleName;
                    if (n != null && n.IndexOf("RagePluginHook", StringComparison.OrdinalIgnoreCase) >= 0) { rph = "yes"; break; }
                }
            }
            catch { rph = "unknown"; }
            bool keep = false;
            try { keep = hud.Settings.GetValue("Police", "SmartAiWithLspdfr", false); } catch { }
            string found = hasDll ? "plugins\\LSPD First Response.dll" : "plugins\\lspdfr";
            if (keep)
            {
                hud.WorldLog("LSPDFR found (" + found + ", RagePluginHook loaded: " + rph + "): smart police kept on ([Police] SmartAiWithLspdfr = True)");
                return;
            }
            _vlState = 1;
            hud.WorldLog("LSPDFR found (" + found + ", RagePluginHook loaded: " + rph + "): smart police off for this session ([Police] SmartAiWithLspdfr = True keeps them on)");
        }
        catch { }
    }
}
