// GTA6Hud chain step 55 (2026-12-03, on 674a569e = step 54): [Branding] Style = VI | V, and the hold-V key read live.
//  - Style = V (GTA6Hud.ini [Branding]; anything else, or no key, = VI as before) switches names, labels and logos to
//    GTA V's; the VI look (layout, colours, fonts, icons) stays. Read again whenever the settings object changes (load,
//    F10, the step 54 timestamp reload), so it switches while playing.
//  - Text (every string GTA6Hud draws, notifies or subtitles goes through ViTr): Leonida -> San Andreas, Leonida Customs
//    -> Los Santos Customs, Vice City -> Los Santos, BuckMe -> Maze Bank, Wyman car parts -> car parts, Bank of Liberty
//    -> Maze Bank, WAiNK -> VEHICLE SCAN, "VI RADIO WHEEL" / "VI WANTED STARS" -> without "VI", Grand Theft Auto VI ->
//    Grand Theft Auto V. A changed string misses the baked-text atlas (lbl0-4) and is drawn with the live font.
//  - Pause character tab: "JASON & LUCIA" (shown only when no character is known) -> the player's character, or
//    CHARACTER. Character page partner: never Lucia/Jason (-> Franklin, or Michael when you are Franklin).
//  - Radio: GTA V's own station names (the replacements and station_names.ini are skipped); the custom-music station
//    is SELF RADIO.
//  - GTA6Hud's swap wheel: Lucia's slot hidden (the V three).
//  - Textures: in V mode a branded texture is drawn as <name>_v when the pack has it (vipause / vix_pausevi). Without
//    it: the Maze Bank marks (money icon, ATM logo and corner mark) use GTA V's own char_bank_maze; the VI logo and the
//    System page's VI mark are not drawn; the ATM welcome screen is the plain ATM background plus the Maze Bank logo;
//    the photo tiles (h_*, t_*, c_*) stay as they are until a pack brings their _v copies.
//  - [SettingsMenu] Key (hold V) is parsed again with the rest, so a changed key works without a restart.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;
using R = GTA6Hud.Ref;

public static class ViBrand
{
    public static bool _viBrandDone;
    public static object _vbFrom;
    public static bool _vbV;
    public static Dictionary<string, string> _vbTr;   // V-mode text, cached
    public static Dictionary<string, int> _vbHas;     // "dict\ntex" -> 1 in the dictionary, 2 not
    public static string[] _vbFind, _vbPut;
    public static int _vbMazeAsk;

    // ---- the setting ----

    static void VbrSync()
    {
        H hud = H._viTgHud;
        if (hud == null) return;
        ScriptSettings s = hud.Settings;
        if (s == null || ReferenceEquals(s, _vbFrom)) return;
        _vbFrom = s;
        string st = s.GetValue("Branding", "Style", "VI");
        bool v = st != null && st.Trim().Equals("V", StringComparison.OrdinalIgnoreCase);
        if (v != _vbV) { _vbV = v; _vbTr = null; }
        Keys k;
        if (!string.IsNullOrEmpty(R.SettingsKey) && Enum.TryParse<Keys>(R.SettingsKey, true, out k)) hud._settingsKey = k;
    }

    static bool VbrV()
    {
        VbrSync();
        return _vbV;
    }

    // ---- text ----

