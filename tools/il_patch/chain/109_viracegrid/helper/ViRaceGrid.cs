

using System;
using GTA.Math;
using H = GTA6Hud.GTA6Hud;

public static class ViRaceGrid
{
    public static bool _viRaceGridDone;

    static int _vgsCfgAt;
    static bool _vgsCfgRead;
    static bool _vgsOn;

    static bool VgsOn(H hud)
    {
        int now = H.VtTick();
        if (_vgsCfgRead && now - _vgsCfgAt < 2000 && now - _vgsCfgAt >= 0) return _vgsOn;
        _vgsCfgRead = true;
        _vgsCfgAt = now;
        _vgsOn = true;
        try { _vgsOn = hud.Settings.GetValue("Races", "GridOnStraight", true); }
        catch { }
        return _vgsOn;
    }

    public static void ViCore__GridSlot(H hud, int track, int k, out Vector3 pos, out float heading) { pos = Vector3.Zero; heading = 0f; }
    public static void GTA6Hud__GridSlot(H hud, int track, int k, out Vector3 pos, out float heading)
    {
        float[] r = (track >= 0 && track < GTA6Hud.RaceTracks.Routes.Length) ? GTA6Hud.RaceTracks.Routes[track] : null;
        if (hud._race == null || hud._race.Circuit || r == null || r.Length < 6 || !VgsOn(hud))
        {
            ViCore__GridSlot(hud, track, k, out pos, out heading);
            return;
        }
        int n = r.Length / 2;
        // the first segment's direction
        float dx = 0f, dy = 0f;
        int i0 = 0;
        for (; i0 + 1 < n; i0++)
        {
            dx = r[i0 * 2 + 2] - r[i0 * 2];
            dy = r[i0 * 2 + 3] - r[i0 * 2 + 1];
            if (dx * dx + dy * dy > 0.0001f) break;
        }
        float len0 = (float)Math.Sqrt(dx * dx + dy * dy);
        if (i0 + 1 >= n || len0 < 0.01f)
        {
            ViCore__GridSlot(hud, track, k, out pos, out heading);
            return;
        }
        dx /= len0; dy /= len0;
        // how far the route runs straight: up to the first vertex where it turns more than 25 degrees off the start
        float straight = 0f;
        for (int i = i0; i + 1 < n; i++)
        {
            float sx = r[i * 2 + 2] - r[i * 2], sy = r[i * 2 + 3] - r[i * 2 + 1];
            float sl = (float)Math.Sqrt(sx * sx + sy * sy);
            if (sl < 0.01f) continue;
            if ((sx * dx + sy * dy) / sl < 0.906f) break;
            straight += sl;
        }
        float front = Math.Min(30f, straight - 4f);
        float dist = front - (k / 2) * 8f;
        float z = GTA6Hud.RaceTracks.Starts[track].Z;
        Vector3 at, dir;
        if (dist >= 0f)
        {
            H.RouteAt(track, dist, out at, out dir);
        }
        else
        {
            dir = new Vector3(dx, dy, 0f);
            at = new Vector3(r[i0 * 2] + dx * dist, r[i0 * 2 + 1] + dy * dist, z);
            at.Z = H.GroundZ(at.X, at.Y, z);
        }
        Vector3 side = new Vector3(dir.Y, -dir.X, 0f);
        pos = at + side * ((k % 2 == 0) ? -2f : 2f);
        pos.Z = H.GroundZ(pos.X, pos.Y, at.Z) + 0.6f;
        heading = (float)(Math.Atan2(-dir.X, dir.Y) * 180.0 / Math.PI);
    }
}
