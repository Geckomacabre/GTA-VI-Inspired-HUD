

using System;
using System.Collections.Generic;
using GTA;
using GTA.Native;

namespace GTA6Hud
{
    internal static class Lay
    {
        public static float CanvasWidth => 1080f;
    }

    internal static class Scene
    {
        public static bool On;

        public static void Tex(string txd, string tex, float x, float y, float w, float h, System.Drawing.Color c, float rot = 0f, bool sprite = false) { }
    }

    internal static class UiFx
    {
        public static System.Drawing.Color Col(System.Drawing.Color c) { return c; }

        public static void Box(ref float x, ref float y, ref float w, ref float h) { }
    }

    public class GTA6Hud : Script
    {
        // ---- existing in GTA6Hud.dll ----
        private void PmTex(string tex, float x, float y, float w, float h, System.Drawing.Color c, float rot = 0f) { }

        private void Rect(float canvasX, float canvasY, float canvasW, float canvasH, System.Drawing.Color color) { }

        private Dictionary<string, int> MiniMapSettings() { return null; }

        // ---- added ----
        private static bool _viMapAsked;

        // 0 by day, 1 at night, in between at dusk and dawn; 0 with MAP DAY/NIGHT off
        private float ViMapNightF()
        {
            Dictionary<string, int> s = MiniMapSettings();
            if (s == null) return 0f;
            int v;
            if (!s.TryGetValue("DayNight", out v) || v == 0) return 0f;
            int day = s.TryGetValue("DayStartsAt", out v) ? v : 6;
            int night = s.TryGetValue("NightStartsAt", out v) ? v : 20;
            bool dusk = !s.TryGetValue("DuskDawn", out v) || v != 0;
            int hour = Function.Call<int>(Hash.GET_CLOCK_HOURS);
            int minute = Function.Call<int>(Hash.GET_CLOCK_MINUTES);
            bool isNight = day > night ? (hour < day && hour >= night) : (hour < day || hour >= night);
            if (!dusk || day >= night) return isNight ? 1f : 0f;
            float t = hour + minute / 60f;
            float duskFrom = night - 0.5f, duskTo = night + 1f, dawnFrom = day - 1f, dawnTo = day + 0.5f;
            if (t >= duskTo || t < dawnFrom) return 1f;
            if (t >= duskFrom) return (t - duskFrom) / (duskTo - duskFrom);
            if (t < dawnTo) return 1f - (t - dawnFrom) / (dawnTo - dawnFrom);
            return 0f;
        }

        private static bool ViMapNightReady()
        {
            if (!_viMapAsked)
            {
                Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, "vix_mapnight", false);
                _viMapAsked = true;
            }
            return Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vix_mapnight");
        }

        // DrawPauseMap's tiles: the day tile, then at night its night version over it
        private void ViMapTex(string tex, float x, float y, float w, float h, System.Drawing.Color c, float rot)
        {
            float f = 0f;
            bool tile = tex != null && tex.Length > 2 && (tex[0] == 'm' || tex[0] == 'd') && tex[1] == '_';
            if (tile) f = ViMapNightF();
            if (f < 0.999f || !tile || !ViMapNightReady()) PmTex(tex, x, y, w, h, c, rot);
            if (!tile || f <= 0.001f || !ViMapNightReady()) return;
            string night = tex.Substring(0, 1) + "n" + tex.Substring(1);
            System.Drawing.Color nc = System.Drawing.Color.FromArgb((int)Math.Round(c.A * Math.Min(1f, f)), c.R, c.G, c.B);
            UiFx.Box(ref x, ref y, ref w, ref h);
            nc = UiFx.Col(nc);
            if (Scene.On)
            {
                Scene.Tex("vix_mapnight", night, x, y, w, h, nc, rot);
                return;
            }
            float cw = Lay.CanvasWidth;
            Function.Call(Hash.DRAW_SPRITE, "vix_mapnight", night, (x + w * 0.5f) / cw, (y + h * 0.5f) / 1080f, w / cw, h / 1080f, rot,
                (int)nc.R, (int)nc.G, (int)nc.B, (int)nc.A, false);
        }

        // DrawPauseMap's sea (its MapSea colour, 72 160 192) goes indigo at night; other rectangles stay as they are
        private void ViMapRect(float x, float y, float w, float h, System.Drawing.Color c)
        {
            if (c.R == 72 && c.G == 160 && c.B == 192 && ViMapNightReady())
            {
                float f = ViMapNightF();
                if (f > 0.001f)
                    c = System.Drawing.Color.FromArgb(c.A, (int)Math.Round(72 + (36 - 72) * f), (int)Math.Round(160 + (36 - 160) * f),
                        (int)Math.Round(192 + (82 - 192) * f));
            }
            Rect(x, y, w, h, c);
        }
    }
}
