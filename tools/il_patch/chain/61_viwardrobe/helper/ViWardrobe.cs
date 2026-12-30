

using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViWardrobe
{
    public static bool _viWardrobeDone;
    public static int _vwFrame;
    public static string _vwWhy;
    public static string _vwName;
    public static string _vwLogged;
    public static float[] _vwSpots;
    public static int _vwSpotCount;

    static bool VwRunning(string name)
    {
        return Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, Game.GenerateHash(name)) > 0;
    }

    // remembers where a wardrobe was used (session only, up to 32 spots)
    static void VwLearn(Vector3 p)
    {
        if (_vwSpots == null) _vwSpots = new float[96];
        for (int i = 0; i < _vwSpotCount; i++)
        {
            float dx = _vwSpots[i * 3] - p.X, dy = _vwSpots[i * 3 + 1] - p.Y, dz = _vwSpots[i * 3 + 2] - p.Z;
            if (dx * dx + dy * dy + dz * dz < 2.25f) return;
        }
        int slot = _vwSpotCount < 32 ? _vwSpotCount++ : 31;
        _vwSpots[slot * 3] = p.X;
        _vwSpots[slot * 3 + 1] = p.Y;
        _vwSpots[slot * 3 + 2] = p.Z;
    }

    // the fallback: within 3 m of a known spot, or no spot known within 20 m (this wardrobe not used yet)
    static bool VwNear(Vector3 p)
    {
        bool known = false;
        for (int i = 0; i < _vwSpotCount; i++)
        {
            float dx = _vwSpots[i * 3] - p.X, dy = _vwSpots[i * 3 + 1] - p.Y, dz = _vwSpots[i * 3 + 2] - p.Z;
            float d2 = dx * dx + dy * dy + dz * dz;
            if (d2 < 9f) return true;
            if (d2 < 400f) known = true;
        }
        return !known;
    }

    static string VwFind(Ped player)
    {
        bool noControl = !Function.Call<bool>(Hash.IS_PLAYER_CONTROL_ON, Game.Player.Handle);
        bool scriptCam = Function.Call<int>(Hash.GET_RENDERING_CAM) != -1;
        string signal = noControl ? "player control off" : scriptCam ? "script camera" : null;
        Vector3 p = player != null && player.Exists() ? player.Position : Vector3.Zero;
        for (int w = 0; w < 2; w++)
        {
            string name = w == 0 ? "wardrobe_sp" : "wardrobe_mp";
            if (!VwRunning(name)) continue;
            if (signal != null)
            {
                if (player != null) VwLearn(p);
                _vwName = name;
                return signal;
            }
            if (VwNear(p))
            {
                _vwName = name;
                return _vwSpotCount > 0 ? "within 3 m of its spot" : "wardrobe thread running";
            }
        }
        if (signal == null) return null;
        for (int s = 0; s < 5; s++)
        {
            string name = s == 0 ? "clothes_shop_sp" : s == 1 ? "hairdo_shop_sp" : s == 2 ? "tattoo_shop" : s == 3 ? "gunclub_shop" : "carmod_shop";
            if (VwRunning(name))
            {
                _vwName = name;
                return signal;
            }
        }
        return null;
    }

    // the script name of the GTA menu in use, or null; worked out once a frame, logged once per opening
    internal static string ViGtaMenu(H hud, Ped player)
    {
        int frame = Game.FrameCount;
        if (frame == _vwFrame) return _vwWhy == null ? null : _vwName;
        _vwFrame = frame;
        _vwWhy = null;
        try { _vwWhy = VwFind(player); } catch { _vwWhy = null; }
        string name = _vwWhy == null ? null : _vwName;
        if (name != _vwLogged)
        {
            _vwLogged = name;
            if (name != null && hud != null) hud.PauseLog("pause held for GTA menu: " + name + " (" + _vwWhy + ")");
        }
        return name;
    }

    public static bool ViCore__ViTakeoverAllowedCore(H hud, Ped player) { return false; }
    public static bool GTA6Hud__ViTakeoverAllowedCore(H hud, Ped player)
    {
        if (!ViCore__ViTakeoverAllowedCore(hud, player)) return false;
        return ViGtaMenu(hud, player) == null;
    }

    public static bool ViCore__UpdatePauseMenuCore(H hud, Ped player) { return false; }
    public static bool GTA6Hud__UpdatePauseMenuCore(H hud, Ped player)
    {
        if (hud._pmState == 0 && ViGtaMenu(hud, player) != null)
        {
            hud._pmLastTick = Environment.TickCount;
            return false;
        }
        return ViCore__UpdatePauseMenuCore(hud, player);
    }
}
