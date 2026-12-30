

using GTA;
using H = GTA6Hud.GTA6Hud;

public static class ViPauseHold
{
    public static bool _viPauseHoldDone;      // the patcher's marker
    public static int ViPauseHoldUntil;       // set by ViExtras / ViCustoms (HudBridge.HoldPause)

    public static bool ViCore__ViTakeoverAllowed(H hud, Ped player) { return false; }

    public static bool GTA6Hud__ViTakeoverAllowed(H hud, Ped player)
    {
        int until = ViPauseHoldUntil;
        int now = Game.GameTime;
        if (until != 0 && now < until && until - now < 3000) return false;
        return ViCore__ViTakeoverAllowed(hud, player);
    }
}
