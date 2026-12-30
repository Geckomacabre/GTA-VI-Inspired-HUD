// GTA6Hud chain step 30, on 106b4c5a (2026-12-02; -> b8bf24ad): the pause map's seams and its zoom detail (C7 part 1).
//
// (a) Seams. The high-detail tiles (step 25, h_/hn_ in vix_maphd / vix_maphdn) showed a thin line at every tile edge when
// zoomed in: the sprite is sampled with wrap addressing and bilinear filtering, so the last texel row blends with the
// opposite edge of the same tile (the sea on the outer tiles). The tiles in the pack now carry a 2-unit gutter (tile r,c
// covers map units 512c-2 .. 512c+514, 2048 px) and are drawn UV-cropped to their own 512 units (2/516 .. 514/516), so the
// filter only ever reads the neighbour's real pixels.
//
// (b) Zoom detail. The city is also in 64 x 64-unit cells at 15.75 px per unit (1024 px each, 8 px gutter, drawn UV-cropped
// 8/1024 .. 1016/1024), one dictionary per cell and palette: vix_mz_<cy>_<cx> (z_<cy>_<cx>, day) and vix_mzn_<cy>_<cx>
// (zn_<cy>_<cx>, night), cy 0..23 north to south, cx 0..15 west to east, only where the city is (Cells below). From map
// zoom 5.5 (fully in at 6.5) the cells on screen are asked for, nearest the middle first, at most Cap dictionaries held;
// a cell drawn when both its palettes the blend needs are loaded. Cells off screen for a second, all cells when zoomed
// out, and everything when the pause menu closes are handed back. A cell that doesn't load in 8 s isn't asked again
// until the map is opened again; if none has loaded when one fails (a pack without cells), none is asked again. GTA6Hud.ini [PauseMap] ZoomDetail = False turns (b) off.
//
// GTA6Hud.mapzoom.log: one line per map opening that used the cells (most held, loads, failures).
//
// Changed: HdDraw (step 25's, replaced) and ClosePauseMenuCore (wrapped, the original kept as ClosePauseMenuCoreCore).
// Plain code only: no lambdas, LINQ, iterators, field initializers, array initializers of numbers or static constructor.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViMapZoom
{
    public static bool _viMapZoomDone;   // the patcher's marker

    // 24 rows (cy) of 16 (cx): '1' where the pack has the cell (build\c7_zoom\cells.py list)
    const string Cells =
        "0000000000000000" +
        "0000000000000000" +
        "0000000000000000" +
        "0000001100000000" +
        "0000000000000000" +
        "0000000000000000" +
        "0000000000110000" +
        "0000000000000000" +
        "0000000000100100" +
        "0000000000000000" +
        "0000000000000000" +
        "0000000000000000" +
        "0000000000001000" +
        "0000011100000000" +
        "0001111111000000" +
        "0000111111000000" +
        "0000111111000000" +
        "0000011111000000" +
        "0000011111000000" +
        "0000011111000000" +
        "0000010111000000" +
        "0000010000000000" +
        "0000000000000000" +
        "0000000000000000";

    const int Cap = 32;              // dictionaries held at once (~0.7 MB each)
    const float ZoomOn = 5.5f;       // map zoom (screen px per map unit at 1080) where the cells start to show
    const float ZoomFull = 6.5f;
    const float BaseU0 = 2f / 516f, BaseU1 = 514f / 516f;
    const float CellU0 = 8f / 1024f, CellU1 = 1016f / 1024f;

    public static int _vzMode;               // 0 not read yet, 1 on, 2 off (read again after each close)
    public static int _vzFrame;
    public static List<string> _vzName;      // held: dictionary, last wanted, last asked, first asked
    public static List<int> _vzSeen, _vzAsk, _vzFirst;
    public static List<string> _vzBad;       // didn't load: not asked again until the next opening
    public static List<string> _vzWant;      // this frame's wanted, with distance from the middle
    public static List<float> _vzDist;
    public static int _vzMost, _vzLoads, _vzFails;

    // ---------------------------------------------------------------- the tile (replaces step 25's HdDraw)
    public static bool GTA6Hud__HdDraw(H hud, int r, int col, float x, float y, float w, float h, Color c, float rot)
    {
        _viMapZoomDone = true;
        if (r < 0 || r > 2 || col < 0 || col > 1) return false;
        float n = hud.ViMapNightF();
        bool needNight = n > 0.001f;
        int now = Environment.TickCount;
        if (H._askAt == 0 || now - H._askAt > 1000)
        {
            H._askAt = now;
            Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, "vix_maphd", false);
            H._askedDay = true;
            if (needNight)
            {
                Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, "vix_maphdn", false);
                H._askedNight = true;
            }
        }
        if (!Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vix_maphd")) return false;
        if (needNight && !Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vix_maphdn")) return false;
        string rc = r.ToString() + "_" + col.ToString();
        if (n < 0.999f) ZSprite("vix_maphd", "h_" + rc, x, y, w, h, c, rot, BaseU0, BaseU1);
        Color c2 = Color.FromArgb((int)Math.Round((float)c.A * Math.Min(1f, n)), c.R, c.G, c.B);
        if (needNight) ZSprite("vix_maphdn", "hn_" + rc, x, y, w, h, c2, rot, BaseU0, BaseU1);
        ZCells(hud, r, col, x, y, w, c, n, now);
        return true;
    }

    static void ZSprite(string dict, string name, float x, float y, float w, float h, Color c, float rot, float u0, float u1)
    {
        GTA6Hud.UiFx.Box(ref x, ref y, ref w, ref h);
        c = GTA6Hud.UiFx.Col(c);
        if (GTA6Hud.Scene.On)
        {
            GTA6Hud.Scene.Uv(dict, name, x, y, w, h, c, rot, u0, u0, u1, u1, false);
            return;
        }
        float cw = GTA6Hud.Lay.CanvasWidth;
        H.ViNative(Hash.DRAW_SPRITE_ARX_WITH_UV, new InputArgument[] { dict, name, (x + w * 0.5f) / cw, (y + h * 0.5f) / 1080f,
            w / cw, h / 1080f, u0, u0, u1, u1, rot, (int)c.R, (int)c.G, (int)c.B, (int)c.A, false });
    }

    // ---------------------------------------------------------------- the zoom cells
    static bool ZOn(H hud)
    {
        if (_vzMode == 0)
        {
            _vzMode = 1;
            try { if (!hud.Settings.GetValue<bool>("PauseMap", "ZoomDetail", true)) _vzMode = 2; }
            catch (Exception) { }
            if (_vzName == null)
            {
                _vzName = new List<string>(); _vzSeen = new List<int>(); _vzAsk = new List<int>(); _vzFirst = new List<int>();
                _vzBad = new List<string>(); _vzWant = new List<string>(); _vzDist = new List<float>();
            }
        }
        return _vzMode == 1;
    }

    static void ZCells(H hud, int r, int col, float x, float y, float w, Color c, float n, int now)
    {
        if (!ZOn(hud)) return;
        int frame = Game.FrameCount;
        if (frame != _vzFrame)
        {
            _vzFrame = frame;
            ZSweep(now);
        }
        float s = (w - 0.5f) / 512f;     // the map draws its tiles 0.5 px over size
        if (s < ZoomOn) return;
        float fade = Math.Min(1f, (s - ZoomOn) / (ZoomFull - ZoomOn));
        float cw = GTA6Hud.Lay.CanvasWidth;
        float size = 64f * s;
        bool needDay = n < 0.999f, needNight = n > 0.001f;
        Color cd = Color.FromArgb((int)Math.Round(c.A * fade), c.R, c.G, c.B);
        Color cn = Color.FromArgb((int)Math.Round(c.A * fade * Math.Min(1f, n)), c.R, c.G, c.B);
        for (int i = 0; i < 8; i++)
        {
            float cy0 = y + i * size;
            if (cy0 > 1080f || cy0 + size < 0f) continue;
            for (int j = 0; j < 8; j++)
            {
                float cx0 = x + j * size;
                if (cx0 > cw || cx0 + size < 0f) continue;
                int gy = r * 8 + i, gx = col * 8 + j;
                if (Cells[gy * 16 + gx] != '1') continue;
                string rc = gy.ToString() + "_" + gx.ToString();
                float dx = cx0 + size * 0.5f - cw * 0.5f, dy = cy0 + size * 0.5f - 540f;
                float d = dx * dx + dy * dy;
                bool ok = true;
                if (needDay) ok &= ZWant("vix_mz_" + rc, d);
                if (needNight) ok &= ZWant("vix_mzn_" + rc, d);
                if (!ok) continue;
                if (needDay) ZSprite("vix_mz_" + rc, "z_" + rc, cx0, cy0, size + 0.5f, size + 0.5f, cd, 0f, CellU0, CellU1);
                if (needNight) ZSprite("vix_mzn_" + rc, "zn_" + rc, cx0, cy0, size + 0.5f, size + 0.5f, cn, 0f, CellU0, CellU1);
            }
        }
    }

    // wanted this frame; true when it's held and loaded
    static bool ZWant(string dict, float d)
    {
        if (_vzBad.Count > 0 && (_vzBad[0] == "*" || _vzBad.Contains(dict))) return false;
        _vzWant.Add(dict);
        _vzDist.Add(d);
        int k = _vzName.IndexOf(dict);
        return k >= 0 && Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, dict);
    }

    // once a frame: last frame's wanted, nearest first, up to Cap held; let go of what wasn't wanted for a second
    static void ZSweep(int now)
    {
        int m = _vzWant.Count;
        for (int a = 1; a < m; a++)       // insertion sort by distance (a few dozen at most)
        {
            float dk = _vzDist[a];
            string nk = _vzWant[a];
            int b = a - 1;
            while (b >= 0 && _vzDist[b] > dk)
            {
                _vzDist[b + 1] = _vzDist[b];
                _vzWant[b + 1] = _vzWant[b];
                b--;
            }
            _vzDist[b + 1] = dk;
            _vzWant[b + 1] = nk;
        }
        int ranked = 0;
        for (int a = 0; a < m && ranked < Cap; a++)
        {
            string dict = _vzWant[a];
            int k = _vzName.IndexOf(dict);
            if (k >= 0)
            {
                _vzSeen[k] = now;
                ranked++;
                continue;
            }
            ranked++;
            if (_vzName.Count >= Cap) continue;   // room comes when an old one is let go
            Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, dict, false);
            _vzName.Add(dict); _vzSeen.Add(now); _vzAsk.Add(now); _vzFirst.Add(now);
        }
        _vzWant.Clear();
        _vzDist.Clear();
        for (int k = _vzName.Count - 1; k >= 0; k--)
        {
            string dict = _vzName[k];
            if (now - _vzSeen[k] > 1000)
            {
                ZDrop(k);
                continue;
            }
            if (_vzFirst[k] != 0)
            {
                if (Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, dict))
                {
                    _vzFirst[k] = 0;
                    _vzLoads++;
                }
                else if (now - _vzFirst[k] > 8000)
                {
                    if (_vzLoads == 0)
                    {
                        _vzBad.Insert(0, "*");   // none loaded: the pack has no cells; stop asking until the next opening
                        ZLog("didn't load in 8 s: " + dict + " (none loaded yet: no zoom cells in the installed pack?)");
                    }
                    else ZLog("didn't load in 8 s: " + dict);
                    _vzBad.Add(dict);
                    _vzFails++;
                    ZDrop(k);
                }
                else if (now - _vzAsk[k] > 1000)
                {
                    _vzAsk[k] = now;
                    Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, dict, false);
                }
            }
        }
        if (_vzName.Count > _vzMost) _vzMost = _vzName.Count;
    }

    static void ZDrop(int k)
    {
        Function.Call(Hash.SET_STREAMED_TEXTURE_DICT_AS_NO_LONGER_NEEDED, _vzName[k]);
        _vzName.RemoveAt(k); _vzSeen.RemoveAt(k); _vzAsk.RemoveAt(k); _vzFirst.RemoveAt(k);
    }

    // ---------------------------------------------------------------- handing everything back
    public static void ViCore__ClosePauseMenuCore(H hud, bool sound) { }

    public static void GTA6Hud__ClosePauseMenuCore(H hud, bool sound)
    {
        ViCore__ClosePauseMenuCore(hud, sound);
        if (_vzName != null)
        {
            if (_vzMost > 0) ZLog("map closed: most cells held " + _vzMost + ", loaded " + _vzLoads + ", failed " + _vzFails);
            for (int k = _vzName.Count - 1; k >= 0; k--) ZDrop(k);
            _vzBad.Clear();
            _vzWant.Clear();
            _vzDist.Clear();
        }
        _vzMode = 0;
        _vzMost = 0; _vzLoads = 0; _vzFails = 0;
    }

    static void ZLog(string s)
    {
        try { File.AppendAllText(Path.Combine(Path.GetDirectoryName(typeof(H).Assembly.Location), "GTA6Hud.mapzoom.log"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + Environment.NewLine); }
        catch (Exception) { }
    }
}
