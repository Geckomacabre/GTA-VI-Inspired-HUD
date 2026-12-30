

using System;
using System.Drawing;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViBlipColour
{
    public static bool _viBlipColourDone;
    public static bool _vbcOn;
    public static int _vbcCfgAt;
    public static bool _vbcCfgRead;
    public static int _vbcLogAt;
    public static bool _vbcLogged;

    static bool VbcOn(H h)
    {
        int now = H.VtTick();
        if (!_vbcCfgRead || now - _vbcCfgAt > 2000 || now - _vbcCfgAt < 0)
        {
            _vbcCfgRead = true;
            _vbcCfgAt = now;
            try { _vbcOn = h.Settings.GetValue("PauseMap", "BlipColours", true); } catch { _vbcOn = true; }
        }
        return _vbcOn;
    }

    // GTA's colour for this blip; White (= the VI pin fill) when it is white or near white
    static Color VbcTint(int blip)
    {
        OutputArgument r = new OutputArgument(), g = new OutputArgument(), b = new OutputArgument(), a = new OutputArgument();
        Function.Call(Hash.GET_HUD_COLOUR, Function.Call<int>(Hash.GET_BLIP_HUD_COLOUR, blip), r, g, b, a);
        int R = Math.Max(0, Math.Min(255, r.GetResult<int>()));
        int G = Math.Max(0, Math.Min(255, g.GetResult<int>()));
        int B = Math.Max(0, Math.Min(255, b.GetResult<int>()));
        if (R >= 200 && G >= 200 && B >= 200) return Color.White;
        return Color.FromArgb(255, R, G, B);
    }

    // ---------------------------------------------------------------- the original, plus GTA's colour for every sprite
    public static void GTA6Hud__RefreshMapBlipsCore(H h)
    {
        if (H._mapSprites == null)
        {
            var list = new System.Collections.Generic.List<int>();
            list.Add(1);
            if (h._pmAtlas != null)
            {
                // through the non-generic IDictionary: the patcher can't import Dictionary<string, PmAtlas>.KeyCollection
                foreach (object o in ((System.Collections.IDictionary)h._pmAtlas).Keys)
                {
                    string key = o as string;
                    if (key == null) continue;
                    int result;
                    if (key.StartsWith("B:") && int.TryParse(key.Substring(2), out result)) list.Add(result);
                }
            }
            H._mapSprites = list.ToArray();
            H.ViMapOrder();
        }
        bool colours = VbcOn(h);
        h._mapBlips.Clear();
        int[] sprites = H._mapSprites;
        foreach (int sprite in sprites)
        {
            if (sprite == 8 || sprite == 6) continue;
            int blip = Function.Call<int>(Hash.GET_FIRST_BLIP_INFO_ID, sprite);
            for (int j = 0; j < 300; j++)
            {
                if (blip == 0) break;
                if (!Function.Call<bool>(Hash.DOES_BLIP_EXIST, blip)) break;
                int d = Function.Call<int>(Hash.GET_BLIP_INFO_ID_DISPLAY, blip);
                if (d == 2 || d == 3 || d == 4 || d == 6 || d == 8 || d == 9)
                {
                    GTA.Math.Vector3 v = Function.Call<GTA.Math.Vector3>(Hash.GET_BLIP_INFO_ID_COORD, blip);
                    Color tint = Color.White;
                    if (sprite == 1)
                    {
                        OutputArgument r = new OutputArgument(), g = new OutputArgument(), b = new OutputArgument(), a = new OutputArgument();
                        Function.Call(Hash.GET_HUD_COLOUR, Function.Call<int>(Hash.GET_BLIP_HUD_COLOUR, blip), r, g, b, a);
                        tint = Color.FromArgb(255, r.GetResult<int>(), g.GetResult<int>(), b.GetResult<int>());
                    }
                    else if (colours)
                    {
                        tint = VbcTint(blip);
                    }
                    H.MapBlip mb = new H.MapBlip();
                    mb.X = v.X;
                    mb.Y = v.Y;
                    mb.Sprite = sprite;
                    mb.Tint = tint;
                    h._mapBlips.Add(mb);
                }
                blip = Function.Call<int>(Hash.GET_NEXT_BLIP_INFO_ID, sprite);
            }
        }
        VbcLogCount(h);
    }

    static void VbcLogCount(H h)
    {
        try
        {
            int now = H.VtTick();
            if (_vbcLogged && now - _vbcLogAt < 60000 && now - _vbcLogAt >= 0) return;
            int n = Function.Call<int>(Hash.GET_NUMBER_OF_ACTIVE_BLIPS);
            if (n < 140) return;
            _vbcLogged = true;
            _vbcLogAt = now;
            h.PauseLog("map: " + n + " blips active (GTA's blip_controller makes no new story mission blips while 150 or more are active)");
        }
        catch { }
    }

    // ---------------------------------------------------------------- step 51's pin, filled with GTA's colour
    // c is A(MapBlip.Tint, alpha): white = the VI fill as before; any other colour = GTA's blip colour.
    public static bool GTA6Hud__ViPinBlip(H hud, string key, float cx, float cy, float size, Color c, float rot)
    {
        H._viPinSize = size;
        int sprite;
        if (!H.ViPinHas(hud) || key.Length < 3 || !int.TryParse(key.Substring(2), out sprite))
        {
            return hud.PmIcon(key, cx, cy, size, c, rot);
        }
        bool gta = !(c.R == 255 && c.G == 255 && c.B == 255);
        float badge = size * 1.15f * (H.ViPinPicked(hud, sprite, cx, cy) ? 1.3f : 1f);
        float by = cy - 0.477f * badge;
        hud.PmIcon("I:pin_badge", cx, by, badge, gta ? Color.FromArgb(c.A, c.R, c.G, c.B) : H.ViPinFill(sprite, c.A));
        float gs = badge * 0.72f;
        float gy = by - 0.07f * badge;
        bool dark = gta && (0.299f * c.R + 0.587f * c.G + 0.114f * c.B) < 140f;
        H.PmAtlas value;
        if (!hud._pmAtlas.TryGetValue(key, out value) || value.Tex != "blip0")
        {
            return hud.PmIcon(key, cx, gy, gs, dark ? Color.FromArgb(c.A, 250, 250, 250) : Color.FromArgb(c.A, 18, 18, 22));
        }
        if (!dark) value.Tex = "blip0k";
        hud.PmUv(value, cx - gs * 0.5f, gy - gs * 0.5f, gs, gs, Color.FromArgb(c.A, 255, 255, 255));
        return true;
    }
}
