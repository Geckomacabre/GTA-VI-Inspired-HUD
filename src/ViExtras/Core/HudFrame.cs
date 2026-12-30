using System;
using System.IO;

namespace ViExtras
{
    /// <summary>
    /// 3.0: the one HUD frame every part of the HUD agrees on (GTA6Hud, ViExtras, ViCustoms and ViMinimap).
    ///
    /// On a screen wider than 16:9 (by more than 1 %) the HUD lays out in a 16:9 frame, 1920 x 1080 canvas px, centred
    /// on the screen, the way GTA VI keeps its HUD on an ultrawide screen; things placed from the world (markers over
    /// people, blips, doors) stay where they are on the screen, and full-screen fills (the vignette, cinema bars, dims)
    /// still cover the whole screen. GTA's safe zone (Display > Safezone Size) is taken inside the frame, so the HUD's
    /// margin is the same on every screen shape. On 16:9 the frame is the screen. On a narrower screen (16:10, 4:3)
    /// there's no frame: the HUD lays out on the whole screen (1080 x its shape wide), as before.
    ///
    /// GTA6Hud.ini [Ultrawide] HudFrame = Auto (the default: framed when wider than 16:9 + 1 %), On (framed on any
    /// screen wider than 16:9), Off (never: the HUD at the screen's edges). Every mod reads that one key.
    ///
    /// Pure arithmetic, no game calls: the layout harness (tools\hudframe) compiles this same file. GTA6Hud's chain step
    /// 26 (ViHudFrame) and ViMinimap's viminimap_frame step carry the same formulas; the harness checks them against these.
    /// </summary>
    internal static class HudFrame
    {
        public const float FrameW = 1920f;
        public const float H = 1080f;
        public const float Wide = 16f / 9f;
        public const int Auto = 0, On = 1, Off = 2;

        /// <summary>Auto / On / Off (or 0 / 1 / 2, True / False) as a mode; anything else is Auto.</summary>
        public static int Parse(string v)
        {
            v = (v ?? "").Trim();
            if (v.Equals("On", StringComparison.OrdinalIgnoreCase) || v.Equals("True", StringComparison.OrdinalIgnoreCase) || v == "1") return On;
            if (v.Equals("Off", StringComparison.OrdinalIgnoreCase) || v.Equals("False", StringComparison.OrdinalIgnoreCase) || v == "0") return Off;
            return Auto;
        }

        /// <summary>The mode set in GTA6Hud.ini (a plain read of [Ultrawide] HudFrame; Auto when it isn't there).</summary>
        public static int ReadMode(string gta6HudIni)
        {
            try
            {
                UserLayer.SyncPath(gta6HudIni);   // the 3.0 settings layer (Base.cs)
                if (gta6HudIni == null || !File.Exists(gta6HudIni)) return Auto;
                bool inSection = false;
                foreach (string raw in File.ReadAllLines(gta6HudIni))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("[")) { inSection = line.Equals("[Ultrawide]", StringComparison.OrdinalIgnoreCase); continue; }
                    if (!inSection) continue;
                    int eq = line.IndexOf('=');
                    if (eq > 0 && line.Substring(0, eq).Trim().Equals("HudFrame", StringComparison.OrdinalIgnoreCase)) return Parse(line.Substring(eq + 1));
                }
            }
            catch { }
            return Auto;
        }

        /// <summary>True when the HUD lays out in the centred 16:9 frame on a screen of this shape (width / height).</summary>
        public static bool Framed(float aspect, int mode)
        {
            if (mode == Off) return false;
            if (mode == On) return aspect > Wide * 1.0005f;
            return aspect > Wide * 1.01f;
        }

        /// <summary>The whole screen's width in canvas px (1080 high).</summary>
        public static float ScreenW(float aspect) => H * aspect;

        /// <summary>The width the HUD lays out in: 1920 when framed, the screen's otherwise.</summary>
        public static float LayoutW(float aspect, int mode) => Framed(aspect, mode) ? FrameW : ScreenW(aspect);

        /// <summary>How far the frame's left edge is in from the screen's, canvas px (0 when not framed).</summary>
        public static float X0(float aspect, int mode) => Framed(aspect, mode) ? (ScreenW(aspect) - FrameW) * 0.5f : 0f;

        /// <summary>
        /// ViMinimap's overlay, in window pixels: how far right of where it was (at the screen's left safe-zone edge) the
        /// map goes, so it sits at the frame's safe-zone edge, where GTA6Hud puts its column (the card over the map).
        /// The safe-zone margin is taken off the frame's width, not the screen's: (W - Wf) x safe / 2.
        /// </summary>
        public static int MinimapShift(int clientW, int clientH, float safe, int mode)
        {
            if (clientH <= 0) return 0;
            float aspect = (float)clientW / clientH;
            if (!Framed(aspect, mode)) return 0;
            if (safe < 0.5f || safe > 1f) safe = 1f;
            float frameW = clientH * Wide;
            return (int)Math.Round((clientW - frameW) * safe * 0.5f);
        }
    }
}
