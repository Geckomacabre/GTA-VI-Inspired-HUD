

using System;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;
using Color = System.Drawing.Color;

public static class ViDrawFirst
{
    public static bool _viDrawFirstDone;
    public static int _vdfCfgAt;
    public static bool _vdfCfgRead;
    public static bool _vdfBarFirst;
    public static bool _vdfCardFirst;
    public static bool _vdfLog;
    public static int _vdfPasses;
    public static bool _vdfSkipBar;      // the map's own VpTabBar / DrawLegend calls: already drawn this frame
    public static bool _vdfSkipCard;     // the wheel's own DrawGunInfoBox call: already drawn this frame
    public static int _vdfCount;         // sprite / rect draws through ViNative this tick
    public static int _vdfLogged;        // the high last written to pause.log

    static void VdfCfg(H hud)
    {
        int now = Environment.TickCount;
        if (_vdfCfgRead && now - _vdfCfgAt < 2000 && now - _vdfCfgAt >= 0) return;
        _vdfCfgRead = true;
        _vdfCfgAt = now;
        _vdfBarFirst = true;
        _vdfCardFirst = true;
        _vdfLog = true;
        _vdfPasses = 4;
        try
        {
            ScriptSettings s = hud.Settings;
            _vdfBarFirst = s.GetValue("PauseMap", "BarFirst", true);
            _vdfCardFirst = s.GetValue("GunInfo", "CardFirst", true);
            _vdfLog = s.GetValue("PauseMap", "DrawCountLog", true);
            int p = s.GetValue("Text", "KitOutlinePasses", 4);
            _vdfPasses = p <= 1 ? 1 : (p >= 8 ? 8 : 4);
        }
        catch { }
    }

    // ---------------------------------------------------------------- the draw count (frame = one OnTick)
    public static void ViCore__ViNative(Hash h, GTA.Native.InputArgument[] a) { }
    public static void GTA6Hud__ViNative(Hash h, GTA.Native.InputArgument[] a)
    {
        if (h == Hash.DRAW_SPRITE_ARX_WITH_UV || h == Hash.DRAW_SPRITE || h == Hash.DRAW_RECT) _vdfCount++;
        ViCore__ViNative(h, a);
    }

    public static void ViCore__OnTickCore(H hud, object sender, EventArgs e) { }
    public static void GTA6Hud__OnTickCore(H hud, object sender, EventArgs e)
    {
        int n = _vdfCount;
        _vdfCount = 0;
        try
        {
            if (n >= _vdfLogged + 100)
            {
                _vdfLogged = n - n % 100;
                VdfCfg(hud);
                if (_vdfLog)
                    hud.PauseLog("draws: " + n + " sprite/rect draws in one frame (new high; pause " + hud._pmState + " page " + hud._pmPage
                        + ", map zoom " + hud._mapZoom.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                        + ", blips " + (hud._mapBlips != null ? hud._mapBlips.Count : 0) + ", wheel " + (hud._wheelOpen ? "open" : "closed")
                        + ", outline passes " + _vdfPasses + ")");
            }
        }
        catch { }
        ViCore__OnTickCore(hud, sender, e);
    }

    // ---------------------------------------------------------------- B5: the map's top bar and places box first
    public static void ViCore__DrawPauseMapCoreCoreCoreCore(H hud, GTA6Hud.PauseLayout.Frame f, float master) { }
    public static void GTA6Hud__DrawPauseMapCoreCoreCoreCore(H hud, GTA6Hud.PauseLayout.Frame f, float master)
    {
        VdfCfg(hud);
        if (!_vdfBarFirst)
        {
            ViCore__DrawPauseMapCoreCoreCoreCore(hud, f, master);
            return;
        }
        float a = H.Ease((float)(Environment.TickCount - hud._pmPageAt) / 280f) * master;
        Function.Call(Hash.SET_SCRIPT_GFX_DRAW_ORDER, 5);
        try
        {
            H.VpTabBar(hud, 1, a);
            hud.DrawLegend(f, a);
        }
        catch { }
        finally { Function.Call(Hash.SET_SCRIPT_GFX_DRAW_ORDER, 4); }
        _vdfSkipBar = true;
        try { ViCore__DrawPauseMapCoreCoreCoreCore(hud, f, master); }
        finally { _vdfSkipBar = false; }
    }

    // the calls inside the map body (redirected by the patcher)
    public static void VdfTabBar(H hud, int active, float a)
    {
        if (_vdfSkipBar && active == 1) return;
        H.VpTabBar(hud, active, a);
    }

