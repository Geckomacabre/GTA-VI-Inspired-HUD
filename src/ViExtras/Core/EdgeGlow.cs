using System;
using System.Collections.Generic;
using System.Drawing;
using GTA;
using GTA.Math;
using GTA.Native;

namespace ViExtras
{

    internal static class EdgeGlow
    {
        public const int Frames = 75;
        public const float Fps = 15f;
        private static readonly Dictionary<string, string[]> Names = new Dictionary<string, string[]>(StringComparer.Ordinal);

        private static string[] NamesOf(string prefix)
        {
            if (Names.TryGetValue(prefix, out string[] n)) return n;
            n = new string[Frames];
            for (int i = 0; i < Frames; i++) n[i] = prefix + i.ToString("D3");
            Names[prefix] = n;
            return n;
        }

        /// <summary>Whether the glow's pictures are there (the first frame is listed in an Art manifest).</summary>
        public static bool Have(string prefix) => Art.Get(NamesOf(prefix)[0]) != null;

        private static float _show = -1f, _policeShow = -1f, _heliShow = -1f;
        private static float HeliShow => _heliShow >= 0f ? _heliShow
            : (_heliShow = Num.Clamp(Config.Get("EdgeGlow", "HeliShow", Show), 0.05f, 1f));
        private static float Show => _show >= 0f ? _show : (_show = Num.Clamp(Config.Get("EdgeGlow", "Show", 0.38f), 0.05f, 1f));
        private static float PoliceShow => _policeShow >= 0f ? _policeShow
            : (_policeShow = Num.Clamp(Config.Get("EdgeGlow", "PoliceShow", 0.28f), 0.05f, 1f));

        public static void Draw(string prefix, long ms, float relDeg, float size, float alpha, bool police = false)
        {
            if (alpha <= 0.003f || size <= 1f) return;
            float show = police ? PoliceShow : Show;
            Perimeter(relDeg, out float px, out float py, out float nx, out float ny);
            if (ny > 0f)
            {
                float left = Num.Clamp01(0.5f + relDeg / 30f);
                float y = TopSide * Canvas.H;
                Side(prefix, ms, Canvas.FromScreen(0f), y, true, size, alpha * left, show);
                Side(prefix, ms, Canvas.FromScreen(Canvas.RealW), y, false, size, alpha * (1f - left), show);
                return;
            }
            if (nx != 0f)
            {
                Side(prefix, ms, px, py, nx > 0f, size, alpha, show);
                return;
            }
            Art.Entry e = Frame(prefix, ms);
            if (e == null) return;
            // the bottom edge: the card as it is, its top inner
            float t0 = e.BoxY / e.H, t1 = (e.BoxY + e.BoxH) / e.H;
            if (e.BoxH <= 0f) { t0 = 0f; t1 = 1f; }
            float inset = show * (t1 - t0) * size - (0.5f - t0) * size;
            Canvas.Image(e.Path, px, py - inset, size, size, Canvas.Alpha(Color.White, Num.Clamp01(alpha)), true, 0f);
        }

        // how high on the side a glow from straight ahead shows (share of the height from the top)
        private const float TopSide = 0.22f;

        // a side edge: the quarter-turned frames, as they are on the left, half turned on the right; their right side
        // (the card's top before the turn) is inner on both
        private static void Side(string prefix, long ms, float px, float py, bool left, float size, float alpha, float show)
        {
            if (alpha <= 0.003f) return;
            Art.Entry e = Frame(prefix + "l_", ms);
            if (e == null) return;
            float l0 = e.BoxX / e.W, l1 = (e.BoxX + e.BoxW) / e.W;
            if (e.BoxW <= 0f) { l0 = 0f; l1 = 1f; }
            float inset = show * (l1 - l0) * size - (l1 - 0.5f) * size;
            Canvas.Image(e.Path, left ? px + inset : px - inset, py, size, size, Canvas.Alpha(Color.White, Num.Clamp01(alpha)),
                true, left ? 0f : 180f);
        }

        public static void DrawTop(string prefix, long ms, float relDeg, float size, float alpha)
        {
            if (alpha <= 0.003f || size <= 1f) return;
            Art.Entry e = Frame(prefix, ms);
            if (e == null) return;
            // by the bearing's sine: no jump from one corner to the other as a helicopter behind you crosses 180 degrees
            float x = Canvas.FromScreen((0.5f - (float)Math.Sin(relDeg * Math.PI / 180.0) * 0.42f) * Canvas.RealW);
            float t0 = e.BoxY / e.H, t1 = (e.BoxY + e.BoxH) / e.H;
            if (e.BoxH <= 0f) { t0 = 0f; t1 = 1f; }
            float inset = HeliShow * (t1 - t0) * size - (0.5f - t0) * size;
            Canvas.Image(e.Path, x, inset, size, size, Canvas.Alpha(Color.White, Num.Clamp01(alpha)), true, 180f);
        }

        private static Art.Entry Frame(string prefix, long ms)
        {
            int f = (int)((ms < 0 ? 0 : ms) * Fps / 1000L % Frames);
            return Art.Get(NamesOf(prefix)[f]);
        }

        /// <summary>The bearing of a point from the player, against the camera: 0 ahead, positive to the left (degrees).</summary>
        public static float Bearing(Vector3 from, Vector3 to)
        {
            float camHeading = Function.Call<Vector3>(Hash.GET_GAMEPLAY_CAM_ROT, 2).Z;
            float dx = to.X - from.X, dy = to.Y - from.Y;
            return Normalise((float)(Math.Atan2(-dx, dy) * 180.0 / Math.PI) - camHeading);
        }

        public static float Normalise(float deg)
        {
            while (deg > 180f) deg -= 360f;
            while (deg < -180f) deg += 360f;
            return deg;
        }

        /// <summary>Where a bearing meets the screen's edge (canvas px), and the edge's inward direction.</summary>
        public static void Perimeter(float relDeg, out float x, out float y, out float nx, out float ny)
        {
            double rad = relDeg * Math.PI / 180.0;
            double dx = -Math.Sin(rad), dy = -Math.Cos(rad);
            double t = 1.0 / Math.Max(Math.Max(Math.Abs(dx), Math.Abs(dy)), 0.0001);
            x = Canvas.FromScreen((float)(50.0 + dx * t * 50.0) / 100f * Canvas.RealW);
            y = (float)(50.0 + dy * t * 50.0) / 100f * Canvas.H;
            if (Math.Abs(dx) >= Math.Abs(dy)) { nx = dx < 0 ? 1f : -1f; ny = 0f; }
            else { nx = 0f; ny = dy < 0 ? 1f : -1f; }
        }

        /// <summary>Whether the screen is free for a glow (no pause, cover, cutscene, shop camera...).</summary>
        public static bool ScreenFree() =>
            !(HudBridge.Paused || ScreenCover.Covered || HudBridge.Busy || HudBridge.HudMenuOpen || CrashCam.IsPlaying || Binoculars.IsActive
              || Function.Call<bool>(Hash.IS_HUD_HIDDEN) || Function.Call<bool>(Hash.IS_CUTSCENE_ACTIVE));
    }
}