    static void VbrPairs()
    {
        // longest first: each string is changed by the first rule that matches at a place
        _vbFind = new string[] {
            "Thank you for bucking with us", "Wyman's lost car parts", "A Wyman car parts box", "Grand Theft Auto VI", "GRAND THEFT AUTO VI",
            "Leonida Customs", "LEONIDA CUSTOMS", "Wyman Car Parts", "Wyman car parts", "WYMAN CAR PARTS", "Wyman car part", "WYMAN CAR PART",
            "Jason & Lucia tab", "VI WANTED STARS", "VI RADIO WHEEL", "Bank of Liberty", "BANK OF LIBERTY",
            "Leonida's", "Leonida", "LEONIDA", "Vice City", "VICE CITY", "BuckMe", "Buckme", "BUCKME", "buckme", "WAiNK" };
        _vbPut = new string[] {
            "Thank you for banking with Maze Bank", "lost car parts", "A car parts box", "Grand Theft Auto V", "GRAND THEFT AUTO V",
            "Los Santos Customs", "LOS SANTOS CUSTOMS", "Car Parts", "car parts", "CAR PARTS", "car part", "CAR PART",
            "character tab", "WANTED STARS", "RADIO WHEEL", "Maze Bank", "MAZE BANK",
            "San Andreas'", "San Andreas", "SAN ANDREAS", "Los Santos", "LOS SANTOS", "Maze Bank", "Maze Bank", "MAZE BANK", "Maze Bank", "VEHICLE SCAN" };
    }

    public static string ViBrandText(string s)
    {
        if (_vbFind == null) VbrPairs();
        // a quick look first: most strings have none of the words
        if (s.IndexOf("ida", StringComparison.Ordinal) < 0 && s.IndexOf("IDA", StringComparison.Ordinal) < 0
            && s.IndexOf("uck", StringComparison.OrdinalIgnoreCase) < 0 && s.IndexOf("yman", StringComparison.OrdinalIgnoreCase) < 0
            && s.IndexOf("VI", StringComparison.Ordinal) < 0 && s.IndexOf("ice C", StringComparison.OrdinalIgnoreCase) < 0
            && s.IndexOf("Liberty", StringComparison.OrdinalIgnoreCase) < 0 && s.IndexOf("WAiNK", StringComparison.Ordinal) < 0
            && s.IndexOf("Jason & Lucia", StringComparison.Ordinal) < 0)
            return s;
        for (int i = 0; i < _vbFind.Length; i++)
        {
            int at = s.IndexOf(_vbFind[i], StringComparison.Ordinal);
            while (at >= 0)
            {
                s = s.Substring(0, at) + _vbPut[i] + s.Substring(at + _vbFind[i].Length);
                at = s.IndexOf(_vbFind[i], at + _vbPut[i].Length, StringComparison.Ordinal);
            }
        }
        return s;
    }

    public static string ViCore__ViTr(string s) { return s; }
    public static string GTA6Hud__ViTr(string s)
    {
        string r = ViCore__ViTr(s);
        if (r == null || r.Length == 0 || !VbrV()) return r;
        if (_vbTr == null) _vbTr = new Dictionary<string, string>();
        string o;
        if (_vbTr.TryGetValue(r, out o)) return o;
        o = ViBrandText(r);
        if (_vbTr.Count < 4000) _vbTr[r] = o;
        return o;
    }

    // ---- pause: character tab, partner ----

    public static string ViCore__VpTabLabel(int i) { return null; }
    public static string GTA6Hud__VpTabLabel(int i)
    {
        string r = ViCore__VpTabLabel(i);
        if (i != 0 || r != "JASON & LUCIA" || !VbrV()) return r;
        H hud = H._viTgHud;
        string me = hud == null ? null : hud._pmChar;
        return string.IsNullOrEmpty(me) ? "CHARACTER" : me;
    }

    public static string ViCore__ViCaPartner(string me) { return null; }
    public static string GTA6Hud__ViCaPartner(string me)
    {
        string r = ViCore__ViCaPartner(me);
        if (!VbrV() || (r != "LUCIA" && r != "JASON")) return r;
        return me == "FRANKLIN" ? "MICHAEL" : "FRANKLIN";
    }

    // ---- swap wheel: the V three ----

    public static int ViCore__get_SwapCount(H hud) { return 0; }
    public static int GTA6Hud__get_SwapCount(H hud)
    {
        int n = ViCore__get_SwapCount(hud);
        return n > 3 && VbrV() ? 3 : n;
    }

    // ---- radio: GTA V's names ----

