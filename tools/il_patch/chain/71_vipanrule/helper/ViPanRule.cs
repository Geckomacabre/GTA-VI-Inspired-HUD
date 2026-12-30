

using System;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViPanRule
{
    public static bool _viPanRuleDone;    // the patcher's marker
    public static float _vprMin;          // PanMinZoom as read (0 = not read yet)
    public static int _vprAt;             // Environment.TickCount of the read
    public static bool _vprRecentred;     // a recentre this frame (the 3D wrapper keeps the core's centre)

    public const float OpenZoom = 2.4f;   // OpenPauseMap's zoom

    // ---------------------------------------------------------------- the rule
    public static float VprMin(H hud)
    {
        int now = Environment.TickCount;
        if (_vprMin <= 0f || now - _vprAt > 3000 || now - _vprAt < 0)
        {
            _vprAt = now;
            float v = 0.703125f;
            try { v = hud.Settings.GetValue<float>("PauseMap", "PanMinZoom", 0.703125f); } catch (Exception) { }
            if (!(v > 0f) || v > 14f) v = 0.703125f;
            _vprMin = v;
        }
        // the photo map is taller than 1536 units: the same screen-filling point, scaled to its height
        float h = H.ViPicH(1536f);
        return h > 1f ? _vprMin * 1536f / h : _vprMin;
    }

    public static bool VprOk(H hud)
    {
        return Math.Max(hud._mapZoom, hud._mapZoomTarget) >= VprMin(hud) - 0.0001f;
    }

    // below PanMinZoom: back to the map's own centre
    public static void VprCentre(H hud, float dt)
    {
        float k = Math.Min(1f, dt * 12f);
        hud._mapCX += (H.ViPicW(1024f) * 0.5f - hud._mapCX) * k;
        hud._mapCY += (H.ViPicH(1536f) * 0.5f - hud._mapCY) * k;
    }

    public static void VprRecentre(H hud)
    {
        if (!VprOk(hud)) hud._mapZoomTarget = Math.Max(hud._mapZoomTarget, OpenZoom);
        _vprRecentred = true;
    }

    // ---------------------------------------------------------------- PauseMapInput (the pad snap to blips)
    public static void GTA6Hud__PauseMapInput(H hud, H.PmInput i, GTA6Hud.PauseLayout.Frame f)
    {
        float mapCX = hud._mapCX;
        float mapCY = hud._mapCY;
        int tickCount = Environment.TickCount;
        float num = Math.Min(0.05f, Math.Max(0.001f, (float)(tickCount - H._vmsTick) / 1000f));
        H._vmsTick = tickCount;
        _vprRecentred = false;
        hud.PauseMapInputCore(i, f);
        H.ViMsCfg(hud);
        if (!H._vmsOn || hud._pmPage != 0 || !H.UsingPad() || i.LB || i.RB || i.Back) return;
        if (!VprOk(hud) || _vprRecentred) return;      // no snap while the map stays put
        float value = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 30);
        float value2 = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 31);
        bool flag = Math.Abs(value) > 0.15f || Math.Abs(value2) > 0.15f || H.ViKeyDown(Keys.Left) || H.ViKeyDown(Keys.Right) || H.ViKeyDown(Keys.Up) || H.ViKeyDown(Keys.Down);
        float sx = GTA6Hud.Lay.CanvasWidth * 0.5f;
        float sy = 540f;
        float wx, wy; int sprite;
        if (H.ViMsFind(hud, sx, sy, out wx, out wy, out sprite) == 0) return;
        float num2 = H.WorldToMapX(wx);
        float num3 = H.WorldToMapY(wy);
        if (flag)
        {
            float num4 = hud._mapCX - mapCX;
            float num5 = hud._mapCY - mapCY;
            float num6 = 820f * num / hud._mapZoom * 1.5f;
            float num7 = (num2 - hud._mapCX) * hud._mapZoom;
            float num8 = (num3 - hud._mapCY) * hud._mapZoom;
            float num9 = H.ViMsReach(hud) * 0.6f;
            if (Math.Abs(num4) + Math.Abs(num5) <= num6 && num7 * num7 + num8 * num8 < num9 * num9)
            {
                hud._mapCX = mapCX + num4 * 0.5f;
                hud._mapCY = mapCY + num5 * 0.5f;
            }
        }
        else
        {
            float num10 = Math.Min(1f, num * 12f);
            hud._mapCX = Math.Max(0f, Math.Min(H.ViPicW(1024f), hud._mapCX + (num2 - hud._mapCX) * num10));
            hud._mapCY = Math.Max(0f, Math.Min(H.ViPicH(1536f), hud._mapCY + (num3 - hud._mapCY) * num10));
        }
    }

    // ---------------------------------------------------------------- PauseMapInputCore (step 40: the 3D view)
    public static void GTA6Hud__PauseMapInputCore(H hud, H.PmInput i, GTA6Hud.PauseLayout.Frame f)
    {
        if (!H.V3Active()) { hud.PauseMapInputCoreCore(i, f); return; }
        int tickCount = Environment.TickCount;
        float dt = Math.Min(0.05f, Math.Max(0.001f, (float)(tickCount - H._v3Tick) / 1000f));
        H._v3Tick = tickCount;
        bool pad = H.UsingPad();
        float sx = pad ? GTA6Hud.Lay.CanvasWidth * 0.5f : i.Mx;
        float sy = pad ? 540f : i.My;
        float amx, amy;
        H.V3Unproj(sx, sy, out amx, out amy);
        float ox = hud._mapCX, oy = hud._mapCY, oz = hud._mapZoom, ot = hud._mapZoomTarget;
        hud.PauseMapInputCoreCore(i, f);
        // the zoom again, as GTA6Hud's step but limited by ViMap3D (deeper over a room); the 2D code's 14 undone
        float zf = 1f;
        if (i.ScrollUp) zf *= 1.35f;
        if (i.ScrollDown) zf *= 20f / 27f;
        float zout = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 207);
        float zin = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 208);
        if (H.ViKeyDown(Keys.Prior)) zin = 1f;
        if (H.ViKeyDown(Keys.Next)) zout = 1f;
        if (zin > 0.1f || zout > 0.1f) zf *= (float)Math.Pow(2.2, (zin - zout) * dt);
        if (_vprRecentred) ot = Math.Max(ot, hud._mapZoomTarget);     // the recentre's zoom-in
        float nt = Math.Max(hud.MapMinZoom, Math.Min(H.V3Cap(amx, amy), ot * zf));
        hud._mapZoomTarget = nt;
        hud._mapZoom = oz + (nt - oz) * Math.Min(1f, dt * 14f);
        bool ok = VprOk(hud);
        float cx, cy;
        if (_vprRecentred) { cx = hud._mapCX; cy = hud._mapCY; }     // on the player as it is, not turned
        else if (ok)
        {
            // what the 2D code did, in its north-up screen terms: the pan part, turned along the 3D view
            float dx = hud._mapCX - ox, dy = hud._mapCY - oy;
            double h = H._v3Heading * Math.PI / 180.0;
            float spitch = (float)Math.Sin(H.V3Pitch(oz) * Math.PI / 180.0);
            dy /= Math.Max(0.4f, spitch);
            float px = (float)(dx * Math.Cos(h) - dy * Math.Sin(h)), py = (float)(dx * Math.Sin(h) + dy * Math.Cos(h));
            cx = ox + px; cy = oy + py;
            // the zoom about the cursor (the 2D code's own anchoring cancels out under the fixed 3D projection)
            float nz = hud._mapZoom;
            if (!pad && Math.Abs(nz - oz) > 1E-05f && amx > -2000f && amx < 3000f)
            {
                float k = oz / nz;
                cx = amx + (cx - amx) * k; cy = amy + (cy - amy) * k;
            }
        }
        else { cx = ox; cy = oy; }
        hud._mapCX = Math.Max(0f, Math.Min(1024f, cx));
        hud._mapCY = Math.Max(0f, Math.Min(1536f, cy));
        if (!ok && !_vprRecentred) VprCentre(hud, dt);
        // turn and tilt: the right-stick axes only on a pad (on PC they are the mouse)
        float turn = 0f, tilt = 0f;
        if (pad)
        {
            turn = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 220);
            tilt = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 221);
            if (Math.Abs(turn) < 0.15f) turn = 0f;
            if (Math.Abs(tilt) < 0.15f) tilt = 0f;
        }
        if (H.ViKeyDown(Keys.Q)) turn = -1f; else if (H.ViKeyDown(Keys.E)) turn = 1f;
        if (H.ViKeyDown(Keys.R)) tilt = -1f; else if (H.ViKeyDown(Keys.F)) tilt = 1f;
        H._v3Heading += turn * 110f * dt;
        if (H._v3Heading > 180f) H._v3Heading -= 360f; else if (H._v3Heading < -180f) H._v3Heading += 360f;
        H._v3Tilt = Math.Max(-40f, Math.Min(15f, H._v3Tilt + tilt * 50f * dt));
        if (H.ViKeyDown(Keys.C)) { H._v3Heading = 0f; H._v3Tilt = 0f; }
    }

    // ---------------------------------------------------------------- PauseMapInputCoreCore (step 42: V / M keys)
    public static void GTA6Hud__PauseMapInputCoreCore(H hud, H.PmInput i, GTA6Hud.PauseLayout.Frame f)
    {
        bool pad = H.UsingPad();
        bool v = H.ViKeyDown(Keys.V);
        bool m = H.ViKeyDown(Keys.M);
        bool vHit = v && !H._vfKeyV;
        bool mHit = m && !H._vfKeyM;
        H._vfKeyV = v;
        H._vfKeyM = m;
        if (pad)
        {
            vHit = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 210);
            mHit = i.Alt && hud._legendSel < 0;
            if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 209))
            {
                Vector3 position = Game.Player.Character.Position;
                hud._mapCX = H.WorldToMapX(position.X);
                hud._mapCY = H.WorldToMapY(position.Y);
                H._v3Heading = 0f;
                VprRecentre(hud);
                H.PmSound("NAV_UP_DOWN");
            }
        }
        if (i.Back) { hud.PauseMapInputCoreCoreCore(i, f); return; }
        if (vHit)
        {
            H._vf2D = !H._vf2D;
            if (H._vf2D) H._v3Heading = 0f;
            H.PmSound("NAV_UP_DOWN");
        }
        if (mHit)
        {
            H.VfMarker(hud, pad);
            i.Alt = false;
        }
        hud.PauseMapInputCoreCoreCore(i, f);
    }

    // ---------------------------------------------------------------- PauseMapInputCoreCoreCore (the 2D input)
    public static void GTA6Hud__PauseMapInputCoreCoreCore(H hud, H.PmInput i, GTA6Hud.PauseLayout.Frame f)
    {
        int tickCount = Environment.TickCount;
        float dt = Math.Min(0.05f, Math.Max(0.001f, (float)(tickCount - hud._mapTick) / 1000f));
        hud._mapTick = tickCount;
        bool pad = H.UsingPad();
        if (i.Back || (i.RightClick && !hud._mapDragging)) { hud.BackToHome(); return; }
        if (hud.LegendInput(i, f)) return;
        float wheel = 0f;
        if (i.ScrollUp) wheel += 1f;
        if (i.ScrollDown) wheel -= 1f;
        float zout = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 207);
        float zin = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 208);
        if (H.ViKeyDown(Keys.Prior)) zin = 1f;
        if (H.ViKeyDown(Keys.Next)) zout = 1f;
        if (wheel != 0f) hud._mapZoomTarget *= (wheel > 0f) ? 1.35f : (20f / 27f);
        if (zin > 0.1f || zout > 0.1f) hud._mapZoomTarget *= (float)Math.Pow(2.2, (zin - zout) * dt);
        hud._mapZoomTarget = Math.Max(hud.MapMinZoom, Math.Min(14f, hud._mapZoomTarget));
        bool ok = VprOk(hud);
        float sx = pad ? GTA6Hud.Lay.CanvasWidth * 0.5f : i.Mx;
        float sy = pad ? 540f : i.My;
        float ax = H.ViS2mx2(hud, sx, sy);
        float ay = H.ViS2my2(hud, sy);
        hud._mapZoom += (hud._mapZoomTarget - hud._mapZoom) * Math.Min(1f, dt * 14f);
        if (!pad && ok)
        {
            // the zoom about the cursor (only while the map may move; below PanMinZoom about the centre)
            hud._mapCX += ax - H.ViS2mx2(hud, sx, sy);
            hud._mapCY += ay - H.ViS2my2(hud, sy);
        }
        float lx = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 30);
        float ly = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 31);
        if (H.ViKeyDown(Keys.Left)) lx = -1f; else if (H.ViKeyDown(Keys.Right)) lx = 1f;
        if (H.ViKeyDown(Keys.Up)) ly = -1f; else if (H.ViKeyDown(Keys.Down)) ly = 1f;
        if (ok && (Math.Abs(lx) > 0.15f || Math.Abs(ly) > 0.15f))
        {
            float sp = 820f * dt / hud._mapZoom;
            hud._mapCX += lx * Math.Abs(lx) * sp;
            hud._mapCY += ly * Math.Abs(ly) * sp;
        }
        if (!pad)
        {
            if (i.Click)
            {
                hud._mapDragging = true;
                hud._mapDragMoved = false;
                hud._mapDragX = i.Mx;
                hud._mapDragY = i.My;
            }
            if (hud._mapDragging && i.MouseDown)
            {
                float ddx = i.Mx - hud._mapDragX;
                float ddy = i.My - hud._mapDragY;
                if (Math.Abs(ddx) + Math.Abs(ddy) > 3f || hud._mapDragMoved)
                {
                    // a drag (no waypoint on release); it moves the map only while zoomed in
                    hud._mapDragMoved = true;
                    if (ok)
                    {
                        hud._mapCX -= ddx / hud._mapZoom;
                        hud._mapCY -= ddy / hud._mapZoom;
                    }
                    hud._mapDragX = i.Mx;
                    hud._mapDragY = i.My;
                }
                Function.Call(Hash.SET_MOUSE_CURSOR_STYLE, (hud._mapDragMoved && ok) ? 4 : 3);
            }
            else
            {
                if (hud._mapDragging && !hud._mapDragMoved) hud.ToggleWaypoint(i.Mx, i.My);
                hud._mapDragging = false;
                Function.Call(Hash.SET_MOUSE_CURSOR_STYLE, 3);
            }
        }
        if (!ok) VprCentre(hud, dt);
        hud._mapCX = Math.Max(0f, Math.Min(H.ViPicW(1024f), hud._mapCX));
        hud._mapCY = Math.Max(0f, Math.Min(H.ViPicH(1536f), hud._mapCY));
        if (i.Accept) hud.ToggleWaypoint(pad ? GTA6Hud.Lay.CanvasWidth * 0.5f : i.Mx, pad ? 540f : i.My);
        if (i.Alt && hud._legendSel < 0 && Function.Call<bool>(Hash.IS_WAYPOINT_ACTIVE))
        {
            Function.Call(Hash.SET_WAYPOINT_OFF);
            H.PmSound("BACK");
        }
        if (hud.InteractionPressed(GTA.Control.FrontendY, Keys.C))
        {
            Vector3 position = Game.Player.Character.Position;
            hud._mapCX = H.WorldToMapX(position.X);
            hud._mapCY = H.WorldToMapY(position.Y);
            VprRecentre(hud);
            H.PmSound("NAV_UP_DOWN");
        }
    }
}
