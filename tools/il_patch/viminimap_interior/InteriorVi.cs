// Stub of ViMinimap's MiniMap class: 3D interiors on the minimap (C7, on 7b5e690e).
//
// Inside one of the game's interiors that ViMap3D has a plan for (ViInteriors.bin.gz: floors, walls, furniture from the
// interior's collision), the minimap draws that floor in the map's style: the floor, walls raised 0.9 m and furniture
// 0.45 m, turning with the map, in VI's greys. The map zooms in on the room: the zoom that fits the floor to about 70% of
// the frame (x2..x4 of the normal zoom) times MiniMap.settings InteriorZoom (percent, default 200: VI's close view, a few
// metres around the player; 50..500). The player moves toward the middle of the frame, both eased over 0.4 s in and out.
// Outside, nothing changes.
//
// Resources: nothing is loaded until the player is in an interior. Then one flat array for the current floor (a few
// thousand floats, built by ViMap3D.Interiors.MinimapPlan); it goes once the zoom has eased out after leaving.
// ViMap3D is found by reflection (looked for again every 5 s while inside); without it, nothing changes.
//
// Added: ViIntAltZoom (OnTick's call to ViAltZoom now goes here: the game-side check), ViIntPicZoom (Render's call to
// ViPicZoom), ViIntFrame (Render's call to ViFrame), ViIntRoutes (DrawMap's call to DrawRoutes: the drawing), ViIntBind,
// ViIntDraw, ViIntProject, ViIntSides, ViIntTop, ViIntOn (MiniMap.settings Interiors=0), ViIntLog
// (ViMinimap.interiors.log next to MiniMap.settings) and the _viInt* fields. Plain code only: no lambdas, LINQ, string switches, field initializers
// or static constructor.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Reflection;
using GTA;
using GTA.Math;
using GTA.Native;

public class MiniMap : Script
{
    // ---- existing in ViMinimap.dll ----
    internal struct State { }

    internal struct View
    {
        public float PW, PH, OX, OY, T, S, C, Sn, Unit, GMin;
        public void Ground(double wx, double wy, out float u, out float g) { u = 0f; g = 0f; }
        public bool Project(float u, float g, out float sx, out float sy, out float k) { sx = 0f; sy = 0f; k = 0f; return false; }
    }

    internal sealed class Renderer
    {
        internal void DrawRoutes(Graphics gm, ref View V, ref State st) { }
        internal Bitmap _mapBmp;
        internal byte[] _cover;
        internal void ApplyMapAlpha() { }
    }
    internal static Color RouteFillC, RouteRimC;
    internal static volatile int ClockFadeMs;
    private static int _vmPeekUntil;

    internal static Color RoofC, WallC, Land;
    private static bool ViAltZoom() { return false; }
    internal static float ViPicZoom(float zoom) { return zoom; }
    internal static void ViFrame(Renderer r, ref State st, ref View V) { }
    internal static void Log(string msg) { }
    private static string _settingsPath;

    // ---- NEW ----
    public static Func<int, float, float, float, float, float[]> _viIntFn;
    public static int _viIntLookAt;
    public static int _viIntId;            // the game's interior id the plan is for (0: none)
    public static int _viIntAskAt;
    public static float _viIntFloorLo, _viIntFloorHi;
    public static volatile float[] _viIntPlan;
    public static volatile bool _viIntIn;
    public static float _viIntEase;
    public static int _viIntTick;
    public static int _viIntLogs;
    public static float[] _viIntSx, _viIntSy, _viIntSl;
    public static float[] _viIntKey, _viIntFace;
    public static int[] _viIntIdx;
    public static PointF[] _viIntQuad;
    public static int _viIntOnAt;
    public static bool _viIntOff;
    public static float _viIntZoomK;          // MiniMap.settings InteriorZoom (percent of the fitted zoom; 0 here = 200)
    public static int _viIntLogN;

