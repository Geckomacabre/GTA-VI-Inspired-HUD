

using System;
using System.Drawing;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;

public static class ViMapFrame
{
    static bool _viMapFrameDone;   // the patcher's marker
    static bool _vfOn;             // inside the map page's own body
    static bool _vf2D;             // 2D VIEW
    static bool _vfKeyV, _vfKeyM;  // keyboard edges
    static int _vfMarker;          // the ADD MARKER blip handle (0 none)
    static float _vfMarkX, _vfMarkY;

    static Color Vf(int a, int r, int g, int b) { return Color.FromArgb(Math.Max(0, Math.Min(255, a)), r, g, b); }

    // ---------------------------------------------------------------- the page body: a flag around it
    public static void ViCore__DrawPauseMapCoreCoreCore(H hud, GTA6Hud.PauseLayout.Frame f, float master) { }

    public static void GTA6Hud__DrawPauseMapCoreCoreCore(H hud, GTA6Hud.PauseLayout.Frame f, float master)
    {
        _viMapFrameDone = true;
        _vfOn = true;
        try { ViCore__DrawPauseMapCoreCoreCore(hud, f, master); }
        finally { _vfOn = false; }
    }

    // ---------------------------------------------------------------- no zone box
    public static string ViCore__PmLabelText(string s) { return null; }

    public static string GTA6Hud__PmLabelText(string s)
    {
        if (_vfOn && !H._viInLegend) return "";
        return ViCore__PmLabelText(s);
    }

    // ---------------------------------------------------------------- the player marker and the pad cursor
    public static bool ViCore__PmIconCore(H hud, string key, float cx, float cy, float size, Color c, float rot) { return false; }

    public static bool GTA6Hud__PmIconCore(H hud, string key, float cx, float cy, float size, Color c, float rot)
    {
        if (_vfOn && key != null)
        {
            if (key == "I:navigation_light")
            {
                float s = 50f;
                int a = c.A;
                ViCore__PmIconCore(hud, "I:target_ring", cx, cy, s, Vf(a, 255, 255, 255), rot);
                ViCore__PmIconCore(hud, "I:disc", cx, cy, s * 0.56f, Vf(a, 20, 20, 24), 0f);
                return ViCore__PmIconCore(hud, "I:navigation_light", cx, cy, s * 0.42f, Vf(a, 255, 255, 255), rot);
            }
            if (key == "I:target_ring" && size == 44f && H.UsingPad())
            {
                if (ViCore__PmIconCore(hud, "I:glyph_dpad", cx, cy, 30f, c, 0f)) return true;
            }
        }
        return ViCore__PmIconCore(hud, key, cx, cy, size, c, rot);
    }

    // ---------------------------------------------------------------- the tab band (MAP tab)
    public static void ViCore__VpTabBar(H hud, int active, float a) { }

    public static void GTA6Hud__VpTabBar(H hud, int active, float a)
    {
        if (active != 1) { ViCore__VpTabBar(hud, active, a); return; }
        float W = GTA6Hud.Lay.CanvasWidth;
        hud.PmStretch("I:white", 0f, 0f, W, 92f, Vf((int)(235f * a), 50, 58, 65));
        float cy = 48f, cap = 19f;
        if (hud._pmTime != null)
            hud.PmText(hud._pmTime.Trim(), 37f, cy - 8.5f, 17f, H.VpAl(H.get_VpWhite(), a * 0.9f), Alignment.Left, 100, false);
        float x = H.VpTabsLeft(hud);
        hud.PmIcon(H.UsingPad() ? "I:glyph_l1" : "I:key_vi_Q", x - 45f - 16f, cy, 30f * 128f / 80f, H.VpAl(H.get_VpWhite(), a));
        for (int t = 0; t < 4; t++)
        {
            string label = H.VpTabLabel(t);
            float w = hud.PmMeasure(label, cap, 100);
            Color col = t == active ? Vf((int)(255f * a), 242, 115, 177) : H.VpAl(H.get_VpWhite(), a);
            H.VpText(hud, label, x, cy - cap * 0.5f, cap, col, Alignment.Left, 100);
            x += w + 40f;
        }
        hud.PmIcon(H.UsingPad() ? "I:glyph_r1" : "I:key_vi_E", x - 40f + 45f + 16f, cy, 30f * 128f / 80f, H.VpAl(H.get_VpWhite(), a));
    }

