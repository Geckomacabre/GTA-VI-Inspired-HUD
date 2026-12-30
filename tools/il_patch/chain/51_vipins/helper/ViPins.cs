

using System;
using System.Drawing;
using H = GTA6Hud.GTA6Hud;

public static class ViPins
{
    static bool _viPinsDone;   // the patcher's marker
    static float _viPinSize;   // the blip loop's size (num5) this frame, for the picked ring's pulse

    // pin_badge.png (128 x 128): body x 14..114, y 8..102 (r 18), tail tip y ~125 with the outline
    const float PinTex = 1.15f;     // texture size / the blip size the loop asks for (22..34 px -> body 20..31 px)
    const float PinTip = 0.477f;    // tip below the texture centre, in texture sizes
    const float PinBody = 0.07f;    // body centre above the texture centre, in texture sizes
    const float PinIcon = 0.72f;    // icon cell size, in texture sizes (blip0 cells pad the glyph: ~0.55 of the texture drawn)
    const float PinPicked = 1.3f;   // the picked pin's scale

    static bool ViPinHas(H hud) { return hud._pmAtlas != null && hud._pmAtlas.ContainsKey("I:pin_badge"); }

    static Color ViPinFill(int sprite, int a)
    {
        switch (sprite)
        {
            case 73: case 71: case 75: return Color.FromArgb(a, 242, 208, 206);                    // clothes, barbers, tattoo
            case 617: case 500: case 374: case 677: case 616: case 618: case 140:                   // robbery targets, dealer
                return Color.FromArgb(a, 118, 206, 118);
        }
        return Color.FromArgb(a, 226, 232, 244);
    }

    static bool ViPinPicked(H hud, int sprite, float cx, float cy)
    {
        if (!hud._legendTarget || hud._legendSel < 0 || hud._legendSel >= hud._legend.Count || hud._legend[hud._legendSel].sprite != sprite) return false;
        float tx = H.ViMsx2(hud, H.WorldToMapX(hud._legendTX), H.WorldToMapY(hud._legendTY)), ty = H.ViMsy2(hud, H.WorldToMapY(hud._legendTY));
        return Math.Abs(tx - cx) < 1.5f && Math.Abs(ty - cy) < 1.5f;
    }

    public static bool ViPinBlip(H hud, string key, float cx, float cy, float size, Color c, float rot)
    {
        _viPinSize = size;
        int sprite;
        if (!ViPinHas(hud) || key.Length < 3 || !int.TryParse(key.Substring(2), out sprite)) return hud.PmIcon(key, cx, cy, size, c, rot);
        float t = size * PinTex * (ViPinPicked(hud, sprite, cx, cy) ? PinPicked : 1f);
        float by = cy - PinTip * t;
        hud.PmIcon("I:pin_badge", cx, by, t, ViPinFill(sprite, c.A), 0f);
        // the icon: blip0k is blip0 as VI's black glyphs (no outline, no backing square), same layout, so the same UVs
        float s = t * PinIcon, iy = by - PinBody * t;
        H.PmAtlas g;
        if (!hud._pmAtlas.TryGetValue(key, out g) || g.Tex != "blip0") return hud.PmIcon(key, cx, iy, s, Color.FromArgb(c.A, 18, 18, 22), 0f);
        g.Tex = "blip0k";
        hud.PmUv(g, cx - s * 0.5f, iy - s * 0.5f, s, s, Color.FromArgb(c.A, 255, 255, 255), 0f);
        return true;
    }

    public static bool ViPinRing(H hud, string key, float cx, float cy, float size, Color c, float rot)
    {
        if (!ViPinHas(hud) || _viPinSize <= 0f) return hud.PmIcon(key, cx, cy, size, c, rot);
        float pulse = size / (_viPinSize + 18f);
        float t = _viPinSize * PinTex * PinPicked;
        return hud.PmIcon("I:target_ring", cx, cy - (PinTip + PinBody) * t, t * 1.6f * pulse, Color.FromArgb(c.A, 64, 226, 200), 0f);
    }
}
