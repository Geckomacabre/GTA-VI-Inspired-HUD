

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using GTA;
using GTA.Math;

public class MiniMap : Script
{
    // ---- existing in ViMinimap.dll ----
    internal struct State
    {
        public double SearchX;
        public double SearchY;
        public float SearchRadius;
        public int Stars;
        public bool SearchChasing;
        public int WantedMs;
    }

    internal struct View
    {
        public float S;
        public float Unit;
        public void Ground(double wx, double wy, out float u, out float g) { u = 0f; g = 0f; }
        public bool Project(float u, float g, out float sx, out float sy, out float k) { sx = 0f; sy = 0f; k = 0f; return false; }
    }

    internal sealed class Renderer
    {
        internal void DrawSearchAreaOnMap(Graphics g, ref View V, ref State st) { }
    }

    private bool _searchActive;
    private double _searchCx;
    private double _searchCy;
    private float _searchRadius;
    private bool _searchChasing;
    private static int _viCrimeAt;
    private static bool _viCrime;
    private static int _viStarMode;
    private static int _viStarsLookAt;
    private static PropertyInfo _viStarsState;
    private static byte[] _viLutR;
    private static byte[] _viLutG;
    private static byte[] _viLutB;
    private static bool _viNoFade;
    private static float _viWantR;
    private static float _viWantG;
    private static float _viWantB;
    private static float _viWantCover;
    private static int _viWantLast;

    internal static bool ViGtaViTint() => false;
    private void UpdateSearchArea() { }

    // ---- NEW ----
    private static float _viHeatX;
    private static float _viHeatY;
    private static float _viHeatPx;           // the heat area's radius on the map this frame (px); 0: none
    private static PropertyInfo _viHeatC;     // ViExtras.WantedStars.HeatCentre
    private static PropertyInfo _viHeatR;     // ViExtras.WantedStars.HeatRadius