    public static void VdfLegend(H hud, GTA6Hud.PauseLayout.Frame f, float a)
    {
        if (_vdfSkipBar) return;
        hud.DrawLegend(f, a);
    }

    // ---------------------------------------------------------------- B8: the weapon card first
    public static void ViCore__DrawWheelCoreCore(H hud) { }
    public static void GTA6Hud__DrawWheelCoreCore(H hud)
    {
        VdfCfg(hud);
        if (!_vdfCardFirst)
        {
            ViCore__DrawWheelCoreCore(hud);
            return;
        }
        float o = hud._kitOutline;
        Function.Call(Hash.SET_SCRIPT_GFX_DRAW_ORDER, 5);
        try
        {
            hud._kitOutline = 0f;
            hud.DrawGunInfoBox();
        }
        catch { }
        finally
        {
            hud._kitOutline = o;
            Function.Call(Hash.SET_SCRIPT_GFX_DRAW_ORDER, 4);
        }
        _vdfSkipCard = true;
        try { ViCore__DrawWheelCoreCore(hud); }
        finally { _vdfSkipCard = false; }
    }

    public static void VdfCard(H hud)
    {
        if (_vdfSkipCard) return;
        hud.DrawGunInfoBox();
    }

    // ---------------------------------------------------------------- kit text: the outline in fewer passes
    public static void GTA6Hud__KitTextAt(H hud, string s, char font, float size, float pen, float baseline, Color c, float track)
    {
        s = H.ViTr(s);
        if (H.ViKitForeign(hud, s, font))
        {
            H.ViKitNative(hud, s, font, size, pen, baseline, c);
            return;
        }
        if (string.IsNullOrEmpty(s) || !hud.KitReady()) return;
        float k = size / 64f;
        float cw = GTA6Hud.Lay.CanvasWidth;
        c = GTA6Hud.UiFx.Col(c);
        if (GTA6Hud.Scene.On)
        {
            GTA6Hud.Scene.Text(font, size * GTA6Hud.UiFx.S, GTA6Hud.UiFx.X(pen), GTA6Hud.UiFx.Y(baseline), c, s, hud._kitOutline * GTA6Hud.UiFx.S, track * GTA6Hud.UiFx.S);
            return;
        }
        if (hud._kitOutline > 0f)
        {
            float r = hud._kitOutline;
            hud._kitOutline = 0f;
            try
            {
                Color oc = Color.FromArgb(c.A * 200 / 255, 0, 0, 0);
                VdfCfg(hud);
                if (_vdfPasses >= 8)
                {
                    for (int i = 0; i < 8; i++)
                    {
                        double ang = (double)i * Math.PI / 4.0;
                        GTA6Hud__KitTextAt(hud, s, font, size, pen + (float)Math.Cos(ang) * r, baseline + (float)Math.Sin(ang) * r, oc, track);
                    }
                }
                else if (_vdfPasses >= 4)
                {
                    GTA6Hud__KitTextAt(hud, s, font, size, pen - r, baseline - r, oc, track);
                    GTA6Hud__KitTextAt(hud, s, font, size, pen + r, baseline - r, oc, track);
                    GTA6Hud__KitTextAt(hud, s, font, size, pen - r, baseline + r, oc, track);
                    GTA6Hud__KitTextAt(hud, s, font, size, pen + r, baseline + r, oc, track);
                }
                else
                {
                    GTA6Hud__KitTextAt(hud, s, font, size, pen + r, baseline + r, oc, track);
                }
            }
            finally { hud._kitOutline = r; }
        }
        for (int i = 0; i < s.Length; i++)
        {
            char ch = s[i];
            H.KitGlyph g;
            if (!hud.KitGlyphOf(font, ch, out g)) continue;
            if (ch != ' ')
            {
                float x = pen + g.Ox * k;
                float y = baseline + g.Oy * k;
                float w = g.W * k;
                float h = g.H * k;
                GTA6Hud.UiFx.Box(ref x, ref y, ref w, ref h);
                H.ViNative16(Hash.DRAW_SPRITE_ARX_WITH_UV, "vipause", "hud_font", (x + w * 0.5f) / cw, (y + h * 0.5f) / 1080f, w / cw, h / 1080f,
                    g.X / hud._kitFontW, g.Y / hud._kitFontH, (g.X + g.W) / hud._kitFontW, (g.Y + g.H) / hud._kitFontH, 0f,
                    (int)c.R, (int)c.G, (int)c.B, (int)c.A, false);
            }
            pen += g.Adv * k + track;
        }
    }

