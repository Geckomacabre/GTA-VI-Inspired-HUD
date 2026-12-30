// GTA6Hud chain step 25, on 3bc82f4e (2026-12-02): the pause map's high-detail tiles (C7, "the pause map is pixelated").
//
// The pause map's tiles are 1 px per map unit (m_) and 2 px (d_, drawn over them from zoom 1.15), and it zooms to 14x. Two
// new dictionaries hold the map at 4 px per unit (2048 px per 512-unit tile): vix_maphd (h_<row>_<col>, day) and
// vix_maphdn (hn_<row>_<col>, night), in the vihudfonts pack; tools\render\pausemap_hd.py makes them, build\c7_study\TILE_SPEC.md
// is their spec. Where the map asks for a d_ tile this draws h_ at the same rectangle and alpha, and the night one over it by the
// same day/night blend the night tiles use (ViMapNightF). If a dictionary hasn't loaded yet (or isn't in the install), or
// GTA6Hud.ini [PauseMap] Map3D = False, the old tiles are drawn exactly as before.
//
// The dictionaries are asked for when the map first draws a detail tile and handed back when the pause menu closes.
//
// Changed: ViMapTex (wrapped, the original kept as ViMapTexCore) and ClosePauseMenu (wrapped, ClosePauseMenuCore).
// Copied in by ..\patcher. Plain code only: no lambdas, LINQ, iterators, field initializers or static constructor.
using System;
using System.Drawing;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViMapHd
{
    static bool _viMapHdDone;   // the patcher's marker
    static int _mode;           // 0 not read yet, 1 on, 2 off (read again after each close)
    static int _askAt;
    static bool _askedDay, _askedNight;

    // ---------------------------------------------------------------- the tile
    public static void ViCore__ViMapTex(H hud, string tex, float x, float y, float w, float h, Color c, float rot) { }

    public static void GTA6Hud__ViMapTex(H hud, string tex, float x, float y, float w, float h, Color c, float rot)
    {
        _viMapHdDone = true;
        if (tex != null && tex.Length == 5 && tex[0] == 'd' && tex[1] == '_' && HdOn(hud))
        {
            if (HdDraw(hud, tex[2] - '0', tex[4] - '0', x, y, w, h, c, rot)) return;
        }
        ViCore__ViMapTex(hud, tex, x, y, w, h, c, rot);
    }

    static bool HdOn(H hud)
    {
        if (_mode == 0)
        {
            _mode = 1;
            try { if (!hud.Settings.GetValue<bool>("PauseMap", "Map3D", true)) _mode = 2; }
            catch (Exception) { }
        }
        return _mode == 1;
    }

    static bool HdDraw(H hud, int r, int col, float x, float y, float w, float h, Color c, float rot)
    {
        if (r < 0 || r > 2 || col < 0 || col > 1) return false;
        float n = hud.ViMapNightF();
        bool needNight = n > 0.001f;
        int now = Environment.TickCount;
        if (_askAt == 0 || now - _askAt > 1000)
        {
            _askAt = now;
            Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, "vix_maphd", false);
            _askedDay = true;
            if (needNight)
            {
                Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, "vix_maphdn", false);
                _askedNight = true;
            }
        }
        if (!Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vix_maphd")) return false;
        if (needNight && !Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vix_maphdn")) return false;
        string rc = r.ToString() + "_" + col.ToString();
        if (n < 0.999f) HdSprite("vix_maphd", "h_" + rc, x, y, w, h, c, rot);
        if (needNight)
        {
            Color c2 = Color.FromArgb((int)Math.Round((float)c.A * Math.Min(1f, n)), c.R, c.G, c.B);
            HdSprite("vix_maphdn", "hn_" + rc, x, y, w, h, c2, rot);
        }
        return true;
    }

    static void HdSprite(string dict, string name, float x, float y, float w, float h, Color c, float rot)
    {
        GTA6Hud.UiFx.Box(ref x, ref y, ref w, ref h);
        c = GTA6Hud.UiFx.Col(c);
        if (GTA6Hud.Scene.On)
        {
            GTA6Hud.Scene.Tex(dict, name, x, y, w, h, c, rot, false);
            return;
        }
        float cw = GTA6Hud.Lay.CanvasWidth;
        Function.Call(Hash.DRAW_SPRITE, dict, name, (x + w * 0.5f) / cw, (y + h * 0.5f) / 1080f, w / cw, h / 1080f, rot,
            (int)c.R, (int)c.G, (int)c.B, (int)c.A, false);
    }

    // ---------------------------------------------------------------- handing the dictionaries back
    public static void ViCore__ClosePauseMenu(H hud, bool sound) { }

    public static void GTA6Hud__ClosePauseMenu(H hud, bool sound)
    {
        ViCore__ClosePauseMenu(hud, sound);
        _mode = 0;
        _askAt = 0;
        if (_askedDay)
        {
            Function.Call(Hash.SET_STREAMED_TEXTURE_DICT_AS_NO_LONGER_NEEDED, "vix_maphd");
            _askedDay = false;
        }
        if (_askedNight)
        {
            Function.Call(Hash.SET_STREAMED_TEXTURE_DICT_AS_NO_LONGER_NEEDED, "vix_maphdn");
            _askedNight = false;
        }
    }
}
