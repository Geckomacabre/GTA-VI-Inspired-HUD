

using System;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViHelpBars
{
    static bool _viHelpBarsDone;   // the patcher's marker

    public static void GTA6Hud__DrawTopLeftBars(H hud, Ped player)
    {
        _viHelpBarsDone = true;
        if (Function.Call<bool>(Hash.IS_HELP_MESSAGE_BEING_DISPLAYED)) return;
        ViCore__DrawTopLeftBars(hud, player);
    }

    public static void ViCore__DrawTopLeftBars(H hud, Ped player) { }
}
