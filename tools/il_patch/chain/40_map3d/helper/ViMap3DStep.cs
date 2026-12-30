// GTA6Hud chain step 40 (2026-12-02, on 914be519, step 39): the 3D pause map (C7 part 2, B1). The renderer is
// scripts\ViMap3D.dll (src\ViMap3D); this step is the thin part inside GTA6Hud.
//
// - Each frame the pause map draws (DrawPauseMapCoreCore, wrapped), it calls ViMap3D.Map3D.Frame (found by reflection)
//   with the map's centre, zoom, the 3D heading and tilt, the canvas width, the day/night blend and GTA6Hud's own pause
//   state (_pmPaused, io[9]: ViMap3D draws only while it is on, so never in live play). ViMap3D draws the miniature city
//   under its script camera and returns the projection (a 3x4 matrix on world metres).
// - While that is fresh, GTA6Hud's own map art stands aside (the full-screen sea rect, the m_ / d_ / h_ tiles), the
//   pause blur and desaturation are off (put back when the 3D map stops while the menu is open), and every place
//   GTA6Hud turns map units into canvas px and back goes through that projection. The patcher (Fuse) joins each
//   MapScreenX / MapScreenY pair (and ScreenToMapX / ScreenToMapY) into ViMsx2 / ViMsy2 (ViS2mx2 / ViS2my2), so the blips,
//   the waypoint, the player arrow, the cursor label, the snap and the heat area all sit on the 3D map exactly.
// - Input (PauseMapInputCore, wrapped): drag and the arrows pan along the view (turned by the heading); the wheel zooms
//   about the cursor; Q / E (right stick left / right) turn the view, R / F (right stick up / down) tilt it; C (recentre)
//   puts heading and tilt back. Tilt goes from 80 degrees (almost straight down) at the widest zoom to 50 close in.
//   The zoom is GTA6Hud's own step (wheel x1.35, PgUp / PgDn and the triggers) with its limit from ViMap3D
//   (Map3D.MaxZoomAt under the cursor): 14 as before, deeper over a room (that room filling ~58% of the screen height),
//   easing back to 14 when the cursor leaves it.
// - If ViMap3D isn't there, fails, or [PauseMap] Map3DLive = False, nothing changes: the 2D map (steps 25 / 30) draws.
// - When the pause menu closes ViMap3D.Map3D.Release puts the camera back and drops its data; on another page of the
//   menu ViMap3D's own watchdog does (no Frame for 250 ms). "Fresh" here is wall-clock time too (150 ms), not frames.
// Settings: GTA6Hud.ini [PauseMap] Map3DLive (True), Map3DBudget (6000 triangles a frame).
// Plain code only: no lambdas, LINQ, iterators, field initializers, number-array initializers or static constructor.
using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViMap3DStep
{
    public static bool _viMap3DDone;     // the patcher's marker
    public static int _v3Mode;            // 0 not read, 1 on, 2 off (read again after each close)
    public static int _v3Budget;
    public static bool _v3Looked;
    public static MethodInfo _v3Frame, _v3Release, _v3MaxZoom;
    public static object[] _v3ZArgs;
    public static float[] _v3IO;
    public static object[] _v3Args;
    public static float[] _v3M;           // 3x4 on world metres: rows sx*w, sy*w, w
    public static float[] _v3Hi;          // inverse of the ground homography (z = 0): canvas -> world
    public static int _v3At;              // Environment.TickCount (| 1) of the last good 3D frame (0 none)
    public static float _v3Heading, _v3Tilt;
    public static float _v3StashMx, _v3StashMy, _v3StashSx;
    public static bool _v3BlurOff;
    public static int _v3Tick;
    public static int _v3Logged;

    // ---------------------------------------------------------------- the frame
    public static void ViCore__DrawPauseMapCoreCore(H hud, GTA6Hud.PauseLayout.Frame f, float master) { }

    public static void GTA6Hud__DrawPauseMapCoreCore(H hud, GTA6Hud.PauseLayout.Frame f, float master)
    {
        _viMap3DDone = true;
        V3Begin(hud);
        ViCore__DrawPauseMapCoreCore(hud, f, master);
    }

    public static bool V3Active() { return _v3M != null && _v3At != 0 && Environment.TickCount - _v3At <= 150; }

    public static void V3Begin(H hud)
    {
        if (_v3Mode == 0)
        {
            _v3Mode = 1;
            _v3Budget = 6000;
            try
            {
                if (!hud.Settings.GetValue<bool>("PauseMap", "Map3DLive", true)) _v3Mode = 2;
                _v3Budget = Math.Max(500, Math.Min(60000, hud.Settings.GetValue<int>("PauseMap", "Map3DBudget", 6000)));
            }
            catch (Exception) { }
        }
        if (_v3Mode != 1) return;
        if (!_v3Looked)
        {
            _v3Looked = true;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = null;
                try { t = a.GetType("ViMap3D.Map3D", false); } catch (Exception) { }
                if (t == null) continue;
                _v3Frame = t.GetMethod("Frame", BindingFlags.Public | BindingFlags.Static);
                _v3Release = t.GetMethod("Release", BindingFlags.Public | BindingFlags.Static);
                _v3MaxZoom = t.GetMethod("MaxZoomAt", BindingFlags.Public | BindingFlags.Static);
                break;
            }
            V3Log(_v3Frame != null ? "ViMap3D found: the pause map is 3D" : "ViMap3D.dll not loaded: the pause map stays 2D");
            if (_v3IO == null) { _v3IO = new float[64]; _v3Args = new object[1]; _v3Args[0] = _v3IO; _v3M = null; _v3Hi = new float[9]; _v3ZArgs = new object[2]; }
        }
        if (_v3Frame == null) return;
        float[] io = _v3IO;
        io[0] = hud._mapCX; io[1] = hud._mapCY; io[2] = hud._mapZoom;
        io[3] = _v3Heading; io[4] = V3Pitch(hud._mapZoom);
        io[5] = GTA6Hud.Lay.CanvasWidth; io[6] = 1f; io[7] = hud.ViMapNightF(); io[8] = _v3Budget;
        io[9] = hud._pmPaused ? 1f : 0f;      // GTA6Hud's own pause (SHVDN's Game.IsPaused is the game's menu only)
        io[10] = 0f; io[11] = 0f; io[12] = 0f;
        bool ok = false;
        try { ok = (bool)_v3Frame.Invoke(null, _v3Args); }
        catch (Exception ex) { V3Log("ViMap3D.Frame failed: " + ex.GetType().Name + " " + (ex.InnerException != null ? ex.InnerException.Message : ex.Message) + "; 2D map from now on"); _v3Frame = null; }
        if (!ok) return;
        if (_v3M == null) _v3M = new float[12];
        for (int k = 0; k < 12; k++) _v3M[k] = io[21 + k];
        V3Invert();
        _v3At = Environment.TickCount | 1;
        if (!_v3BlurOff)
        {
            _v3BlurOff = true;
            hud.WantBlur("pause", false);
        }
        Function.Call(Hash.SET_TIMECYCLE_MODIFIER_STRENGTH, 0f);
        if (_v3Logged < 1) { _v3Logged++; V3Log("first 3D frame: " + io[34] + " buildings, " + io[33] + " triangles, " + io[35].ToString("0.00") + " ms"); }
    }

    // the zoom limit under a map point: ViMap3D's (deeper over a room), 14 without it
    public static float V3Cap(float mx, float my)
    {
        if (_v3MaxZoom == null) return 14f;
        try
        {
            _v3ZArgs[0] = mx; _v3ZArgs[1] = my;
            float z = (float)_v3MaxZoom.Invoke(null, _v3ZArgs);
            return z >= 14f && z < 2000f ? z : 14f;
        }
        catch (Exception) { _v3MaxZoom = null; return 14f; }
    }

    public static float V3Pitch(float zoom)
    {
        double t = (Math.Log(Math.Max(1f, zoom)) - Math.Log(1.5)) / (Math.Log(8.0) - Math.Log(1.5));
        float b = 80f - 30f * (float)Math.Max(0.0, Math.Min(1.0, t));
        return Math.Max(25f, Math.Min(89f, b + _v3Tilt));
    }

    // ground homography (world x, y, 1) -> canvas (sx w, sy w, w) from the matrix's columns 0, 1, 3, inverted
    public static void V3Invert()
    {
        float[] m = _v3M;
        float a = m[0], b = m[1], c = m[3], d = m[4], e = m[5], f = m[7], g = m[8], h = m[9], i = m[11];
        float A = e * i - f * h, B = -(d * i - f * g), C = d * h - e * g;
        float det = a * A + b * B + c * C;
        if (Math.Abs(det) < 1e-12f) return;
        float r = 1f / det;
        float[] o = _v3Hi;
        o[0] = A * r; o[1] = -(b * i - c * h) * r; o[2] = (b * f - c * e) * r;
        o[3] = B * r; o[4] = (a * i - c * g) * r; o[5] = -(a * f - c * d) * r;
        o[6] = C * r; o[7] = -(a * h - b * g) * r; o[8] = (a * e - b * d) * r;
    }

    // map units -> canvas, through the 3D view (z 0)
    public static bool V3Proj(float mx, float my, out float sx, out float sy)
    {
        float wx = mx * 8.724844f - 4118.697f, wy = 8361.491f - my * 8.724844f;
        float[] m = _v3M;
        float w = m[8] * wx + m[9] * wy + m[11];
        if (w <= 1e-4f) { sx = -100000f; sy = -100000f; return false; }
        sx = (m[0] * wx + m[1] * wy + m[3]) / w;
        sy = (m[4] * wx + m[5] * wy + m[7]) / w;
        return true;
    }

    public static void V3Unproj(float sx, float sy, out float mx, out float my)
    {
        float[] o = _v3Hi;
        float x = o[0] * sx + o[1] * sy + o[2], y = o[3] * sx + o[4] * sy + o[5], w = o[6] * sx + o[7] * sy + o[8];
        if (Math.Abs(w) < 1e-9f) w = 1e-9f;
        float wx = x / w, wy = y / w;
        mx = (wx + 4118.697f) / 8.724844f; my = (8361.491f - wy) / 8.724844f;
    }

    // ---------------------------------------------------------------- the joined calls (the patcher points the pairs here)
    public static float ViMsx2(H hud, float mx, float my)
    {
        if (!V3Active()) return hud.MapScreenX(mx);
        _v3StashMx = mx; _v3StashMy = my;
        float sx, sy; V3Proj(mx, my, out sx, out sy); return sx;
    }

    public static float ViMsy2(H hud, float my)
    {
        if (!V3Active()) return hud.MapScreenY(my);
        float sx, sy; V3Proj(_v3StashMx, my, out sx, out sy); _v3StashMy = my; return sy;
    }

    public static float ViMsx1(H hud, float mx)       // an X without its Y (the heat area's radius): the last Y
    {
        if (!V3Active()) return hud.MapScreenX(mx);
        float sx, sy; V3Proj(mx, _v3StashMy, out sx, out sy); return sx;
    }

    public static float ViS2mx2(H hud, float sx, float sy)
    {
        if (!V3Active()) return hud.ScreenToMapX(sx);
        _v3StashSx = sx;
        float mx, my; V3Unproj(sx, sy, out mx, out my); return mx;
    }

    public static float ViS2my2(H hud, float sy)
    {
        if (!V3Active()) return hud.ScreenToMapY(sy);
        float mx, my; V3Unproj(_v3StashSx, sy, out mx, out my); return my;
    }

    // ---------------------------------------------------------------- the 2D art stands aside
    public static void ViCore__ViMapRect(H hud, float x, float y, float w, float h, Color c) { }

    public static void GTA6Hud__ViMapRect(H hud, float x, float y, float w, float h, Color c)
    {
        if (V3Active() && x <= 0.5f && y <= 0.5f && w >= GTA6Hud.Lay.CanvasWidth - 1f && h >= 1079f) return;   // the sea
        ViCore__ViMapRect(hud, x, y, w, h, c);
    }

    public static void ViCore__ViMapTexCore(H hud, string tex, float x, float y, float w, float h, Color c, float rot) { }

    public static void GTA6Hud__ViMapTexCore(H hud, string tex, float x, float y, float w, float h, Color c, float rot)
    {
        if (V3Active() && tex != null && tex.Length == 5 && (tex[0] == 'm' || tex[0] == 'd') && tex[1] == '_') return;
        ViCore__ViMapTexCore(hud, tex, x, y, w, h, c, rot);
    }

    public static bool ViCore__HdDraw(H hud, int r, int col, float x, float y, float w, float h, Color c, float rot) { return false; }

    public static bool GTA6Hud__HdDraw(H hud, int r, int col, float x, float y, float w, float h, Color c, float rot)
    {
        if (V3Active()) return true;     // drawn by ViMap3D (as the ground)
        return ViCore__HdDraw(hud, r, col, x, y, w, h, c, rot);
    }

    // blur and desaturation back when the 3D map stops while the menu stays open (another page)
    public static void ViCore__UpdateScreenBlurCore(H hud) { }

    public static void GTA6Hud__UpdateScreenBlurCore(H hud)
    {
        if (_v3BlurOff && !V3Active())
        {
            _v3BlurOff = false;
            if (H.ViPauseOpen)
            {
                hud.WantBlur("pause", true);
                Function.Call(Hash.SET_TIMECYCLE_MODIFIER_STRENGTH, 0.85f);
            }
        }
        ViCore__UpdateScreenBlurCore(hud);
    }

    // ---------------------------------------------------------------- input
    public static void ViCore__PauseMapInputCore(H hud, H.PmInput i, GTA6Hud.PauseLayout.Frame f) { }

    public static void GTA6Hud__PauseMapInputCore(H hud, H.PmInput i, GTA6Hud.PauseLayout.Frame f)
    {
        if (!V3Active()) { ViCore__PauseMapInputCore(hud, i, f); return; }
        int now = Environment.TickCount;
        float dt = Math.Min(0.05f, Math.Max(0.001f, (now - _v3Tick) / 1000f));
        _v3Tick = now;
        bool pad = H.UsingPad();
        float sx = pad ? GTA6Hud.Lay.CanvasWidth * 0.5f : i.Mx, sy = pad ? 540f : i.My;
        float amx, amy; V3Unproj(sx, sy, out amx, out amy);
        float ox = hud._mapCX, oy = hud._mapCY, oz = hud._mapZoom, ot = hud._mapZoomTarget;
        ViCore__PauseMapInputCore(hud, i, f);
        // the zoom again, as GTA6Hud's step but limited by ViMap3D (deeper over a room); the 2D code's 14 undone
        float zf = 1f;
        if (i.ScrollUp) zf *= 1.35f;
        if (i.ScrollDown) zf *= 20f / 27f;
        float zout = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 207), zin = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 208);
        if (Game.IsKeyPressed(Keys.Prior)) zin = 1f;
        if (Game.IsKeyPressed(Keys.Next)) zout = 1f;
        if (zin > 0.1f || zout > 0.1f) zf *= (float)Math.Pow(2.2, (zin - zout) * dt);
        float cap = V3Cap(amx, amy);
        float nt = Math.Max(hud.MapMinZoom, Math.Min(cap, ot * zf));
        hud._mapZoomTarget = nt;
        hud._mapZoom = oz + (nt - oz) * Math.Min(1f, dt * 14f);
        // what the 2D code did, in its north-up screen terms: the pan part, turned along the 3D view
        float dx = hud._mapCX - ox, dy = hud._mapCY - oy;
        double h = _v3Heading * Math.PI / 180.0;
        float sp = (float)Math.Sin(V3Pitch(oz) * Math.PI / 180.0);
        dy /= Math.Max(0.4f, sp);
        float px = (float)(dx * Math.Cos(h) - dy * Math.Sin(h)), py = (float)(dx * Math.Sin(h) + dy * Math.Cos(h));
        float cx = ox + px, cy = oy + py;
        // the zoom about the cursor (the 2D code's own anchoring cancels out under the fixed 3D projection)
        float nz = hud._mapZoom;
        if (!pad && Math.Abs(nz - oz) > 1e-5f && amx > -2000f && amx < 3000f)
        {
            float k = oz / nz;
            cx = amx + (cx - amx) * k; cy = amy + (cy - amy) * k;
        }
        hud._mapCX = Math.Max(0f, Math.Min(1024f, cx));
        hud._mapCY = Math.Max(0f, Math.Min(1536f, cy));
        // turn and tilt
        float turn = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 220), tilt = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 221);
        if (Math.Abs(turn) < 0.15f) turn = 0f;
        if (Math.Abs(tilt) < 0.15f) tilt = 0f;
        if (Game.IsKeyPressed(Keys.Q)) turn = -1f; else if (Game.IsKeyPressed(Keys.E)) turn = 1f;
        if (Game.IsKeyPressed(Keys.R)) tilt = -1f; else if (Game.IsKeyPressed(Keys.F)) tilt = 1f;
        _v3Heading += turn * 110f * dt;
        if (_v3Heading > 180f) _v3Heading -= 360f; else if (_v3Heading < -180f) _v3Heading += 360f;
        _v3Tilt = Math.Max(-40f, Math.Min(15f, _v3Tilt + tilt * 50f * dt));
        if (Game.IsKeyPressed(Keys.C)) { _v3Heading = 0f; _v3Tilt = 0f; }
    }

    // ---------------------------------------------------------------- the menu closes
    public static void ViCore__ClosePauseMenuCoreCore(H hud, bool sound) { }

    public static void GTA6Hud__ClosePauseMenuCoreCore(H hud, bool sound)
    {
        ViCore__ClosePauseMenuCoreCore(hud, sound);
        if (_v3Release != null) { try { _v3Release.Invoke(null, null); } catch (Exception) { } }
        _v3At = 0;
        _v3Mode = 0;
        if (hud._mapZoomTarget > 14f) { hud._mapZoomTarget = 14f; hud._mapZoom = Math.Min(hud._mapZoom, 14f); }
        _v3Heading = 0f; _v3Tilt = 0f;
        _v3BlurOff = false;
        _v3Logged = 0;
    }

    public static void V3Log(string s)
    {
        try
        {
            // the real scripts\ folder, not Script Hook V .NET's shadow copy
            string dir = System.IO.Path.GetDirectoryName(new Uri(typeof(H).Assembly.CodeBase).LocalPath);
            System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "GTA6Hud.map3d.log"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + Environment.NewLine);
        }
        catch (Exception) { }
    }
}
