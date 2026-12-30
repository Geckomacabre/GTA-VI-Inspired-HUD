

using System;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViVi303
{
    static bool _viVi303Done;   // the patcher's marker
    public static int ViShelfHoldUntil;   // set by ViExtras (Vending), read here
    static bool _viInLegend;
    static int _viPmfAsked;
    public static string ViProfileTier;   // set by ViExtras (Switcher)
    public static string ViProfileFace;

    public static bool GTA6Hud__UpdateShelfPurchases(H hud, Ped player)
    {
        _viVi303Done = true;
        if (H.ViCfClerkWins(hud, player))
        {
            hud._shelfTarget = -1;
            hud._worldItemHold = 0f;
            return false;
        }
        int now = Game.GameTime;
        if (now < ViShelfHoldUntil && ViShelfHoldUntil - now <= 2000 && ViAtDrinkShelf(hud, player))
        {
            hud._shelfTarget = -1;
            hud._worldItemHold = 0f;
            return false;
        }
        return hud.UpdateShelfPurchasesCore(player);
    }

    static bool ViAtDrinkShelf(H hud, Ped player)
    {
        int n = hud.FindShelfSpot(player);
        if (n < 0 || n >= H.ShelfSpots.Length) return false;
        int item = H.ShelfSpots[n].Item;
        return item == 2 || item == 7 || item == 8 || item == 16;
    }

    public static void GTA6Hud__DrawLegend(H hud, GTA6Hud.PauseLayout.Frame f, float a)
    {
        _viInLegend = true;
        ViCore__DrawLegend(hud, f, a);
        _viInLegend = false;
    }

    public static void ViCore__DrawLegend(H hud, GTA6Hud.PauseLayout.Frame f, float a) { }

    public static bool GTA6Hud__PmIcon(H hud, string key, float cx, float cy, float size, System.Drawing.Color c, float rot)
    {
        if (_viInLegend && key != null && key.Length > 2 && key[0] == 'B' && key[1] == ':')
        {
            int sprite;
            if (int.TryParse(key.Substring(2), out sprite) && ViHasFilter(sprite) && ViPmfReady())
            {
                ViTex("vix_pmfilter", "pmf_" + sprite, cx - size * 0.5f, cy - size * 0.5f, size, size, c, rot);
                return true;
            }
        }
        return ViCore__PmIcon(hud, key, cx, cy, size, c, rot);
    }

    public static bool ViCore__PmIcon(H hud, string key, float cx, float cy, float size, System.Drawing.Color c, float rot) { return false; }

    // The INDEX kinds (GTA6Hud's LegendKinds) that have a GTA VI filter icon: tools\render\vi_pmfilter_art.py's table.
    static bool ViHasFilter(int sprite)
    {
        switch (sprite)
        {
            case 40: case 374: case 500: case 617: case 677: case 140: case 52: case 361: case 73: case 71: case 75:
            case 110: case 72: case 93: case 121: case 357: case 50: case 309: case 109: case 122: case 266: case 356:
            case 377: case 90:
                return true;
        }
        return false;
    }

    static bool ViPmfReady()
    {
        if (Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vix_pmfilter")) return true;
        int now = Game.GameTime;
        if (now >= _viPmfAsked || now < _viPmfAsked - 2000)
        {
            _viPmfAsked = now + 500;
            Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, "vix_pmfilter", false);
        }
        return false;
    }

    public static void GTA6Hud__VpDrawStats(H hud, float W, float a)
    {
        ViCore__VpDrawStats(hud, W, a);
        string tier = ViProfileTier;
        if (string.IsNullOrEmpty(tier)) return;
        int rows = H._viSkCount;
        if (rows <= 0) rows = Math.Min(H.PmSkillNames.Length, hud._pmSkills.Length);
        float w = 560f;
        float y = 176f + rows * 56.5f + 30f;
        if (y + 92f > 900f) return;   // no room above the name
        System.Drawing.Color white = System.Drawing.Color.FromArgb(255, 255, 255, 255);
        hud.PmText("CRIMINAL PROFILE", 40f, y, 22f, H.ViAl(white, a), (GTA.UI.Alignment)1, 100, false);
        H.VpHeaderLine(hud, 40f, y + 36f, w, a);
        float ry = y + 56f;
        H.VpStatRow(hud, 40f, w, ry, tier, "", -1f, a);
        string face = ViProfileFace;
        if (!string.IsNullOrEmpty(face) && Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vix_temperament"))
            ViTex("vix_temperament", face, 40f + w - 34f, ry - 9f, 34f, 34f, H.ViAl(white, a), 0f);
    }

    public static void ViCore__VpDrawStats(H hud, float W, float a) { }

    // GTA6Hud's PmTex, from another dictionary in place of vipause
    static void ViTex(string txd, string tex, float x, float y, float w, float h, System.Drawing.Color c, float rot)
    {
        GTA6Hud.UiFx.Box(ref x, ref y, ref w, ref h);
        c = GTA6Hud.UiFx.Col(c);
        if (GTA6Hud.Scene.On)
        {
            GTA6Hud.Scene.Tex(txd, tex, x, y, w, h, c, rot, false);
            return;
        }
        float cw = GTA6Hud.Lay.CanvasWidth;
        Function.Call(Hash.DRAW_SPRITE, txd, tex, (x + w * 0.5f) / cw, (y + h * 0.5f) / 1080f, w / cw, h / 1080f, rot,
            (int)c.R, (int)c.G, (int)c.B, (int)c.A, false);
    }
}
