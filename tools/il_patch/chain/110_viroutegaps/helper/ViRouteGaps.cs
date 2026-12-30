

using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViRouteGaps
{
    public static bool _viRouteGapsDone;

    static int _vrgCfgAt;
    static bool _vrgCfgRead;
    static bool _vrgOn;
    static float[] _vrgOut;
    static float[] _vrgSrc;
    static int _vrgTryAt;
    static bool _vrgRetry;
    static float[] _vrgTx;
    static float[] _vrgTy;
    static float[] _vrgBuf;
    static int _vrgN;

    static bool VrgOn(H hud)
    {
        int now = H.VtTick();
        if (_vrgCfgRead && now - _vrgCfgAt < 2000 && now - _vrgCfgAt >= 0) return _vrgOn;
        _vrgCfgRead = true;
        _vrgCfgAt = now;
        _vrgOn = true;
        try { _vrgOn = hud.Settings.GetValue("Races", "FillRouteGaps", true); }
        catch { }
        return _vrgOn;
    }

    public static void ViCore__PublishRaceRoute(H hud) { }
    public static void GTA6Hud__PublishRaceRoute(H hud)
    {
        ViCore__PublishRaceRoute(hud);
        if (!VrgOn(hud)) return;
        try
        {
            var field = H._bridgeRaceRoute;
            if (field == null) return;
            float[] src = field.GetValue(null) as float[];
            if (src == null || src == _vrgOut || src.Length < 4) return;
            int now = H.VtTick();
            if (src == _vrgSrc)
            {
                // the same route again (a circuit republishes RaceTracks.Routes itself at every checkpoint): its fill
                if (_vrgOut != null) { field.SetValue(null, _vrgOut); return; }
                if (!(_vrgRetry && (now - _vrgTryAt >= 2000 || now - _vrgTryAt < 0))) return;
            }
            _vrgSrc = src;
            _vrgTryAt = now;
            _vrgOut = null;
            bool missed;
            float[] filled = VrgFill(hud, src, out missed);
            _vrgRetry = filled == null && missed;
            if (filled == null) return;
            _vrgOut = filled;
            field.SetValue(null, filled);
        }
        catch { }
    }

    static void VrgPut(float x, float y)
    {
        if (_vrgBuf == null || _vrgN + 2 > _vrgBuf.Length)
        {
            float[] b = new float[Math.Max(256, (_vrgBuf == null ? 0 : _vrgBuf.Length) * 2)];
            if (_vrgBuf != null) Array.Copy(_vrgBuf, b, _vrgN);
            _vrgBuf = b;
        }
        _vrgBuf[_vrgN++] = x;
        _vrgBuf[_vrgN++] = y;
    }

    // null when nothing was filled (the published route stays as it is)
    // missed: a long segment that could have been filled wasn't
    static float[] VrgFill(H hud, float[] src, out bool missed)
    {
        missed = false;
        int n = src.Length / 2;
        float z0 = 0f;
        try { if (hud._race != null) z0 = GTA6Hud.RaceTracks.Starts[hud._race.Track].Z; } catch { }
        _vrgN = 0;
        bool any = false;
        if (_vrgTx == null) { _vrgTx = new float[16]; _vrgTy = new float[16]; }
        float[] tx = _vrgTx, ty = _vrgTy;
        VrgPut(src[0], src[1]);
        for (int i = 0; i + 1 < n; i++)
        {
            float ax = src[i * 2], ay = src[i * 2 + 1], bx = src[i * 2 + 2], by = src[i * 2 + 3];
            float dx = bx - ax, dy = by - ay;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len > 40f && len < 400f)
            {
                float ux = dx / len, uy = dy / len;
                int samples = (int)(len / 20f);
                if (samples > 16) samples = 16;
                int kept = 0;
                bool ok = samples > 0;
                float lastT = 0f, lastX = ax, lastY = ay;
                for (int s = 1; s <= samples && ok; s++)
                {
                    float t = len * s / (samples + 1);
                    float px = ax + ux * t, py = ay + uy * t;
                    float pz = H.GroundZ(px, py, z0);
                    Vector3 node;
                    using (OutputArgument o = new OutputArgument())
                    {
                        if (!Function.Call<bool>(Hash.GET_CLOSEST_VEHICLE_NODE, px, py, pz, o, 1, 3f, 0f)) { ok = false; break; }
                        node = o.GetResult<Vector3>();
                    }
                    float rx = node.X - ax, ry = node.Y - ay;
                    float along = rx * ux + ry * uy;
                    float off = Math.Abs(rx * uy - ry * ux);
                    if (off > 25f || along <= 0f || along >= len) { ok = false; break; }
                    float gx = node.X - lastX, gy = node.Y - lastY;
                    float gap = (float)Math.Sqrt(gx * gx + gy * gy);
                    if (gap < 3f) continue;                    // the same node again
                    if (along <= lastT || gap > 30f) { ok = false; break; }
                    tx[kept] = node.X; ty[kept] = node.Y; kept++;
                    lastT = along; lastX = node.X; lastY = node.Y;
                }
                if (ok && kept > 0)
                {
                    float ex = bx - lastX, ey = by - lastY;
                    if ((float)Math.Sqrt(ex * ex + ey * ey) > 30f) ok = false;
                }
                if (ok && kept > 0)
                {
                    for (int k = 0; k < kept; k++) VrgPut(tx[k], ty[k]);
                    any = true;
                }
                else missed = true;
            }
            VrgPut(bx, by);
        }
        if (!any) return null;
        float[] res = new float[_vrgN];
        Array.Copy(_vrgBuf, res, _vrgN);
        return res;
    }
}
