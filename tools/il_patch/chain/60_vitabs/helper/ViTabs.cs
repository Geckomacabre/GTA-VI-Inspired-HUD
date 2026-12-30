

using System.Drawing;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;

public static class ViTabs
{
    public static bool _viTabsDone;

    public static void GTA6Hud__VpPillTabs(H hud, string[] tabs, int active, float a)
    {
        float x = 32f;
        float y = 77f;
        float size = 15.5f;
        bool several = tabs != null && tabs.Length > 1;
        if (several) hud.PmIcon(H.UsingPad() ? "I:glyph_l1" : "I:key_vi_Q", x + 14f, y + 16f, 41.6f, H.VpAl(H.get_VpWhite(), a));
        x += 44f;
        int n = tabs == null ? 0 : tabs.Length;
        for (int i = 0; i < n; i++)
        {
            float w = hud.PmMeasure(tabs[i], size, 100);
            if (i == active)
                hud.PmStretch("I:white", x - 2f, y, w + 28f, 32f, H.VpAl(H.get_VpWhite(), a));
            else if (i > 0 && i != active + 1)
                hud.PmStretch("I:white", x - 2f, y + 4f, 1.2f, 24f, Color.FromArgb((int)(70f * a), 255, 255, 255));
            H.VpText(hud, tabs[i], x + 12f, y + 16f - size * 0.5f, size, i == active ? H.VpAl(H.get_VpInk(), a) : Color.FromArgb((int)(255f * a), 240, 232, 244), Alignment.Left, 100);
            x += w + 28f;
        }
        if (several) hud.PmIcon(H.UsingPad() ? "I:glyph_r1" : "I:key_vi_E", x + 16f, y + 16f, 41.6f, H.VpAl(H.get_VpWhite(), a));
    }
}
