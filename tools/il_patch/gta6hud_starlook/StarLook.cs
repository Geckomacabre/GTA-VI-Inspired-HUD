

using System.Drawing;
using GTA;

namespace GTA6Hud
{
    public class GTA6Hud : Script
    {
        // ---- existing in GTA6Hud.dll ----
        private enum KitAnchor
        {
            Left,
            Centre,
            Right
        }

        private static int _viStarLook;

        private bool KitReady() { return false; }

        private void DrawWantedStars(float rowTop, Wanted wanted) { }

        private int DisplayedWantedLevel(Wanted wanted) { return 0; }

        private void PmTexAt(string tex, float x, float y, float w, float h, Color c) { }

        private static float KX(float x, KitAnchor a) { return x; }

        // ---- added ----
        private static bool _viStarGreyHollow;

        // ---- replaced ----
        private static void ViStarsRow(GTA6Hud hud, float rowTop, Wanted wanted, int heat)
        {
            int look = _viStarLook;
            if (look <= 0 || !hud.KitReady())
            {
                if (wanted.WantedLevel > 0) hud.DrawWantedStars(rowTop, wanted);
                return;
            }
            int level = wanted.WantedLevel > 0 ? hud.DisplayedWantedLevel(wanted) : heat;
            string tex = null;
            Color tint = Color.White;
            switch (look)
            {
                case 1:
                    tex = "hud_star_filled";
                    break;
                case 2:
                    tex = "hud_star_searching";
                    break;
                case 3:
                    tex = "hud_star_filled";
                    tint = Color.FromArgb(255, 150, 150, 158);   // GTA VI's grey star, measured (152, 153, 165)
                    break;
                case 4:
                    tex = "hud_star_filled";
                    tint = Color.FromArgb(255, 100, 12, 28);     // GTA VI's heat star, measured about (95, 9, 24)
                    break;
                case 5:
                    tex = "hud_star_searching";
                    tint = Color.FromArgb(255, 150, 24, 40);
                    break;
                case 7:
                    tex = "hud_star_searching";
                    tint = Color.FromArgb(255, 150, 150, 158);
                    break;
            }
            float y = rowTop * 1.6023738f;
            float right = KX(1890f, KitAnchor.Right);
            for (int i = 0; i < 6; i++)
            {
                float x = right - 28f - 36f * i;
                if (tex != null && i < level) hud.PmTexAt(tex, x, y, 28f, 28f, tint);
                else hud.PmTexAt("hud_star_empty", x, y, 28f, 28f, Color.White);
            }
        }
    }
}