    // ---------------------------------------------------------------- game side (OnTick)
    private static bool ViIntAltZoom()
    {
        try
        {
            Ped p = Game.Player.Character;
            int id = ViIntOn() ? Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, p) : 0;
            if (id == 0)
            {
                if (_viIntId != 0) ViIntLog("left interior " + _viIntId);
                _viIntIn = false;
                _viIntId = 0;
            }
            else
            {
                Vector3 pos = p.Position;
                int now = Environment.TickCount;
                bool floorChanged = _viIntPlan != null && (pos.Z < _viIntFloorLo || pos.Z > _viIntFloorHi);
                if ((id != _viIntId || floorChanged) && now - _viIntAskAt >= 0)
                {
                    _viIntAskAt = now + 1000;
                    _viIntId = id;
                    float[] plan = null;
                    if (ViIntBind())
                    {
                        OutputArgument at = new OutputArgument(), hash = new OutputArgument();
                        Function.Call(Hash.GET_INTERIOR_LOCATION_AND_NAMEHASH, id, at, hash);
                        Vector3 ip = at.GetResult<Vector3>();
                        int h = hash.GetResult<int>();
                        plan = _viIntFn(h, ip.X, ip.Y, ip.Z, pos.Z);
                        string line = "interior " + id + " hash " + h.ToString("X8") + " at " + ip.X.ToString("0.00") + "," + ip.Y.ToString("0.00") + "," + ip.Z.ToString("0.00") +
                            ", player " + pos.X.ToString("0.00") + "," + pos.Y.ToString("0.00") + "," + pos.Z.ToString("0.00");
                        if (plan == null) line += ": no plan (not one of ours)";
                        else
                        {
                            float c = (float)Math.Cos(plan[3]), s = (float)Math.Sin(plan[3]), dx = pos.X - plan[0], dy = pos.Y - plan[1];
                            line += ": placement " + plan[0].ToString("0.00") + "," + plan[1].ToString("0.00") + "," + plan[2].ToString("0.00") + " heading " +
                                (plan[3] * 57.29578f).ToString("0.0") + " deg, floor " + (int)plan[5] + " (z " + plan[4].ToString("0.00") + "), player local " +
                                (dx * c + dy * s).ToString("0.00") + "," + (-dx * s + dy * c).ToString("0.00") + "," + (pos.Z - plan[2]).ToString("0.00") + ", " + plan.Length + " values";
                        }
                        ViIntLog(line);
                    }
                    if (plan != null)
                    {
                        float fz = plan[2] + plan[4];
                        _viIntFloorLo = fz - 0.8f;
                        _viIntFloorHi = fz + 3.2f;
                    }
                    // In before the plan: the map thread drops a plan only while In is false (and only the one it saw)
                    if (plan != null) { _viIntIn = true; _viIntPlan = plan; }
                    else { _viIntIn = false; _viIntPlan = null; }
                }
                _viIntIn = _viIntPlan != null;
            }
        }
        catch (Exception e)
        {
            _viIntIn = false;
            if (_viIntLogs < 40) { _viIntLogs++; ViIntLog("interior: " + e.Message); }
        }
        return ViAltZoom();
    }

    // MiniMap.settings Interiors=0 turns the rooms off (read again every 5 s; default on)
    internal static bool ViIntOn()
    {
        int now = Environment.TickCount;
        if (_viIntOnAt != 0 && now - _viIntOnAt < 0) return !_viIntOff;
        _viIntOnAt = (now + 5000) | 1;
        bool off = false; int zk = 200;
        try
        {
            string path = _settingsPath;
            if (path != null && System.IO.File.Exists(path))
            {
                string[] lines = System.IO.File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string t = lines[i].Trim();
                    if (t.StartsWith("Interiors", StringComparison.OrdinalIgnoreCase) && t.IndexOf('=') > 0)
                        off = t.Substring(t.IndexOf('=') + 1).Trim() == "0";
                    if (t.StartsWith("InteriorZoom", StringComparison.OrdinalIgnoreCase) && t.IndexOf('=') > 0)
                    {
                        int v;
                        if (int.TryParse(t.Substring(t.IndexOf('=') + 1).Trim(), out v)) zk = Math.Max(50, Math.Min(500, v));
                    }
                }
            }
        }
        catch (Exception) { }
        _viIntZoomK = zk / 100f;
        if (off != _viIntOff) ViIntLog(off ? "rooms off (MiniMap.settings Interiors=0)" : "rooms on");
        _viIntOff = off;
        return !off;
    }

    // scripts\ViMinimap.interiors.log (ViMinimap's own Log writes nothing); at most 300 lines a session
    internal static void ViIntLog(string msg)
    {
        if (_viIntLogN >= 300) return;
        _viIntLogN++;
        try
        {
            string dir = _settingsPath != null ? System.IO.Path.GetDirectoryName(_settingsPath) : AppDomain.CurrentDomain.BaseDirectory;
            System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "ViMinimap.interiors.log"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + Environment.NewLine);
        }
        catch (Exception) { }
    }

    // ViMap3D.Interiors.MinimapPlan, bound once
    internal static bool ViIntBind()
    {
        if (_viIntFn != null) return true;
        if (Environment.TickCount - _viIntLookAt < 0) return false;
        _viIntLookAt = Environment.TickCount + 5000;
        try
        {
            Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].GetName().Name != "ViMap3D") continue;
                Type t = all[i].GetType("ViMap3D.Interiors", false);
                MethodInfo m = t != null ? t.GetMethod("MinimapPlan", BindingFlags.Public | BindingFlags.Static, null,
                    new Type[] { typeof(int), typeof(float), typeof(float), typeof(float), typeof(float) }, null) : null;
                if (m != null && m.ReturnType == typeof(float[]))
                {
                    _viIntFn = (Func<int, float, float, float, float, float[]>)Delegate.CreateDelegate(typeof(Func<int, float, float, float, float, float[]>), m);
                    ViIntLog("interiors from ViMap3D");
                    return true;
                }
            }
        }
        catch (Exception e) { ViIntLog("interiors: " + e.Message); }
        return false;
    }

    // ---------------------------------------------------------------- the map side (Render, its own thread)
    internal static float ViIntPicZoom(float zoom)
    {
        float z = ViPicZoom(zoom);
        int now = Environment.TickCount;
        float dt = _viIntTick == 0 ? 0f : Math.Max(0f, Math.Min(0.1f, (now - _viIntTick) / 1000f));
        _viIntTick = now | 1;
        float[] plan = _viIntPlan;
        float target = _viIntIn && plan != null ? 1f : 0f;
        if (_viIntEase < target) _viIntEase = Math.Min(target, _viIntEase + dt / 0.4f);
        else if (_viIntEase > target) _viIntEase = Math.Max(target, _viIntEase - dt / 0.4f);
        if (_viIntEase <= 0f)
        {
            if (!_viIntIn && plan != null) System.Threading.Interlocked.CompareExchange(ref _viIntPlan, null, plan);   // eased out: the plan goes, unless a new one just came
            return z;
        }
        if (plan == null) return z;
        float e = _viIntEase * _viIntEase * (3f - 2f * _viIntEase);
        float fit = 0.7f * 113f / Math.Max(4f, plan[6]) / Math.Max(0.01f, z);
        fit = Math.Max(2f, Math.Min(4f, fit)) * (_viIntZoomK > 0f ? _viIntZoomK : 2f);   // VI is close: a few metres around the player
        return z * (1f + (fit - 1f) * e);
    }

    internal static void ViIntFrame(Renderer r, ref State st, ref View V)
    {
        ViFrame(r, ref st, ref V);
        RouteFillC = Color.FromArgb(255, 28, 192, 168); RouteRimC = Color.FromArgb(255, 142, 224, 212);   // #1CC0A8, rim half way to white   // 1:1 #7: VI's teal route (set every frame: ViExtras' MinimapColours sets its own once)
        if (_viIntEase <= 0f || _viIntPlan == null) return;
        float e = _viIntEase * _viIntEase * (3f - 2f * _viIntEase);
        V.OY = V.PH * (0.85f - 0.3f * e);
        V.T = 0.8f / V.OY;
        V.GMin = -0.7f / V.T;
    }

    internal static void ViIntRoutes(Renderer r, Graphics g, ref View V, ref State st)
    {
        float[] plan = _viIntPlan;
        if (plan != null && _viIntEase > 0f)
        {
            try { ViIntDraw(g, ref V, plan); }
            catch (Exception e) { if (_viIntLogs < 40) { _viIntLogs++; ViIntLog("interior draw: " + e.Message); } }
        }
        r.DrawRoutes(g, ref V, ref st);
    }

    internal static void ViIntDraw(Graphics g, ref View V, float[] plan)
    {
        // VI's look (reference frames): a neutral grey floor a little darker than the land outside, low shelves in the
        // floor's grey, thin light walls brighter than the floor, a dark slate around it. Fixed greys: rooms are lit the
        // same by day and night.
        int a = (int)(255f * Math.Min(1f, _viIntEase * 1.5f));
        using (SolidBrush veil = new SolidBrush(Color.FromArgb((int)(245f * _viIntEase), 34, 36, 46)))
            g.FillRectangle(veil, -2f, -2f, V.PW + 4f, V.PH + 4f);
        Color floorC = Color.FromArgb(a, 138, 136, 132), floorEdge = Color.FromArgb(a, 112, 110, 107);
        Color furnTop = Color.FromArgb(a, 128, 126, 122), furnEdge = Color.FromArgb(a, 108, 106, 103);
        Color wallTop = Color.FromArgb(a, 206, 205, 200), wallEdge = Color.FromArgb(a, 150, 149, 145);
        if (_viIntQuad == null) _viIntQuad = new PointF[4];
        // floors, then furniture (0.45 m), then walls (0.9 m); for each raised layer: every seen side, far first, then the tops
        for (int pass = 0; pass < 3; pass++)
        {
            int want = pass == 0 ? 0 : (pass == 1 ? 2 : 1);
            float h = pass == 0 ? 0f : (pass == 1 ? 0.45f : 0.9f);
            int side = pass == 1 ? 104 : 172;          // the sides' grey before shading: shelves darker, walls light
            int nFace = 0;
            for (int step = (pass == 0 ? 1 : 0); step < 2; step++)
            {
                int o = 8, recs = (int)plan[7];
                for (int rec = 0; rec < recs; rec++)
                {
                    int kind = (int)plan[o], rings = (int)plan[o + 2];
                    o += 3;
                    int pts = 0, q = o;
                    for (int ri = 0; ri < rings; ri++) { int n = (int)plan[q]; pts += n; q += 1 + 2 * n; }
                    if (kind == want && ViIntProject(ref V, plan, o, rings, pts, h))
                    {
                        if (step == 0) nFace = ViIntSides(plan, o, rings, nFace);
                        else ViIntTop(g, plan, o, rings, pass == 0 ? floorC : (pass == 1 ? furnTop : wallTop), pass == 0 ? floorEdge : (pass == 1 ? furnEdge : wallEdge));
                    }
                    o = q;
                }
                if (step == 0 && nFace > 0)
                {
                    for (int i = 0; i < nFace; i++) _viIntIdx[i] = i;
                    Array.Sort(_viIntKey, _viIntIdx, 0, nFace);          // key: the side's nearer end (larger screen y); smaller is farther
                    for (int i = 0; i < nFace; i++)
                    {
                        int f = _viIntIdx[i] * 9;
                        for (int v = 0; v < 4; v++) _viIntQuad[v] = new PointF(_viIntFace[f + 2 * v], _viIntFace[f + 2 * v + 1]);
                        int c = (int)(side * _viIntFace[f + 8]);
                        using (SolidBrush b = new SolidBrush(Color.FromArgb(a, c, c, c - 3)))
                            g.FillPolygon(b, _viIntQuad);
                    }
                }
            }
        }
    }

    // Projects one polygon's points (rings at plan[o..]) into _viIntSx/Sy and their lift for height h into _viIntSl.
    internal static bool ViIntProject(ref View V, float[] plan, int o, int rings, int pts, float h)
    {
        if (_viIntSx == null || _viIntSx.Length < pts)
        {
            int cap = Math.Max(pts, 256);
            _viIntSx = new float[cap]; _viIntSy = new float[cap]; _viIntSl = new float[cap];
        }
        float px = plan[0], py = plan[1], c = (float)Math.Cos(plan[3]), s = (float)Math.Sin(plan[3]);
        float lift = h * V.S * 0.8f;            // rooms: near true height (buildings use 0.3), so 0.9 m walls read as walls
        int k = 0, q = o;
        for (int ri = 0; ri < rings; ri++)
        {
            int n = (int)plan[q]; q++;
            for (int i = 0; i < n; i++, k++, q += 2)
            {
                float lx = plan[q], ly = plan[q + 1], u, gg, sx, sy, kk;
                V.Ground(px + lx * c - ly * s, py + lx * s + ly * c, out u, out gg);
                // a point behind the near limit is held on it (its part of the shape lies below the frame): dropping the
                // whole polygon instead lost every floor big enough to reach behind the camera
                if (gg < V.GMin) gg = V.GMin;
                if (!V.Project(u, gg, out sx, out sy, out kk)) return false;
                _viIntSx[k] = sx; _viIntSy[k] = sy; _viIntSl[k] = lift * (kk < 1f ? kk : 1f);
            }
        }
        return true;
    }

    // The projected polygon's sides that face the viewer (outward normal pointing down the screen), into _viIntFace.
    internal static int ViIntSides(float[] plan, int o, int rings, int nFace)
    {
        int k = 0, q = o;
        for (int ri = 0; ri < rings; ri++)
        {
            int n = (int)plan[q]; q += 1 + 2 * n;
            float area = 0f;
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; area += _viIntSx[k + i] * _viIntSy[k + j] - _viIntSx[k + j] * _viIntSy[k + i]; }
            float sign = area > 0f ? 1f : -1f;
            for (int i = 0; i < n; i++)
            {
                int i0 = k + i, i1 = k + (i + 1) % n;
                float dx = _viIntSx[i1] - _viIntSx[i0], dy = _viIntSy[i1] - _viIntSy[i0];
                float ny = -dx * sign, len = (float)Math.Sqrt(dx * dx + dy * dy);
                if (ny <= 0f || len < 0.2f) continue;
                if (_viIntFace == null || _viIntFace.Length < (nFace + 1) * 9)
                {
                    int cap = Math.Max(1024, (nFace + 1) * 2);
                    float[] nf = new float[cap * 9]; if (_viIntFace != null) Array.Copy(_viIntFace, nf, nFace * 9); _viIntFace = nf;
                    float[] nk = new float[cap]; if (_viIntKey != null) Array.Copy(_viIntKey, nk, nFace); _viIntKey = nk;
                    _viIntIdx = new int[cap];
                }
                int f = nFace * 9;
                _viIntFace[f] = _viIntSx[i0]; _viIntFace[f + 1] = _viIntSy[i0];
                _viIntFace[f + 2] = _viIntSx[i1]; _viIntFace[f + 3] = _viIntSy[i1];
                _viIntFace[f + 4] = _viIntSx[i1]; _viIntFace[f + 5] = _viIntSy[i1] - _viIntSl[i1];
                _viIntFace[f + 6] = _viIntSx[i0]; _viIntFace[f + 7] = _viIntSy[i0] - _viIntSl[i0];
                _viIntFace[f + 8] = 0.72f + 0.28f * (ny / len);
                _viIntKey[nFace] = Math.Max(_viIntSy[i0], _viIntSy[i1]);
                nFace++;
            }
            k += n;
        }
        return nFace;
    }

    // The projected polygon's top (holes left open), raised by its lift; an outline for the floor.
    internal static void ViIntTop(Graphics g, float[] plan, int o, int rings, Color fill, Color outline)
    {
        using (GraphicsPath path = new GraphicsPath(FillMode.Alternate))
        {
            int k = 0, q = o;
            for (int ri = 0; ri < rings; ri++)
            {
                int n = (int)plan[q]; q += 1 + 2 * n;
                if (n >= 3)
                {
                    PointF[] ring = new PointF[n];
                    for (int i = 0; i < n; i++) ring[i] = new PointF(_viIntSx[k + i], _viIntSy[k + i] - _viIntSl[k + i]);
                    path.AddPolygon(ring);
                }
                k += n;
            }
            using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
            if (outline.A > 0) using (Pen pen = new Pen(outline, 1f)) g.DrawPath(pen, path);
        }
    }

    public static int _viClkUntil, _viClkAt;
    public static float _viClkA;
    const float ViCornerK = 16f / 13.5f;    // #23: the frame's corner radius 13.5 px -> 16 px (1 unit = 1.5 px)

    // #6: the map's ground at alpha 0.5 (roads and buildings 0.6); was 0.85 / 0.9 (Renderer.ApplyMapAlpha). DrawMap's and
    // ViPicMap's calls to ApplyMapAlpha come here. Icons, the route and the frame stay opaque.
    internal static void ViMapAlpha(Renderer r)
    {
        Bitmap bmp = r._mapBmp;
        byte[] cover = r._cover;
        int width = bmp.Width, height = bmp.Height;
        BitmapData d = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
        try
        {
            byte[] row = new byte[d.Stride];
            const float lo = 0.5f, hi = 0.6f;
            for (int i = 0; i < height; i++)
            {
                IntPtr p = d.Scan0 + i * d.Stride;
                Marshal.Copy(p, row, 0, d.Stride);
                for (int j = 0; j < width; j++)
                {
                    float c = cover != null && cover.Length >= width * height ? cover[i * width + j] / 255f : 0f;
                    float k = lo + (hi - lo) * c;
                    int o = j * 4;
                    row[o] = (byte)(row[o] * k + 0.5f);
                    row[o + 1] = (byte)(row[o + 1] * k + 0.5f);
                    row[o + 2] = (byte)(row[o + 2] * k + 0.5f);
                    row[o + 3] = (byte)(255f * k + 0.5f);
                }
                Marshal.Copy(row, 0, p, d.Stride);
            }
        }
        finally { bmp.UnlockBits(d); }
    }

    // #23: Render's, DrawWantedTint's and EdgePoint's rounded frame with the larger radius
    internal static GraphicsPath ViRounded(float x, float y, float w, float h, float r)
    {
        r *= ViCornerK;
        GraphicsPath path = new GraphicsPath();
        float n = Math.Min(r * 2f, Math.Min(w, h));
        path.AddArc(x, y, n, n, 180f, 90f);
        path.AddArc(x + w - n, y, n, n, 270f, 90f);
        path.AddArc(x + w - n, y + h - n, n, n, 0f, 90f);
        path.AddArc(x, y + h - n, n, n, 90f, 90f);
        path.CloseFigure();
        return path;
    }

    internal static float ViRoundedSdf(float x, float y, float pw, float ph, float r)
    {
        r *= ViCornerK;
        float a = Math.Abs(x - pw * 0.5f) - (pw * 0.5f - r);
        float b = Math.Abs(y - ph * 0.5f) - (ph * 0.5f - r);
        float a0 = Math.Max(a, 0f), b0 = Math.Max(b, 0f);
        return (float)Math.Sqrt(a0 * a0 + b0 * b0) + Math.Min(Math.Max(a, b), 0f) - r;
    }

    // #15: the clock only on the HUD peek (INPUT_MULTIPLAYER_INFO held: Z / d-pad down, as ViPicTick's peek), eased in
    // and out over ClockFadeMs, held 2.5 s after the key is let go; no longer every half hour.
    private float ClockFade(int hour, int minute)
    {
        int now = Environment.TickCount;
        bool held = false;
        try { held = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 20) || Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, 20); }
        catch (Exception) { }
        if (held) _viClkUntil = now + 2500;
        bool on = _viClkUntil - now > 0 || _vmPeekUntil - now > 0;
        float dt = _viClkAt == 0 ? 0f : Math.Max(0f, Math.Min(0.25f, (now - _viClkAt) / 1000f));
        _viClkAt = now | 1;
        float step = dt * 1000f / Math.Max(1, ClockFadeMs);
        _viClkA = on ? Math.Min(1f, _viClkA + step) : Math.Max(0f, _viClkA - step);
        return _viClkA;
    }

    // #20: the wanted tint more muted (VI's pursuit red and told blue sampled over its map, rec1 f_060-f_100); was
    // (169,47,56) and (21,86,200). To be re-measured in game now that the map is at alpha 0.5 (#6).
    internal static void ViModeRgb(int mode, out float r, out float g, out float b)
    {
        switch (mode)
        {
            case 2: r = 150f; g = 66f; b = 80f; break;
            case 3: r = 184f; g = 188f; b = 192f; break;
            case 4: r = 128f; g = 108f; b = 114f; break;
            default: r = 60f; g = 100f; b = 166f; break;
        }
    }
}
