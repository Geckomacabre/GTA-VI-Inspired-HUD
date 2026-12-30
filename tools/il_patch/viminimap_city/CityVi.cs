// Stub of ViMinimap's MiniMap class: the 3D city map (beta 12), first on b0f58c2b (beta 11), now on e7fcab91 (beta 15).
//
// With MiniMap.settings CityMap=1 the map picture comes from ViMap3D.CityMap.Draw (bound by reflection, as
// Interiors.MinimapPlan is): Los Santos's own far-distance building models with their real roofs and heights, soft
// shadows, hill shading, water, sand and greenery, drawn by ViMap3D\vimap.dll on its own off-screen Direct3D 11 device.
// The camera is the old View exactly (the same anchor, squeeze, zoom, heading and HeightCamera values), so the marker,
// the blips, the route, the search area and the interior plans land where they did.
//
// One owner for each thing that is drawn over the picture:
//   the wanted colour      ViWantedFillEase (as before)
//   the search area        ViSearchArea (as before)
//   the route              ViIntRoutes / DrawRoutes (as before), then ViCityRoutes takes CityRouteBehind percent of it
//                          back out where a standing building is in front (the cover mask ViMap3D hands back)
//   the horizon haze       the new renderer (by distance); ViHaze is not called. Haze=0 switches it off as before
//   the map's opacity      ViMapAlpha (as before)
//
// The old map is drawn instead (ViPicMap, then the old path), frame by frame, whenever: CityMap=0 (the default when the
// key is missing), a world map mod's pictures are on (_vmOn: another map, the city model would be wrong), ViMap3D or
// its files are missing, or a draw fails (then the old map for 3 s before the next try). Nothing here can take the map
// away.
//
// MiniMap.settings (read again every 2 s; whole numbers):
//   CityMap=0|1           1 = the new map. 0 = as before
//   CityColours=0|1|2     0 live (slate buildings), 1 GPS (white streets, teal water), 2 soft (paler)
//   CityHeight=100        building height in percent (Buildings3D=0 lays them flat, as footprints)
//   CityShadows=30  CityOutlines=100  CityHaze=55  CityHills=100      strengths in percent, 0 = off
//   CityRouteBehind=70    how much of the route a building in front hides, percent (0 = the route always on top)
//   CityCamera=1          1 the marker 78 % down and a flatter view, 0 the old map's camera
//   CityQuality=3         samples a pixel side, 1..4
//
// Added: ViCityMap, ViCityFrame, ViCityBind, ViCitySettings, ViCityRoutes. Redirected: Renderer/DrawMap's ViPicMap -> ViCityMap, Renderer/Render's ViIntFrame -> ViCityFrame.
// Plain code only: no lambdas, LINQ, string switches, field initializers or static constructor.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using GTA;

public class MiniMap : Script
{
    // ---- existing in ViMinimap.dll ----
    internal sealed class Route { }
    internal struct State
    {
        public bool ShowRoute;
        public Route[] Routes;
        public bool SearchActive;
        public float SearchRadius;
    }
    internal struct View
    {
        public float PW, PH, OX, OY, T, S, C, Sn, GMin;
        public double CX, CY;
    }
    internal sealed class Renderer
    {
        internal Bitmap _mapBmp;
        internal byte[] _cover;
        internal bool _occOn;
    }
    internal static bool ViPicMap(Renderer r, Graphics g, ref View V, ref State st) { return false; }
    internal static void ViSearchArea(Renderer r, Graphics g, ref View V, ref State st) { }
    internal static void ViWantedFillEase(Bitmap bmp, ref State st) { }
    internal static void ViMapAlpha(Renderer r) { }
    internal static void ViIntFrame(Renderer r, ref State st, ref View V) { }
    internal static double V15Light(double light, double power) { return light; }
    internal static void ViIntRoutes(Renderer r, Graphics g, ref View V, ref State st) { }
    internal static bool ViLanesOn() { return true; }
    internal static int ViNow() { return 0; }
    internal static void Log(string msg) { }
    internal static volatile bool Buildings3D;
    internal static volatile bool SearchCircle;
    private static string _settingsPath;
    private static bool _vmOn;
    private static float _viNightF;
    private static bool _viNoHaze;
    private static bool _viAltOn;
    private static float _viAltA;
    private static float _viAltZ;
    public static volatile float[] _viIntPlan;
    public static float _viIntEase;

