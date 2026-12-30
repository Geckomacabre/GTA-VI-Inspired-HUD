using System.Collections.Generic;
using System.Drawing;

namespace ViExtras
{
    /// <summary>
    /// The wanted tells lit now, worked out by WantedBox every 250 ms (vice_hud's main loop,
    /// Config.Tick) and shown twice, as on FiveM: in the wanted box, and in the row under
    /// the stars (#tells).
    ///
    /// The row is GTA6Hud's own police icon row, which makes room for itself in the
    /// top-right stack: tells_row_patch points its "any icon on" at Count and its drawing at
    /// DrawRow (both found by name; keep them public and static).
    /// </summary>
    public static class WantedTells
    {
        // style.css .tell (1.3 --w round) and #tells (gap 0.4725 --w), 1080p canvas pixels
        private const float Disc = 24.95f, Pitch = 24.95f + 9.072f;

        private static readonly string[] None = new string[0];
        private static string[] _now = None;

        internal static string[] Now => _now;

        internal static void Set(List<string> tells) => _now = tells == null || tells.Count == 0 ? None : tells.ToArray();

        /// <summary>
        /// GTA VI's CCTV disc in its inactive look (top_right.md 3: "CCTV has a dim inactive look and lights up once a
        /// crime is caught on camera"): cameras are watching, nothing's been caught yet. WantedBox sets it while you're
        /// not wanted, indoors (GTA6Hud's CCTV rule: a building's cameras) with a weapon out. Drawn first, dimmed.
        /// </summary>
        internal static bool CameraIdle;
        private const float IdleAlpha = 0.42f;

        /// <summary>How many tells are lit (GTA6Hud's AnyPoliceIconOn, patched), the idle camera included.</summary>
        public static int Count() => _now.Length + (CameraIdle && _now.Length == 0 ? 1 : 0);

        /// <summary>
        /// #tells, called from GTA6Hud's DrawPoliceRow (patched): the discs in GTA VI's order (WantedBox.Tells),
        /// the last one's right edge on `right`, their tops on `top` (canvas pixels, after
        /// GTA6Hud's own scale and fade for the cluster, which come as `scale` and `alpha`).
        /// </summary>
        public static void DrawRow(float top, float right, float scale, float alpha)
        {
            string[] tells = _now;
            if (alpha <= 0f) return;
            if (tells.Length == 0)
            {
                if (!CameraIdle) return;
                Art.Entry idle = Art.Get("wanted_tell_camera");
                if (idle != null) Art.Draw(idle, right - Disc * scale, top, Color.FromArgb((int)(255 * Num.Clamp01(alpha * IdleAlpha)), 255, 255, 255), scale);
                return;
            }
            Color c = Color.FromArgb((int)(255 * Num.Clamp01(alpha)), 255, 255, 255);
            for (int i = 0; i < tells.Length; i++)
            {
                Art.Entry e = Art.Get("wanted_tell_" + tells[i]);
                if (e == null) continue;
                float x = right - (Disc + (tells.Length - 1 - i) * Pitch) * scale;
                Art.Draw(e, x, top, c, scale);
            }
        }
    }
}
