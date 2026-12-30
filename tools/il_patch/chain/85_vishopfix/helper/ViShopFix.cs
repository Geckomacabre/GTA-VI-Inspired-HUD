

using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViShopFix
{
    public static bool _viShopFixDone;
    public static bool _vsCfgRead;
    public static int _vsCfgAt;
    public static bool _vsCam;
    public static bool _vsSteady;
    public static float _vsDist;

    static void VsCfg(H h)
    {
        int now = H.VtTick();
        if (_vsCfgRead && now - _vsCfgAt < 2000 && now - _vsCfgAt >= 0) return;
        _vsCfgRead = true;
        _vsCfgAt = now;
        _vsCam = true;
        _vsSteady = true;
        try
        {
            _vsCam = h.Settings.GetValue("Consumables", "ShopCameraClear", true);
            _vsSteady = h.Settings.GetValue("Consumables", "ShelfPromptSteady", true);
        }
        catch { }
    }

    // ---------------------------------------------------------------- shelf focus with hysteresis
    public static int ViCore__FindShelfSpot(H h, Ped player) => -1;
    public static int GTA6Hud__FindShelfSpot(H h, Ped player)
    {
        VsCfg(h);
        int best = ViCore__FindShelfSpot(h, player);
        if (!_vsSteady) return best;
        int cur = h._shelfTarget;
        if (cur < 0 || cur == best || cur >= H.ShelfSpots.Length) return best;
        float keep = VsScore(player, cur, 0.80f);
        if (keep < -100f) return best;
        if (best < 0) return cur;
        float other = VsScore(player, best, 0.82f);
        return other > keep + 0.03f ? best : cur;
    }

    // FindShelfSpot's score for one spot (dot to the camera's direction minus 0.05 per metre), or -1000 when out
    static float VsScore(Ped player, int i, float cone)
    {
        H.ShelfSpot s = H.ShelfSpots[i];
        Vector3 v = s.Position - player.Position;
        if (Math.Abs(v.X) > 4f || Math.Abs(v.Y) > 4f || Math.Abs(v.Z) > 2.5f) return -1000f;
        float flat = (float)Math.Sqrt(v.X * v.X + v.Y * v.Y);
        if (flat > s.Radius + 1.1f) return -1000f;
        Vector3 c = s.Position - GameplayCamera.Position;
        float len = c.Length();
        if (len < 0.05f) return -1000f;
        float dot = Vector3.Dot(c / len, GameplayCamera.Direction);
        if (dot < cone) return -1000f;
        return dot - flat * 0.05f;
    }

    // DrawFocusedWorldMarkerCore's EchoMark: none for the shelf BUY prompts
    public static void VsEcho(H h, string key, float x, float y, Action redraw)
    {
        if (_vsSteady && key != null && key.StartsWith("wm:BUY ", StringComparison.Ordinal)) return;
        h.EchoMark(key, x, y, redraw);
    }

    // ---------------------------------------------------------------- the shopkeeper menu's camera, not in a wall
    public static void ViCore__UpdateShopCamera(H h) { }
    public static void GTA6Hud__UpdateShopCamera(H h)
    {
        VsCfg(h);
        if (!_vsCam)
        {
            ViCore__UpdateShopCamera(h);
            return;
        }
        Ped clerk = h._clerk;
        if (clerk == null || !clerk.Exists())
        {
            h.CloseShopCamera();
            return;
        }
        h.CloseFocusCamera();
        Vector3 head = Function.Call<Vector3>(Hash.GET_PED_BONE_COORDS, clerk, 31086, 0f, 0f, 0f);
        if (h._shopCamera == null)
        {
            if (World.RenderingCamera != null) return;
            h._shopCameraStart = GameplayCamera.Position;
            h._shopCameraBlend = 0f;
            VsPick(h, clerk, head);
            h._shopCamera = World.CreateCamera(h._shopCameraStart, GameplayCamera.Rotation, GameplayCamera.FieldOfView);
            if (h._shopCamera == null) return;
            Function.Call(Hash.SET_CAM_NEAR_CLIP, h._shopCamera, 0.05f);
            World.RenderingCamera = h._shopCamera;
        }
        h._shopCameraBlend = Math.Min(1f, h._shopCameraBlend + Math.Min(Game.LastFrameTime, 0.1f) / 0.65f);
        float t = h._shopCameraBlend * h._shopCameraBlend * (3f - 2f * h._shopCameraBlend);
        Vector3 back = -h._shopCameraDir;
        Vector3 side = new Vector3(back.Y, -back.X, 0f);
        Vector3 at = head + h._shopCameraDir * _vsDist + new Vector3(0f, 0f, 0.03f);
        h._shopCamera.Position = h._shopCameraStart + (at - h._shopCameraStart) * t;
        h._shopCamera.PointAt(head - side * 0.17f - new Vector3(0f, 0f, 0.02f));
        h._shopCamera.FieldOfView = GameplayCamera.FieldOfView + (38f - GameplayCamera.FieldOfView) * t;
    }

    // the direction and distance from the clerk's head: the first clear one of player, gameplay camera, clerk's front
    static void VsPick(H h, Ped clerk, Vector3 head)
    {
        Vector3 toPlayer = Game.Player.Character.Position - clerk.Position;
        Vector3 toCam = GameplayCamera.Position - clerk.Position;
        Vector3 front = clerk.ForwardVector;
        toPlayer.Z = 0f;
        toCam.Z = 0f;
        front.Z = 0f;
        Vector3 bestDir = Vector3.Zero;
        float bestDist = -1f;
        for (int k = 0; k < 3; k++)
        {
            Vector3 d = k == 0 ? toPlayer : (k == 1 ? toCam : front);
            if (d.LengthSquared() < 0.01f) continue;
            d.Normalize();
            float clear = VsClear(clerk, head, d);
            if (clear >= 0.82f)
            {
                bestDir = d;
                bestDist = 0.82f;
                break;
            }
            if (clear > bestDist)
            {
                bestDir = d;
                bestDist = clear;
            }
        }
        if (bestDist < 0f)
        {
            bestDir = front.LengthSquared() > 0.01f ? Vector3.Normalize(front) : new Vector3(0f, 1f, 0f);
            bestDist = 0.82f;
        }
        h._shopCameraDir = bestDir;
        _vsDist = Math.Max(0.35f, Math.Min(0.82f, bestDist));
    }

    // how far the camera can go from the head along d (up to 0.82 m), 0.15 m short of the map or a prop
    static float VsClear(Ped clerk, Vector3 head, Vector3 d)
    {
        Vector3 to = head + d * 1.0f + new Vector3(0f, 0f, 0.03f);
        RaycastResult r = World.Raycast(head, to, IntersectFlags.Map | IntersectFlags.Objects, clerk);
        if (!r.DidHit) return 0.82f;
        float hit = Vector3.Distance(head, r.HitPosition) - 0.15f;
        return Math.Min(0.82f, hit);
    }
}