    // ---------------------------------------------------------------- B7: the Help body inside the screen
    // step 02's VpDrawHelp, the topic column moved: x 800 (right of the list's 742 divider), wrapped to the safe zone
    public static void GTA6Hud__VpDrawHelp(H hud, float W, float a)
    {
        if (H._viHelpTabs == null) H.VpLoadHelp(hud);
        if (H._viHelpTabs.Count == 0)
        {
            H.VpText(hud, "Help needs scripts\\Hud\\PauseMenu\\help.txt.", 32f, 200f, 18f, H.VpAl(H.get_VpWhite(), a), GTA.UI.Alignment.Left, 101);
            H.VpPrompt(hud, W - 36f, "BACK", "circle", "ESC", a);
            return;
        }
        string[] tabs = new string[H._viHelpTabs.Count];
        for (int i = 0; i < tabs.Length; i++) tabs[i] = H._viHelpTabs[i];
        H.VpPillTabs(hud, tabs, H._viHelpTab, a);
        int n = H.VpHelpCount();
        string group = null;
        for (int j = 0; j < n; j++)
        {
            string[] t = H.VpHelpTopic(j);
            float y = H.VpHelpRowY(j);
            if (y > 880f) break;
            if (t[1] != group)
            {
                group = t[1];
                if (group.Length > 0) H.VpHeader(hud, group, 32f, y - 52f, a);
            }
            bool sel = j == H._viHelpRow;
            if (sel) H.VpSelBar(hud, 32f, y, 704f, 64f, a, 0.6f);
            else H.VpDivider(hud, 32f, y + 64f + 2f, 577.27997f, a);
            H.VpText(hud, t[2], 48f, y + 22.85f, 18.3f, sel ? H.VpAl(H.get_VpInk(), a) : Color.FromArgb((int)(255f * a), 246, 240, 248), GTA.UI.Alignment.Left, 101);
        }
        H.VpCounter(hud, 32f, 878f, H._viHelpRow + 1, n, a);
        hud.PmStretch("I:white", 742f, 172f, 2f, 255f, Color.FromArgb((int)(60f * a), 255, 255, 255));
        string[] cur = n > 0 ? H.VpHelpTopic(Math.Min(H._viHelpRow, n - 1)) : null;
        if (cur == null)
        {
            H.VpPrompt(hud, W - 36f, "BACK", "circle", "ESC", a);
            return;
        }
        float sz = 1f;
        try { sz = Function.Call<float>(Hash.GET_SAFE_ZONE_SIZE); } catch { }
        if (!(sz >= 0.5f && sz <= 1f)) sz = 1f;
        float x = 800f;
        float right = W - W * (1f - sz) * 0.5f - 48f;
        float wrap = Math.Max(360f, Math.Min(760f, right - x));
        hud.PmText(cur[2].ToUpperInvariant(), x, 194f, 22f, H.VpAl(H.get_VpWhite(), a), GTA.UI.Alignment.Left, 100, false);
        H.VpHeaderLine(hud, x, 230f, wrap, a);
        float top = 262f;
        string[] paras = cur[3].Split('\n');
        for (int k = 0; k < paras.Length; k++)
        {
            string p = paras[k].Trim();
            if (p.Length == 0) continue;
            int lines = H.VpWrap(hud, p, x, top, wrap, 15.2f, 39f, Color.FromArgb((int)(225f * a), 255, 255, 255), 12);
            top += (float)lines * 39f + 26f;
        }
        H.VpPrompt(hud, W - 36f, "BACK", "circle", "ESC", a);
    }

    // ---------------------------------------------------------------- B6: no 2D VIEW prompt while 3D is off
    public static float ViCore__VpStackPrompt(H hud, float right, float cy, string label, string pad, string key, float a) { return cy; }
    public static float GTA6Hud__VpStackPrompt(H hud, float right, float cy, string label, string pad, string key, float a)
    {
        if (label == "RECENTER" && !(H._v3Mode == 1 && H._v3Frame != null))
        {
            // 3D off: step 42 drew 2D VIEW here and moved RECENTER into the INDEX slot when the legend has rows
            if (hud._legend != null && hud._legend.Count > 0) return cy;
            return H.VfPrompt(hud, right, cy, "RECENTER", "l3", "C", a);
        }
        return ViCore__VpStackPrompt(hud, right, cy, label, pad, key, a);
    }
}