    internal static int ViReadStars()
    {
        if (_viStarsState == null)
        {
            int now = Environment.TickCount;
            if (_viStarsLookAt != 0 && now - _viStarsLookAt < 5000) return 0;
            _viStarsLookAt = now | 1;
            Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].GetName().Name != "ViExtras") continue;
                Type t = all[i].GetType("ViExtras.WantedStars", false);
                _viStarsState = t != null ? t.GetProperty("State", BindingFlags.Static | BindingFlags.Public) : null;
                break;
            }
            if (_viStarsState == null) return 0;
        }
        string s = _viStarsState.GetValue(null, null) as string;
        if (s == "hollow") return 1;
        if (s == "contact") return 2;
        if (s == "searching") return 3;
        if (s == "red") return 4;
        if (s == "heat") return 5;
        return 0;
    }

    // 0 none, 1 blue (told), 2 red (they see you), 3 pale grey (lost sight), 4 the heat
    internal static int ViWantedMode(ref State st)
    {
        if (!ViGtaViTint()) return 0;
        int star = _viStarMode;
        if (st.Stars <= 0) return star == 5 ? 4 : 0;
        if (_viCrime && Environment.TickCount - _viCrimeAt < 1500) return 2;
        if (star == 1) return 1;
        if (star == 2) return 2;
        if (star == 3 || star == 4) return 3;
        // ViExtras not there: the game's own chase
        if (st.WantedMs < 5000) return 1;
        return st.SearchChasing ? 2 : 3;
    }

    internal static void ViModeRgb(int mode, out float r, out float g, out float b)
    {
        if (mode == 2) { r = 169f; g = 47f; b = 56f; }
        else if (mode == 3) { r = 184f; g = 188f; b = 192f; }
        else if (mode == 4) { r = 128f; g = 108f; b = 114f; }   // outside the heat area: darker, a little red
        else { r = 21f; g = 86f; b = 200f; }
    }

    internal static void ViWantedFill(Bitmap bmp, ref State st)
    {
        ViTint(bmp, ref st, false);
    }

    internal static void ViWantedFillEase(Bitmap bmp, ref State st)
    {
        ViTint(bmp, ref st, !_viNoFade);
    }

    // the old ViWantedFillEase (the map recoloured by brightness, eased in and out), with the colour by mode and the
    // heat area left as it is, so it stays red on the dark map
    internal static void ViTint(Bitmap bmp, ref State st, bool ease)
    {
        int mode = ViWantedMode(ref st);
        float hx = _viHeatX, hy = _viHeatY, hr = mode == 4 ? _viHeatPx : 0f;
        _viHeatPx = 0f;
        float cr, cg, cb;
        ViModeRgb(mode, out cr, out cg, out cb);
        if (!ease)
        {
            _viWantLast = 0;
            if (mode != 0)
            {
                _viWantR = cr;
                _viWantG = cg;
                _viWantB = cb;
                _viWantCover = 1f;
            }
            else
            {
                _viWantCover = 0f;
            }
        }
        else
        {
            int now = Environment.TickCount;
            float dt = _viWantLast == 0 ? 0.25f : Math.Max(0f, Math.Min(0.25f, (now - _viWantLast) / 1000f));
            _viWantLast = now | 1;
            float a = 1f - (float)Math.Exp(-6f * dt);
            if (mode != 0)
            {
                if (_viWantCover < 0.01f)
                {
                    _viWantR = cr;
                    _viWantG = cg;
                    _viWantB = cb;
                }
                else
                {
                    _viWantR += (cr - _viWantR) * a;
                    _viWantG += (cg - _viWantG) * a;
                    _viWantB += (cb - _viWantB) * a;
                }
                _viWantCover = Math.Abs(1f - _viWantCover) < 0.004f ? 1f : _viWantCover + (1f - _viWantCover) * a;
            }
            else
            {
                _viWantCover = _viWantCover < 0.004f ? 0f : _viWantCover - _viWantCover * a;
            }
        }
        if (_viWantCover <= 0f || bmp == null) return;
        float rise = st.Stars > 0 ? Math.Min(1f, st.WantedMs / 300f) : 1f;
        float cover = _viWantCover * rise;
        if (cover <= 0f) return;
        int tr = (int)(_viWantR + 0.5f), tg = (int)(_viWantG + 0.5f), tb = (int)(_viWantB + 0.5f);
        if (_viLutR == null)
        {
            _viLutR = new byte[256];
            _viLutG = new byte[256];
            _viLutB = new byte[256];
        }
        for (int i = 0; i < 256; i++)
        {
            float f = (float)Math.Pow(Math.Max(1, i) / 156f, 0.8);
            _viLutR[i] = (byte)Math.Min(255f, tr * f + 0.5f);
            _viLutG[i] = (byte)Math.Min(255f, tg * f + 0.5f);
            _viLutB[i] = (byte)Math.Min(255f, tb * f + 0.5f);
        }
        int w = bmp.Width, h = bmp.Height;
        float hr2 = hr * hr;
        BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
        try
        {
            byte[] row = new byte[data.Stride];
            int keep = (int)((1f - cover) * 256f);
            int put = 256 - keep;
            for (int y = 0; y < h; y++)
            {
                IntPtr p = data.Scan0 + y * data.Stride;
                Marshal.Copy(p, row, 0, data.Stride);
                float dy = y + 0.5f - hy;
                for (int x = 0; x < w; x++)
                {
                    int o = x * 4;
                    int al = row[o + 3];
                    if (al == 0) continue;
                    if (hr > 0f)
                    {
                        float dx = x + 0.5f - hx;
                        if (dx * dx + dy * dy < hr2) continue;
                    }
                    int pb = row[o], pg = row[o + 1], pr = row[o + 2];
                    int lum = pr * 77 + pg * 150 + pb * 29 >> 8;
                    if (al < 255) lum = Math.Min(255, lum * 255 / al);
                    int nr = _viLutR[lum] * al / 255;
                    int ng = _viLutG[lum] * al / 255;
                    int nb = _viLutB[lum] * al / 255;
                    row[o] = (byte)(pb * keep + nb * put >> 8);
                    row[o + 1] = (byte)(pg * keep + ng * put >> 8);
                    row[o + 2] = (byte)(pr * keep + nr * put >> 8);
                }
                Marshal.Copy(row, 0, p, data.Stride);
            }
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    // in place of Renderer.DrawSearchAreaOnMap (ViPicMap and DrawMap call it before the tint): the heat area in red, or
    // the search circle as before
    internal static void ViSearchArea(Renderer r, Graphics g, ref View V, ref State st)
    {
        if (st.Stars > 0 || _viStarMode != 5 || !ViGtaViTint())
        {
            r.DrawSearchAreaOnMap(g, ref V, ref st);
            return;
        }
        float u, gr;
        V.Ground(st.SearchX, st.SearchY, out u, out gr);
        float sx, sy, k;
        if (!V.Project(u, gr, out sx, out sy, out k)) return;
        float rad = st.SearchRadius * V.S * k;
        if (rad < 2f) return;

        using (SolidBrush b = new SolidBrush(Color.FromArgb(64, 230, 140, 140)))
        {
            g.FillEllipse(b, sx - rad, sy - rad, rad * 2f, rad * 2f);
        }
        using (Pen p = new Pen(Color.FromArgb(150, 206, 84, 96), 1.1f * V.Unit))
        {
            g.DrawEllipse(p, sx - rad, sy - rad, rad * 2f, rad * 2f);
        }
        _viHeatX = sx;
        _viHeatY = sy;
        _viHeatPx = rad;
    }

    // OnTick's UpdateSearchArea: the same, then while ViExtras shows the heat, its area becomes the search area (not
    // the bridge's: ViExtras reads that)
    private void ViUpdateSearchArea()
    {
        UpdateSearchArea();
        if (_viStarMode != 5 || !ViGtaViTint()) return;
        try
        {
            if (Game.Player.Wanted.WantedLevel > 0) return;
            if (_viHeatC == null || _viHeatR == null)
            {
                Type t = _viStarsState != null ? _viStarsState.DeclaringType : null;
                if (t == null) return;
                _viHeatC = t.GetProperty("HeatCentre", BindingFlags.Static | BindingFlags.Public);
                _viHeatR = t.GetProperty("HeatRadius", BindingFlags.Static | BindingFlags.Public);
                if (_viHeatC == null || _viHeatR == null) return;
            }
            Vector3 c = (Vector3)_viHeatC.GetValue(null, null);
            float rad = (float)_viHeatR.GetValue(null, null);
            if (rad <= 0f) return;
            _searchActive = true;
            _searchChasing = false;
            _searchCx = c.X;
            _searchCy = c.Y;
            _searchRadius = rad;
        }
        catch
        {
        }
    }
}
