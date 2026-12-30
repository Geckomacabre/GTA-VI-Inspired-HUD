

using GTA;
using H = GTA6Hud.GTA6Hud;

public static class ViCamPause
{
    static bool _viCamPauseDone;

    // UpdatePauseMenuCoreCore as it was (UpdatePauseMenuCore calls it; true = the VI pause menu is up, opening or closing)
    public static bool ViCore__UpdatePauseMenuCoreCore(H self, Ped player) { return false; }

    public static bool GTA6Hud__UpdatePauseMenuCoreCore(H self, Ped player)
    {
        bool up = ViCore__UpdatePauseMenuCoreCore(self, player);
        if (up)
        {
            try { ViCamPausePin(self, player); }
            catch { }
        }
        return up;
    }

    static void ViCamPausePin(H hud, Ped player)
    {
        _viCamPauseDone = true;
        if (!GTA6Hud.Ref.CameraEnabled) return;
        bool on = true;
        try { on = hud.Settings.GetValue("Camera", "PinWhilePaused", true); }
        catch { }
        if (on) hud.UpdateViCamera(player);
    }
}
