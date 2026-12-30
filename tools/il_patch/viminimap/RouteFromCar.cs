// Stub of ViMinimap's MiniMap class: only what the route's start needs, with the real DLL's names and signatures.
// The patcher adds SmoothFromCar and StartAtCar to the real ViMinimap.dll and has FlushLine call SmoothFromCar where it
// called SmoothLine. Everything else about the route stays as it was: StepRoute reads GTA's GPS route every sweep, and
// the line is that route, smoothed and cut where the car is.
using System;
using GTA;
using GTA.Math;

public class MiniMap : Script
{
    // ---- existing in ViMinimap.dll ----
    private static float[] SmoothLine(float[] pts, float heavy, float light) => pts;

    // ---- NEW ----
    // GTA's route starts where the car was when GTA last worked it out, a little behind or beside the car, and runs
    // from there to the road ahead: the first ~10 m of each read point somewhere else (a hook back behind the car, an S
    // off to the side). The minimap drew that, so the line swung about next to the car. For the line that starts at the
    // car, the line now goes from the car straight to the first point of GTA's route at least 10 m away and ahead of
    // it, and follows GTA's route from there. Where the route doesn't get ahead of the car within 30 m (it turns back,
    // a U-turn), it's left as GTA gives it.
    private static float[] SmoothFromCar(float[] pts, float heavy, float light)
    {
        try
        {
            Ped p = Game.Player.Character;
            if (p != null && pts != null && pts.Length >= 6)
            {
                Entity e = p.IsInVehicle() ? (Entity)p.CurrentVehicle : p;
                Vector3 c = e.Position, f = e.ForwardVector;
                // the route is read over a few frames: the car may have moved on since its first point was read
                float dx = pts[0] - c.X, dy = pts[1] - c.Y, reach = 6f + e.Speed * 0.5f;
                if (dx * dx + dy * dy <= reach * reach) pts = StartAtCar(pts, f.X, f.Y);
            }
        }
        catch
        {
        }
        return SmoothLine(pts, heavy, light);
    }

    // p[0] is where GTA's route starts, at the car. Returns p[0], then p from its first point >= 10 m from p[0] and
    // ahead along (hx, hy), the car's forward direction; p itself when there's none within 30 m along the route.
    private static float[] StartAtCar(float[] p, float hx, float hy)
    {
        int n = p.Length / 2;
        float cx = p[0], cy = p[1], along = 0f;
        for (int i = 1; i < n; i++)
        {
            float sx = p[i * 2] - p[i * 2 - 2], sy = p[i * 2 + 1] - p[i * 2 - 1];
            along += (float)Math.Sqrt(sx * sx + sy * sy);
            if (along > 30f) return p;
            float ex = p[i * 2] - cx, ey = p[i * 2 + 1] - cy;
            if (ex * ex + ey * ey >= 100f && ex * hx + ey * hy > 0f)
            {
                if (i == 1) return p;   // already straight from the car
                float[] r = new float[(n - i + 1) * 2];
                r[0] = cx;
                r[1] = cy;
                Array.Copy(p, i * 2, r, 2, (n - i) * 2);
                return r;
            }
        }
        return p;
    }
}