    public static string RadioUi__DisplayName(GTA6Hud.RadioUi ui, string station)
    {
        string text = GTA6Hud.RadioUi.CustomFolder(station);
        if (!string.IsNullOrEmpty(text)) return text.ToUpperInvariant();
        bool v = VbrV();
        if (v && string.Equals(station, "VIHUD_CUSTOM", StringComparison.OrdinalIgnoreCase)) return "SELF RADIO";
        string value;
        if (!v && ui._names.TryGetValue(station, out value)) return value.ToUpperInvariant();
        string text2 = Game.GetLocalizedString(station);
        if (string.IsNullOrEmpty(text2) || text2 == "NULL")
        {
            if (v && ui._names.TryGetValue(station, out value)) return value.ToUpperInvariant();
            text2 = GTA6Hud.RadioUi.ShortName(station);
        }
        return text2.ToUpperInvariant();
    }

    // ---- textures ----

    static bool VbrHas(string dict, string tex)
    {
        if (_vbHas == null) _vbHas = new Dictionary<string, int>();
        string key = dict + "\n" + tex;
        int k;
        if (_vbHas.TryGetValue(key, out k)) return k == 1;
        if (!Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, dict)) return false;
        bool there = Function.Call<Vector3>(Hash.GET_TEXTURE_RESOLUTION, dict, tex).X > 4f;
        _vbHas[key] = there ? 1 : 2;
        return there;
    }

    static bool VbrMaze()
    {
        if (Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "char_bank_maze")) return true;
        int now = Environment.TickCount;
        if (_vbMazeAsk == 0 || now - _vbMazeAsk > 1000 || now - _vbMazeAsk < 0)
        {
            _vbMazeAsk = now == 0 ? 1 : now;
            Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, "char_bank_maze", false);
        }
        return false;
    }

    // GTA V's Maze Bank mark in a canvas rectangle (1080 high)
    static void VbrMazeAt(float x, float y, float w, float h, Color c)
    {
        if (!VbrMaze()) return;
        float cw = GTA6Hud.Lay.CanvasWidth;
        H.ViNative12(Hash.DRAW_SPRITE, "char_bank_maze", "char_bank_maze", (x + w * 0.5f) / cw, (y + h * 0.5f) / 1080f, w / cw, h / 1080f, 0f,
            (int)c.R, (int)c.G, (int)c.B, (int)c.A, false);
    }

    static bool VbrPhoto(string tex)
    {
        return tex.Length > 2 && tex[1] == '_' && (tex[0] == 'h' || tex[0] == 't' || tex[0] == 'c');
    }

    static bool VbrMazeMark(string tex)
    {
        return tex == "hud_money_buckme" || tex == "atm_logo" || tex == "atm_mark";
    }

    // the vipause name to draw in V mode: tex, tex_v, "" (draw nothing) or "*" (draw the Maze Bank mark)
    static string VbrPick(string tex)
    {
        if (tex == null) return tex;
        bool mark = VbrMazeMark(tex);
        if (!mark && tex != "logo" && tex != "atm_welcome" && !VbrPhoto(tex)) return tex;
        if (VbrHas("vipause", tex + "_v")) return tex + "_v";
        if (mark) return "*";
        if (tex == "logo") return "";
        if (tex == "atm_welcome") return "#";
        return tex;
    }

    public static void ViCore__PmTex(H hud, string tex, float x, float y, float w, float h, Color c, float rot) { }
    public static void GTA6Hud__PmTex(H hud, string tex, float x, float y, float w, float h, Color c, float rot)
    {
        if (!VbrV() || GTA6Hud.Scene.On) { ViCore__PmTex(hud, tex, x, y, w, h, c, rot); return; }
        string t = VbrPick(tex);
        if (t == "") return;
        if (t == "*") { VbrMazeAt(x, y, w, h, c); return; }
        if (t == "#") { ViCore__PmTex(hud, "atm_bg", x, y, w, h, c, rot); VbrMazeAt(x + w * 0.3985f, y + h * 0.3f, w * 0.2039f, h * 0.275f, c); return; }
        ViCore__PmTex(hud, t, x, y, w, h, c, rot);
    }

    public static void ViCore__PmTexAt(H hud, string tex, float x, float y, float w, float h, Color c) { }
    public static void GTA6Hud__PmTexAt(H hud, string tex, float x, float y, float w, float h, Color c)
    {
        if (!VbrV() || GTA6Hud.Scene.On) { ViCore__PmTexAt(hud, tex, x, y, w, h, c); return; }
        string t = VbrPick(tex);
        if (t == "") return;
        if (t == "*") { VbrMazeAt(x, y, w, h, c); return; }
        // the welcome screen (1089 x 800): plain background, the Maze Bank mark where the Thanks screen has its logo
        if (t == "#") { ViCore__PmTexAt(hud, "atm_bg", x, y, w, h, c); VbrMazeAt(x + w * (434f / 1089f), y + h * (240f / 800f), w * (222f / 1089f), h * (220f / 800f), c); return; }
        ViCore__PmTexAt(hud, t, x, y, w, h, c);
    }

    // the zero-balance money icon is a grey copy made from the texture: in V mode the Maze Bank mark, greyed
    public static void ViCore__ViMoneyTex(H hud, string tex, float x, float y, float w, float h, Color c, long amount) { }
    public static void GTA6Hud__ViMoneyTex(H hud, string tex, float x, float y, float w, float h, Color c, long amount)
    {
        if (tex == "hud_money_buckme" && VbrV() && !GTA6Hud.Scene.On && !VbrHas("vipause", "hud_money_buckme_v"))
        {
            if (amount <= 0) c = Color.FromArgb(c.A, 150, 150, 150);
            VbrMazeAt(x, y, w, h, c);
            return;
        }
        ViCore__ViMoneyTex(hud, tex, x, y, w, h, c, amount);
    }

    // BuckMe's on-disk sprite (cash notes into the bank, inventory, the money row's sprite path)
    public static void ViCore__DrawSpriteCentred(H hud, GTA.UI.CustomSprite s, float cx, float cy, float size, Color color) { }
    public static void GTA6Hud__DrawSpriteCentred(H hud, GTA.UI.CustomSprite s, float cx, float cy, float size, Color color)
    {
        if (s != null && ReferenceEquals(s, hud._buckMeIcon) && VbrV() && !GTA6Hud.Scene.On)
        {
            VbrMazeAt(cx - size * 0.5f, cy - size * 0.5f, size, size, color);
            return;
        }
        ViCore__DrawSpriteCentred(hud, s, cx, cy, size, color);
    }

    public static void ViCore__SpriteRect(H hud, string file, float x, float y, float w, float h, Color tint) { }
    public static void GTA6Hud__SpriteRect(H hud, string file, float x, float y, float w, float h, Color tint)
    {
        if (file == "buckme_icon.png" && VbrV() && !GTA6Hud.Scene.On) { VbrMazeAt(x, y, w, h, tint); return; }
        ViCore__SpriteRect(hud, file, x, y, w, h, tint);
    }

    // the System page's corner mark
    public static bool ViCore__VpArt(string name, float x, float y, float w, float h, Color c) { return false; }
    public static bool GTA6Hud__VpArt(string name, float x, float y, float w, float h, Color c)
    {
        if (name != "pm_v_mark" || !VbrV()) return ViCore__VpArt(name, x, y, w, h, c);
        if (VbrHas("vix_pausevi", "pm_v_mark_v")) return ViCore__VpArt("pm_v_mark_v", x, y, w, h, c);
        return true;   // no VI mark, and not the VI logo either
    }

    // the ATM's screen in the world (AtmPoly's texture name)
    public static string ViBrandWelcome()
    {
        if (!VbrV()) return "atm_welcome";
        return VbrHas("vipause", "atm_welcome_v") ? "atm_welcome_v" : "atm_bg";
    }
}
