// GTA6Hud chain step 69 (2026-12-03, on 0c4aa7af = step 68): the 2D pause map's middle level (C7 (b),
// build\c7_zoom\staged_mid\ZDRAW_MID_SPEC.md). Between zoom 3 and 6 the map drew the hd tiles (4 px a map unit) blown
// up to 2x ("super low res" at zoom 5.73). A middle level of 128-unit tiles at 7.875 px a unit now fills that band.
//
// The art (vihudfonts pack): vix_mm_<ty>_<tx> (m_<ty>_<tx>, day) and vix_mmn_<ty>_<tx> (mn_<ty>_<tx>, night), 1024 px
// with an 8 px gutter, drawn UV-cropped 8/1024 .. 1016/1024 like the cells. Tile (ty, tx) covers map units
// 128tx .. 128tx+128, 128ty .. 128ty+128; ty 0..11 north to south, tx 0..7 west to east; hd tile (r, col) holds
// ty = 4r+i, tx = 4col+j. Mids lists where the pack has one.
//
// Changes to step 30 (ViMapZoom.cs); ZOn, ZCells, ZWant and ZSweep are replaced whole:
//  - The middle level fades in from zoom 3 (MidOn) to 3.5 (MidFull) over the hd tile, day and night as the cells.
//    Painter's order: hd day, hd night, mid day, mid night, cell day, cell night.
//  - From the cells' ZoomFull on, a middle tile whose four cells are all in the pack isn't asked for (they cover it),
//    unless the cells' family has been given up this opening.
//  - The cells now fade 5.5 .. 6.0 (ZoomFull 6.5 -> 6.0): the middle level is sharp up to 6.
//  - Cap 32 -> 48 dictionaries held (worst daytime view ~41).
//  - "None loaded" is per family (vix_mm_, vix_mmn_, vix_mz_, vix_mzn_): an 8 s failure with no load in its family
//    stops only that family until the next opening (marker "*" + family in _vzBad). A pack without the middle level
//    keeps its cells, and the other way round.
//  - [PauseMap] ZoomDetail = False turns the middle level off too. The 1 s let-go, the 8 s give-up and the hand-back
//    on close are as before.
// Plain code only: no lambdas, LINQ, iterators, field initializers, array initializers of numbers or static constructor.
using System;
using System.Drawing;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViMapMid
{
    public static bool _viMapMidDone;

    // 12 rows (ty) of 8 (tx): '1' where the pack has the middle tile (build\c7_zoom\mid.py list)
    const string Mids =
        "00000000" + "00010000" + "00000000" + "00000100" + "00000110" + "00000000" +
        "00110010" + "01111000" + "00111000" + "00111000" + "00111000" + "00000000";

    // 24 rows (cy) of 16 (cx): step 30's cells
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

    const int Cap = 48;
    const float MidOn = 3f;
    const float MidFull = 3.5f;
    const float ZoomOn = 5.5f;
    const float ZoomFull = 6f;
    const float CellU0 = 8f / 1024f, CellU1 = 1016f / 1024f;

    public static int[] _vmLoads;     // loads this opening per family: 0 vix_mm_, 1 vix_mmn_, 2 vix_mz_, 3 vix_mzn_
    public static bool[] _vmGone;     // family given up this opening

    static int VmFam(string dict)
    {
        if (dict.StartsWith("vix_mmn_", StringComparison.Ordinal)) return 1;
        if (dict.StartsWith("vix_mm_", StringComparison.Ordinal)) return 0;
        if (dict.StartsWith("vix_mzn_", StringComparison.Ordinal)) return 3;
        return 2;
    }

    static string VmFamName(int f)
    {
        return f == 0 ? "vix_mm_" : f == 1 ? "vix_mmn_" : f == 3 ? "vix_mzn_" : "vix_mz_";
    }

    public static bool GTA6Hud__ZOn(H hud)
    {
        if (H._vzMode == 0)
        {
            H._vzMode = 1;
            try { if (!hud.Settings.GetValue<bool>("PauseMap", "ZoomDetail", true)) H._vzMode = 2; }
            catch (Exception) { }
            if (H._vzName == null)
            {
                H._vzName = new System.Collections.Generic.List<string>();
                H._vzSeen = new System.Collections.Generic.List<int>();
                H._vzAsk = new System.Collections.Generic.List<int>();
                H._vzFirst = new System.Collections.Generic.List<int>();
                H._vzBad = new System.Collections.Generic.List<string>();
                H._vzWant = new System.Collections.Generic.List<string>();
                H._vzDist = new System.Collections.Generic.List<float>();
            }
            // a new opening (the close hook sets _vzMode back to 0 and clears _vzBad)
            _vmLoads = new int[4];
            _vmGone = new bool[4];
        }
        return H._vzMode == 1;
    }

    public static void GTA6Hud__ZCells(H hud, int r, int col, float x, float y, float w, Color c, float n, int now)
    {
        _viMapMidDone = true;
        if (!H.ZOn(hud)) return;
        int frame = Game.FrameCount;
        if (frame != H._vzFrame)
        {
            H._vzFrame = frame;
            H.ZSweep(now);
        }
        float s = (w - 0.5f) / 512f;     // the map draws its tiles 0.5 px over size
        if (s < MidOn) return;
        float cw = GTA6Hud.Lay.CanvasWidth;
        bool needDay = n < 0.999f, needNight = n > 0.001f;

        // ---- the middle level
        float mf = Math.Min(1f, (s - MidOn) / (MidFull - MidOn));
        Color md = Color.FromArgb((int)Math.Round(c.A * mf), c.R, c.G, c.B);
        Color mn = Color.FromArgb((int)Math.Round(c.A * mf * Math.Min(1f, n)), c.R, c.G, c.B);
        float msz = 128f * s;
        bool cellsUsable = (!needDay || !_vmGone[2]) && (!needNight || !_vmGone[3]);
        for (int i = 0; i < 4; i++)
        {
            float y0 = y + i * msz;
            if (y0 > 1080f || y0 + msz < 0f) continue;
            for (int j = 0; j < 4; j++)
            {
                float x0 = x + j * msz;
                if (x0 > cw || x0 + msz < 0f) continue;
                int gy = r * 4 + i, gx = col * 4 + j;
                if (gy < 0 || gy > 11 || gx < 0 || gx > 7) continue;
                if (Mids[gy * 8 + gx] != '1') continue;
                if (s >= ZoomFull && cellsUsable)
                {
                    int b = gy * 32 + gx * 2;
                    if (Cells[b] == '1' && Cells[b + 1] == '1' && Cells[b + 16] == '1' && Cells[b + 17] == '1') continue;
                }
                string rc = gy.ToString() + "_" + gx.ToString();
                float dx = x0 + msz * 0.5f - cw * 0.5f, dy = y0 + msz * 0.5f - 540f;
                float d = dx * dx + dy * dy;
                bool ok = true;
                if (needDay) ok &= H.ZWant("vix_mm_" + rc, d);
                if (needNight) ok &= H.ZWant("vix_mmn_" + rc, d);
                if (!ok) continue;
                if (needDay) H.ZSprite("vix_mm_" + rc, "m_" + rc, x0, y0, msz + 0.5f, msz + 0.5f, md, 0f, CellU0, CellU1);
                if (needNight) H.ZSprite("vix_mmn_" + rc, "mn_" + rc, x0, y0, msz + 0.5f, msz + 0.5f, mn, 0f, CellU0, CellU1);
            }
        }

        // ---- the cells (step 30's, fading 5.5 .. 6.0)
        if (s < ZoomOn) return;
        float fade = Math.Min(1f, (s - ZoomOn) / (ZoomFull - ZoomOn));
        float size = 64f * s;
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
                if (gy < 0 || gy > 23 || gx < 0 || gx > 15) continue;
                if (Cells[gy * 16 + gx] != '1') continue;
                string rc = gy.ToString() + "_" + gx.ToString();
                float dx = cx0 + size * 0.5f - cw * 0.5f, dy = cy0 + size * 0.5f - 540f;
                float d = dx * dx + dy * dy;
                bool ok = true;
                if (needDay) ok &= H.ZWant("vix_mz_" + rc, d);
                if (needNight) ok &= H.ZWant("vix_mzn_" + rc, d);
                if (!ok) continue;
                if (needDay) H.ZSprite("vix_mz_" + rc, "z_" + rc, cx0, cy0, size + 0.5f, size + 0.5f, cd, 0f, CellU0, CellU1);
                if (needNight) H.ZSprite("vix_mzn_" + rc, "zn_" + rc, cx0, cy0, size + 0.5f, size + 0.5f, cn, 0f, CellU0, CellU1);
            }
        }
    }

    // wanted this frame; true when it's held and loaded
    public static bool GTA6Hud__ZWant(string dict, float d)
    {
        if (_vmGone != null && _vmGone[VmFam(dict)]) return false;
        if (H._vzBad.Count > 0 && H._vzBad.Contains(dict)) return false;
        H._vzWant.Add(dict);
        H._vzDist.Add(d);
        int k = H._vzName.IndexOf(dict);
        return k >= 0 && Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, dict);
    }

    // once a frame: last frame's wanted, nearest first, up to Cap held; let go of what wasn't wanted for a second
    public static void GTA6Hud__ZSweep(int now)
    {
        if (_vmLoads == null) { _vmLoads = new int[4]; _vmGone = new bool[4]; }
        int m = H._vzWant.Count;
        for (int a = 1; a < m; a++)       // insertion sort by distance (a few dozen at most)
        {
            float dk = H._vzDist[a];
            string nk = H._vzWant[a];
            int b = a - 1;
            while (b >= 0 && H._vzDist[b] > dk)
            {
                H._vzDist[b + 1] = H._vzDist[b];
                H._vzWant[b + 1] = H._vzWant[b];
                b--;
            }
            H._vzDist[b + 1] = dk;
            H._vzWant[b + 1] = nk;
        }
        int ranked = 0;
        for (int a = 0; a < m && ranked < Cap; a++)
        {
            string dict = H._vzWant[a];
            int k = H._vzName.IndexOf(dict);
            if (k >= 0)
            {
                H._vzSeen[k] = now;
                ranked++;
                continue;
            }
            ranked++;
            if (H._vzName.Count >= Cap) continue;   // room comes when an old one is let go
            Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, dict, false);
            H._vzName.Add(dict); H._vzSeen.Add(now); H._vzAsk.Add(now); H._vzFirst.Add(now);
        }
        H._vzWant.Clear();
        H._vzDist.Clear();
        for (int k = H._vzName.Count - 1; k >= 0; k--)
        {
            string dict = H._vzName[k];
            if (now - H._vzSeen[k] > 1000)
            {
                H.ZDrop(k);
                continue;
            }
            if (H._vzFirst[k] != 0)
            {
                int f = VmFam(dict);
                if (Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, dict))
                {
                    H._vzFirst[k] = 0;
                    H._vzLoads++;
                    _vmLoads[f]++;
                }
                else if (now - H._vzFirst[k] > 8000)
                {
                    if (_vmLoads[f] == 0 && !_vmGone[f])
                    {
                        _vmGone[f] = true;   // none of this family loaded: not in the pack; stop asking until the next opening
                        H._vzBad.Insert(0, "*" + VmFamName(f));
                        H.ZLog("didn't load in 8 s: " + dict + " (none of " + VmFamName(f) + " loaded: not in the installed pack?)");
                    }
                    else H.ZLog("didn't load in 8 s: " + dict);
                    H._vzBad.Add(dict);
                    H._vzFails++;
                    H.ZDrop(k);
                }
                else if (now - H._vzAsk[k] > 1000)
                {
                    H._vzAsk[k] = now;
                    Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, dict, false);
                }
            }
        }
        if (H._vzName.Count > H._vzMost) H._vzMost = H._vzName.Count;
    }
}
