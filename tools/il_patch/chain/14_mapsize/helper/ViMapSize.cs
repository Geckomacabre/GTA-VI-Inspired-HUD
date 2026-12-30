

using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViMapSize
{
    public static bool _viMapSizeDone;        // the patcher's marker

    public static float GTA6Hud__get_OverlayMapWidth(H hud)
    {
        return hud.MiniMapFlag("Gta6Size") ? 302f : 312f;
    }

    public static float GTA6Hud__get_OverlayMapTop(H hud)
    {
        float safe = hud.OverlaySafe();
        float inset = 1080f * (1f - safe) * 0.5f;
        float h = hud.MiniMapFlag("Gta6Size") ? 168.5f : 172.5f;
        return 1080f - inset - 12.75f - h;
    }
}
