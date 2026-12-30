

using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViWaypoint
{
    public static bool _viWaypointDone;
    public static bool _vwpCfgRead;
    public static int _vwpCfgAt;
    public static float _vwpRadius;
    public static int _vwpAt;
    public static bool _vwpHas;
    public static bool _vwpArmed;
    public static Vector3 _vwpPos;

    public static void ViCore__UpdateInstallCheck(H h) { }
    public static void GTA6Hud__UpdateInstallCheck(H h)
    {
        ViCore__UpdateInstallCheck(h);
        try { VwpTick(h); } catch { }
    }

    static void VwpTick(H h)
    {
        int now = H.VtTick();
        if (!_vwpCfgRead || now - _vwpCfgAt >= 2000 || now - _vwpCfgAt < 0)
        {
            _vwpCfgRead = true;
            _vwpCfgAt = now;
            _vwpRadius = 15f;
            try { _vwpRadius = h.Settings.GetValue("Map", "WaypointClearRadius", 15f); } catch { }
            if (_vwpRadius < 0f) _vwpRadius = 0f;
            if (_vwpRadius > 200f) _vwpRadius = 200f;
        }
        if (_vwpRadius <= 0f) return;
        if (now - _vwpAt < 250 && now - _vwpAt >= 0) return;
        _vwpAt = now;
        if (!Function.Call<bool>(Hash.IS_WAYPOINT_ACTIVE))
        {
            _vwpHas = false;
            return;
        }
        Ped p = Game.Player.Character;
        if (p == null || !p.Exists() || p.IsDead) return;
        Vector3 wp = World.WaypointPosition;
        if (!_vwpHas || VwpFlat(wp, _vwpPos) > 1f)
        {
            _vwpHas = true;
            _vwpPos = wp;
            _vwpArmed = false;
        }
        float d = VwpFlat(p.Position, wp);
        if (!_vwpArmed)
        {
            if (d > _vwpRadius + 10f) _vwpArmed = true;
            return;
        }
        if (d <= _vwpRadius)
        {
            Function.Call(Hash.SET_WAYPOINT_OFF);
            _vwpHas = false;
        }
    }

    static float VwpFlat(Vector3 a, Vector3 b)
    {
        float x = a.X - b.X, y = a.Y - b.Y;
        return (float)Math.Sqrt(x * x + y * y);
    }
}
