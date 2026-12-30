

using System;
using System.Drawing;
using H = GTA6Hud.GTA6Hud;
using HN = GTA6Hud;

public static class ViProgress
{
    static bool _viProgressDone;   // the patcher's marker

    static void ViCore__DrawChallengesPage(H hud, HN.PauseLayout.Frame f, float a, float slide) { }

    public static void GTA6Hud__DrawChallengesPage(H hud, HN.PauseLayout.Frame f, float a, float slide)
    {
        ViCore__DrawChallengesPage(hud, f, a, slide);
        try { ViPgCounter(hud, f, a); }
        catch { }
    }

    static void ViPgCounter(H hud, HN.PauseLayout.Frame f, float a)
    {
        HN.ChState s = hud._chUi;
        HN.ChModel m = hud._chModel;
        HN.IChUi u = hud._pmChUi;
        if (s == null || m == null || u == null || m.Cats == null) return;
        if (s.Tab != 0 || s.InCat || m.Cats.Count < 2) return;
        int n = Math.Max(0, Math.Min(m.Cats.Count - 1, s.Card)) + 1;
        string left = n.ToString();
        string right = "/  " + m.Cats.Count;
        float cap = f.L(20f);
        float gap = f.L(8f);
        float wl = u.Measure(left, cap, 100);
        float wr = u.Measure(right, cap, 100);
        float x = f.PX(960f) - (wl + gap + wr) * 0.5f;
        float y = f.PY(906f);
        u.Text(left, x, y, cap, Color.FromArgb((int)(255f * a * 0.9f), 255, 255, 255), 0, 100, false);
        u.Text(right, x + wl + gap, y, cap, Color.FromArgb((int)(255f * a * 0.5f), 255, 255, 255), 0, 100, false);
    }
}