    // ---- NEW ----
    public static Func<float[], IntPtr, int, byte[], int> _viCityFn;    // ViMap3D.CityMap.Draw
    public static int _viCityLookAt;
    public static int _viCityAt;
    public static bool _viCityRead;
    public static volatile int _viCityOn, _viCityColours, _viCityHeight, _viCityShadows, _viCityOutlines, _viCityHaze, _viCityHills, _viCityBehind, _viCityQuality, _viCityCamera;
    public static int _viCityHoldUntil;         // after a failed draw: the old map until then (ViNow)
    public static int _viCityLogs;
    public static volatile bool _viCityTint;    // the wanted colour is going over the city map right now
    public static float[] _viCityA;
    public static byte[] _viCityCover, _viCityKeep, _viCityNow;

    // MiniMap.settings' City* keys, read again every 2 s
    internal static void ViCitySettings()
    {
        int now = ViNow();
        if (_viCityRead && now - _viCityAt < 2000) return;
        _viCityRead = true;
        _viCityAt = now;
        int on = 0, colours = 0, height = 100, shadows = 30, outlines = 100, haze = 55, hills = 100, behind = 70, quality = 3, camera = 1;
        try
        {
            string path = _settingsPath;
            if (path != null && File.Exists(path))
            {
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    int eq = line.IndexOf('=');
                    if (eq <= 0 || line.TrimStart().StartsWith(";")) continue;
                    string key = line.Substring(0, eq).Trim();
                    if (key.Length < 5 || !key.StartsWith("City", StringComparison.OrdinalIgnoreCase)) continue;
                    int v;
                    if (!int.TryParse(line.Substring(eq + 1).Trim(), out v)) continue;
                    if (string.Equals(key, "CityMap", StringComparison.OrdinalIgnoreCase)) on = v != 0 ? 1 : 0;
                    else if (string.Equals(key, "CityColours", StringComparison.OrdinalIgnoreCase)) colours = Math.Max(0, Math.Min(2, v));
                    else if (string.Equals(key, "CityHeight", StringComparison.OrdinalIgnoreCase)) height = Math.Max(0, Math.Min(300, v));
                    else if (string.Equals(key, "CityShadows", StringComparison.OrdinalIgnoreCase)) shadows = Math.Max(0, Math.Min(100, v));
                    else if (string.Equals(key, "CityOutlines", StringComparison.OrdinalIgnoreCase)) outlines = Math.Max(0, Math.Min(100, v));
                    else if (string.Equals(key, "CityHaze", StringComparison.OrdinalIgnoreCase)) haze = Math.Max(0, Math.Min(100, v));
                    else if (string.Equals(key, "CityHills", StringComparison.OrdinalIgnoreCase)) hills = Math.Max(0, Math.Min(100, v));
                    else if (string.Equals(key, "CityRouteBehind", StringComparison.OrdinalIgnoreCase)) behind = Math.Max(0, Math.Min(100, v));
                    else if (string.Equals(key, "CityCamera", StringComparison.OrdinalIgnoreCase)) camera = v != 0 ? 1 : 0;
                    else if (string.Equals(key, "CityQuality", StringComparison.OrdinalIgnoreCase)) quality = Math.Max(1, Math.Min(4, v));
                }
            }
        }
        catch (Exception) { }
        _viCityColours = colours; _viCityHeight = height; _viCityShadows = shadows; _viCityOutlines = outlines; _viCityHaze = haze;
        _viCityHills = hills; _viCityBehind = behind; _viCityQuality = quality; _viCityCamera = camera;
        _viCityOn = on;
    }

    // ViMap3D.CityMap.Draw, looked for every 5 s until it is there
    internal static bool ViCityBind()
    {
        if (_viCityFn != null) return true;
        int now = ViNow();
        if (now - _viCityLookAt < 0) return false;
        _viCityLookAt = now + 5000;
        try
        {
            Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].GetName().Name != "ViMap3D") continue;
                Type t = all[i].GetType("ViMap3D.CityMap", false);
                MethodInfo m = t != null ? t.GetMethod("Draw", BindingFlags.Public | BindingFlags.Static, null,
                    new Type[] { typeof(float[]), typeof(IntPtr), typeof(int), typeof(byte[]) }, null) : null;
                if (m != null && m.ReturnType == typeof(int))
                {
                    _viCityFn = (Func<float[], IntPtr, int, byte[], int>)Delegate.CreateDelegate(typeof(Func<float[], IntPtr, int, byte[], int>), m);
                    Log("city map from ViMap3D");
                    return true;
                }
            }
        }
        catch (Exception e) { Log("city map: " + e.Message); }
        return false;
    }

    // Stands where Renderer.Render called ViIntFrame: with CityCamera=1 the city map is seen a little flatter, the marker 78 %
    // down the panel instead of 85 % (easing out with an interior's floor plan, which moves the marker itself). Everything
    // drawn after this (marker, blips, route, search area, map) uses the same View, so nothing slides apart.
    internal static void ViCityFrame(Renderer r, ref State st, ref View V)
    {
        ViIntFrame(r, ref st, ref V);
        ViCitySettings();
        if (_viCityOn == 0 || _viCityCamera == 0 || _vmOn || _viCityFn == null || ViNow() - _viCityHoldUntil < 0) return;
        float k = 1f;
        if (_viIntPlan != null && _viIntEase > 0f) k = 1f - _viIntEase * _viIntEase * (3f - 2f * _viIntEase);
        if (k <= 0f) return;
        float tk = V.T * V.OY;
        V.OY += V.PH * (0.777f - 0.85f) * k;
        V.T = (tk + (0.657f - tk) * k) / V.OY;
        V.GMin = -0.7f / V.T;
    }

    // Stands where Renderer.DrawMap called ViPicMap: true = the map picture is drawn (with everything that goes over it)
    internal static bool ViCityMap(Renderer r, Graphics g, ref View V, ref State st)
    {
        ViCitySettings();
        if (_viCityOn == 0 || _vmOn) return ViPicMap(r, g, ref V, ref st);
        int now = ViNow();
        if (now - _viCityHoldUntil < 0 || !ViCityBind()) return ViPicMap(r, g, ref V, ref st);
        Bitmap bmp = r._mapBmp;
        if (bmp == null) return ViPicMap(r, g, ref V, ref st);
        int w = bmp.Width, h = bmp.Height;
        float[] a = _viCityA;
        if (a == null || a.Length != 26) { a = new float[26]; _viCityA = a; }
        byte[] cover = _viCityCover;
        if (cover == null || cover.Length != w * h) { cover = new byte[w * h]; _viCityCover = cover; }
        bool alt = _viAltOn, tall = Buildings3D;
        // the order of vimap.h's VM_A_*
        a[0] = (float)V.CX; a[1] = (float)V.CY; a[2] = V.C; a[3] = V.Sn; a[4] = V.S; a[5] = w; a[6] = h;
        a[7] = alt ? 1f + 0.904f * V.T * _viAltZ : 1f;      // ViProject's denominator base
        a[8] = alt ? _viAltA : 0f;
        a[9] = V.OY / V.PH; a[10] = V.T * V.OY;             // 0.85 and 0.8, or an interior plan's eased anchor
        a[11] = _viNightF;
        a[12] = 0.34f; a[13] = 0.25f; a[14] = 50f;          // lift, perspective, tilt
        a[15] = _viCityHeight / 100f; a[16] = tall ? 38f : 0.5f;
        a[17] = -2f; a[18] = -1f;                           // no building is laid flat: the renderer makes them see-through round the marker
        a[19] = _viNoHaze ? 0f : _viCityHaze / 100f;
        a[20] = tall ? _viCityShadows / 100f : 0f;
        a[21] = _viCityOutlines / 100f; a[22] = _viCityHills / 100f;
        a[23] = _viCityQuality; a[24] = _viCityColours; a[25] = ViLanesOn() ? 1f : 0f;
        int rc = 99;
        BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try { rc = _viCityFn(a, bd.Scan0, bd.Stride, cover); }
        catch (Exception) { rc = 99; }
        finally { bmp.UnlockBits(bd); }
        if (rc != 0)
        {
            _viCityHoldUntil = now + 3000;
            if (_viCityLogs < 5) { _viCityLogs++; Log("city map: draw " + rc + ", the old map for now"); }
            return ViPicMap(r, g, ref V, ref st);
        }
        if (r._cover != null) Array.Clear(r._cover, 0, r._cover.Length);
        r._occOn = false;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
        if (SearchCircle && st.SearchActive && st.SearchRadius > 0f) ViSearchArea(r, g, ref V, ref st);
        _viCityTint = true;
        try { ViWantedFillEase(bmp, ref st); }
        finally { _viCityTint = false; }
        ViMapAlpha(r);
        ViCityRoutes(r, g, ref V, ref st, cover, _viCityBehind);
        return true;
    }

    // Stands where ViTint called V15Light. The city map's buildings are darker than its ground, and V15Light's steep day curve
    // (made for the old map) took them all to one flat dark tone: gentler below the ground's tone here, so their sides,
    // roofs and edges stay apart, and the roads still stand out.
    internal static double ViCityLight(double light, double power)
    {
        if (!_viCityTint) return V15Light(light, power);
        double day = light < 0.98 ? 0.90 + 1.55 * (light - 0.98) : 0.90 + 3.0 * (light - 0.98);
        if (day < 0.3) day = 0.3; if (day > 1.7) day = 1.7;
        double night = _viNightF;
        if (night <= 0.0) return day;
        double old = Math.Pow(light, power);
        return day + (old - day) * Math.Min(1.0, night);
    }

    // The routes as before, then taken back out by "behind" percent where a standing building covers the ground
    internal static void ViCityRoutes(Renderer r, Graphics g, ref View V, ref State st, byte[] cover, int behind)
    {
        Bitmap bmp = r._mapBmp;
        int w = bmp.Width, h = bmp.Height, row = w * 4;
        bool plan = _viIntPlan != null && _viIntEase > 0f;      // an interior's floor plan is drawn over the map: nothing to hide behind
        if (behind <= 0 || plan || !st.ShowRoute || st.Routes == null || st.Routes.Length == 0 || cover == null || cover.Length != w * h)
        {
            ViIntRoutes(r, g, ref V, ref st);
            return;
        }
        byte[] keep = _viCityKeep, cur = _viCityNow;
        if (keep == null || keep.Length != row * h) { keep = new byte[row * h]; _viCityKeep = keep; }
        if (cur == null || cur.Length != row) { cur = new byte[row]; _viCityNow = cur; }
        Rectangle all = new Rectangle(0, 0, w, h);
        BitmapData bd = bmp.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try { for (int y = 0; y < h; y++) Marshal.Copy(bd.Scan0 + y * bd.Stride, keep, y * row, row); }
        finally { bmp.UnlockBits(bd); }
        ViIntRoutes(r, g, ref V, ref st);
        bd = bmp.LockBits(all, ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
        try
        {
            for (int y = 0; y < h; y++)
            {
                int c0 = y * w, k0 = y * row;
                bool any = false;
                for (int x = 0; x < w; x++) { if (cover[c0 + x] != 0) { any = true; break; } }
                if (!any) continue;
                IntPtr at = bd.Scan0 + y * bd.Stride;
                Marshal.Copy(at, cur, 0, row);
                bool changed = false;
                for (int x = 0; x < w; x++)
                {
                    int c = cover[c0 + x];
                    if (c == 0) continue;
                    int k = c * behind / 100, p = x * 4;
                    for (int j = 0; j < 4; j++)
                    {
                        int was = keep[k0 + p + j], now = cur[p + j];
                        if (was != now) { cur[p + j] = (byte)(now + (was - now) * k / 255); changed = true; }
                    }
                }
                if (changed) Marshal.Copy(cur, 0, at, row);
            }
        }
        finally { bmp.UnlockBits(bd); }
    }
}