    // ---------------------------------------------------------------- money top right
    public static void GTA6Hud__VpMapMoney(H hud, float right, float top, float a)
    {
        float y = top;
        if (GTA6Hud.Ref.BuckMeEnabled)
        {
            hud.PmTex("hud_money_buckme", right - 30f, y, 30f, 30f, H.VpAl(H.get_VpWhite(), a));
            hud.PmText("$" + hud._wallet.DisplayBank.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), right - 40f, y + 4f, 21f, H.VpAl(H.get_VpWhite(), a), Alignment.Right, 100, true);
            y += 39f;
        }
        hud.PmTex("hud_money_wallet", right - 30f, y, 30f, 30f, H.VpAl(H.get_VpWhite(), a));
        hud.PmText("$" + hud._wallet.DisplayCash.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), right - 40f, y + 4f, 21f, H.VpAl(H.get_VpWhite(), a), Alignment.Right, 100, true);
    }

    // ---------------------------------------------------------------- the prompts: step 02's calls, relabelled
    public static float GTA6Hud__VpStackPrompt(H hud, float right, float cy, string label, string pad, string key, float a)
    {
        switch (label)
        {
            case "ZOOM": label = "ADD MARKER"; pad = "square"; key = "M"; break;
            case "RECENTER":
                label = "2D VIEW"; pad = "r3"; key = "V";
                if (hud._legend.Count == 0)   // step 02 draws no INDEX prompt then: RECENTER goes on top here
                {
                    cy = VfPrompt(hud, right, cy, label, pad, key, a);
                    label = "RECENTER"; pad = "l3"; key = "C";
                }
                break;
            case "INDEX":
            case "NEXT PLACE": label = "RECENTER"; pad = "l3"; key = "C"; break;
        }
        return VfPrompt(hud, right, cy, label, pad, key, a);
    }

    static float VfPrompt(H hud, float right, float cy, string label, string pad, string key, float a)
    {
        bool usePad = H.UsingPad();
        string k = usePad ? "I:glyph_" + pad : "I:key_vi_" + key;
        if (!hud.PmIcon(k, right - 13f, cy, 26f * 128f / 80f, H.VpAl(H.get_VpWhite(), a)))
            H.VpText(hud, usePad ? pad.ToUpperInvariant() : key, right, cy - 7f, 14f, H.VpAl(H.get_VpWhite(), a), Alignment.Right, 100);
        hud.PmText(label, right - 26f - 14f, cy - 8.5f, 17f, H.VpAl(H.get_VpWhite(), a), Alignment.Right, 100, true);
        return cy - 52f;
    }

    // ---------------------------------------------------------------- the filter strip
    const float VfX = 26f, VfTop = 109f, VfW = 74f, VfPitch = 56f;

    public static void ViCore__DrawLegendCore(H hud, GTA6Hud.PauseLayout.Frame f, float a) { }

    public static void GTA6Hud__DrawLegendCore(H hud, GTA6Hud.PauseLayout.Frame f, float a)
    {
        int count = hud._legend.Count;
        if (count == 0) return;
        int n = Math.Min(9, count);
        float h = n * VfPitch + 8f;
        bool hover = !H.UsingPad() && hud._pmMouseX >= VfX && hud._pmMouseX <= VfX + 384f && hud._pmMouseY >= VfTop && hud._pmMouseY <= VfTop + Math.Max(h, 52f + Math.Min(15, count) * 44f);
        if (hud._legendSel >= 0 || hover) { ViCore__DrawLegendCore(hud, f, a); return; }
        // the strip: dark, lighter to the right (VI: (37,36,49) -> (64,63,78))
        const int slices = 8;
        for (int s = 0; s < slices; s++)
        {
            float t = (s + 0.5f) / slices;
            hud.PmStretch("I:white", VfX + VfW * s / slices, VfTop, VfW / slices + 0.5f, h,
                Vf((int)(240f * a), (int)(37 + 27 * t), (int)(36 + 27 * t), (int)(49 + 29 * t)));
        }
        int first = Math.Max(0, Math.Min(Math.Max(0, count - n), hud._legendScroll));
        for (int i = 0; i < n; i++)
        {
            int idx = first + i;
            float cy = VfTop + 4f + VfPitch * (i + 0.5f);
            bool on = idx == hud._legendSel;
            if (on)
            {
                hud.PmStretch("I:white", VfX + 14f, cy - 23f, 46f, 46f, Vf((int)(235f * a), 236, 236, 240));
                hud.PmStretch("I:white", VfX, cy - 23f, 5f, 46f, Vf((int)(255f * a), 239, 93, 161));
            }
            hud.PmIcon("B:" + hud._legend[idx].sprite, VfX + VfW * 0.5f, cy, 34f, on ? H.VpAl(H.get_VpInk(), a) : H.VpAl(H.get_VpWhite(), a));
        }
    }

    // ---------------------------------------------------------------- 2D VIEW
    public static float ViCore__V3Pitch(float zoom) { return 0f; }

    public static float GTA6Hud__V3Pitch(float zoom)
    {
        if (_vf2D) return 89f;
        return ViCore__V3Pitch(zoom);
    }

    // ---------------------------------------------------------------- input: L3 recentre, R3 / V 2D VIEW, square / M ADD MARKER
    public static void ViCore__PauseMapInputCoreCore(H hud, H.PmInput i, GTA6Hud.PauseLayout.Frame f) { }

    public static void GTA6Hud__PauseMapInputCoreCore(H hud, H.PmInput i, GTA6Hud.PauseLayout.Frame f)
    {
        bool pad = H.UsingPad();
        bool keyV = Game.IsKeyPressed(Keys.V), keyM = Game.IsKeyPressed(Keys.M);
        bool v = keyV && !_vfKeyV, m = keyM && !_vfKeyM;
        _vfKeyV = keyV; _vfKeyM = keyM;
        if (pad)
        {
            v = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 210);   // INPUT_FRONTEND_RS
            m = i.Alt && hud._legendSel < 0;                                           // square (INPUT_FRONTEND_X)
            if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 209))     // INPUT_FRONTEND_LS
            {
                Vector3 p = Game.Player.Character.Position;
                hud._mapCX = H.WorldToMapX(p.X);
                hud._mapCY = H.WorldToMapY(p.Y);
                H._v3Heading = 0f;
                H.PmSound("NAV_UP_DOWN");
            }
        }
        if (i.Back) { ViCore__PauseMapInputCoreCore(hud, i, f); return; }
        if (v)
        {
            _vf2D = !_vf2D;
            if (_vf2D) H._v3Heading = 0f;
            H.PmSound("NAV_UP_DOWN");
        }
        if (m)
        {
            VfMarker(hud, pad);
            i.Alt = false;   // square adds a marker here, not step 02's remove-waypoint
        }
        ViCore__PauseMapInputCoreCore(hud, i, f);
    }

    static void VfMarker(H hud, bool pad)
    {
        float sx = pad ? GTA6Hud.Lay.CanvasWidth * 0.5f : hud._pmMouseX;
        float sy = pad ? 540f : hud._pmMouseY;
        float wx = H.MapToWorldX(H.ViS2mx2(hud, sx, sy)), wy = H.MapToWorldY(H.ViS2my2(hud, sy));
        if (_vfMarker != 0 && Function.Call<bool>(Hash.DOES_BLIP_EXIST, _vfMarker))
        {
            float dx = wx - _vfMarkX, dy = wy - _vfMarkY;
            new Blip(_vfMarker).Delete();
            _vfMarker = 0;
            if (dx * dx + dy * dy < 60f * 60f / Math.Max(1f, hud._mapZoom)) { H.PmSound("BACK"); return; }
        }
        _vfMarker = Function.Call<int>(Hash.ADD_BLIP_FOR_COORD, wx, wy, 0f);
        _vfMarkX = wx; _vfMarkY = wy;
        Function.Call(Hash.SET_BLIP_SPRITE, _vfMarker, 162);
        Function.Call(Hash.SET_BLIP_COLOUR, _vfMarker, 48);
        H.PmSound("SELECT");
    }
}
