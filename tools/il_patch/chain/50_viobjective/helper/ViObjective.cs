

using System;
using System.Collections.Generic;
using System.Drawing;
using GTA;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;
using HN = GTA6Hud;

public static class ViObjective
{
    static bool _viObjectiveDone;   // the patcher's marker

    public static void GTA6Hud__DrawObjectiveCore(H hud)
    {
        H.ViRobSteps(hud);
        if (hud._objective == null) return;
        if (Game.GameTime > hud._objectiveUntil)
        {
            hud._objective = null;
            return;
        }
        if (Function.Call<bool>(Hash.IS_MESSAGE_BEING_DISPLAYED)) return;
        float fade = Math.Min(1f, (float)(Game.GameTime - hud._objectiveSince) / 250f);
        List<string> parts = new List<string>();
        List<bool> pink = new List<bool>();
        string text = hud._objective;
        while (text.Length > 0)
        {
            int p = text.IndexOf("~p~", StringComparison.Ordinal);
            if (p < 0)
            {
                parts.Add(text);
                pink.Add(false);
                break;
            }
            if (p > 0)
            {
                parts.Add(text.Substring(0, p));
                pink.Add(false);
            }
            text = text.Substring(p + 3);
            int s = text.IndexOf("~s~", StringComparison.Ordinal);
            if (s < 0)
            {
                parts.Add(text);
                pink.Add(true);
                break;
            }
            parts.Add(text.Substring(0, s));
            pink.Add(true);
            text = text.Substring(s + 3);
        }
        if (hud.KitReady())
        {
            float total = 0f;
            float[] w = new float[parts.Count];
            for (int i = 0; i < parts.Count; i++)
            {
                w[i] = hud.KitMeasure(parts[i], 'M', 26f, 0f);
                total += w[i];
            }
            float x = 960f - total * 0.5f;
            int al = (int)(255f * fade);
            for (int j = 0; j < parts.Count; j++)
            {
                Color c = pink[j] ? Color.FromArgb(al, 255, 133, 188) : Color.FromArgb(al, 255, 255, 255);
                hud.KitText(parts[j], 'M', 26f, x + 1.5f, 1017.5f, w[j], 45f, Color.FromArgb((int)((float)al * 0.6f), 0, 0, 0), 0, H.KitAnchor.Centre, 0f);
                hud.KitText(parts[j], 'M', 26f, x, 1016f, w[j], 45f, c, 0, H.KitAnchor.Centre, 0f);
                x += w[j];
            }
            return;
        }
        float cap = 14.353704f;
        float sum = 0f;
        float[] w2 = new float[parts.Count];
        for (int k = 0; k < parts.Count; k++)
        {
            w2[k] = hud.MeasureText(parts[k], cap, GTA.UI.Font.ChaletLondon);
            sum += w2[k];
        }
        float x2 = HN.Lay.CanvasWidth * 0.5f - sum * 0.5f;
        float y2 = hud.TextTopU(631.563f, cap);
        int al2 = (int)(255f * fade);
        for (int l = 0; l < parts.Count; l++)
        {
            Color color = pink[l] ? Color.FromArgb(al2, H.ObjectivePink) : Color.FromArgb(al2, 244, 244, 244);
            hud.DrawText(parts[l], x2 + 1.8f, y2 + 1.8f, cap, Color.FromArgb((int)((float)al2 * 0.75f), 0, 0, 0), Alignment.Left, GTA.UI.Font.ChaletLondon, false);
            hud.DrawText(parts[l], x2 + 0.7f, y2, cap, color, Alignment.Left, GTA.UI.Font.ChaletLondon, false);
            hud.DrawText(parts[l], x2, y2, cap, color, Alignment.Left, GTA.UI.Font.ChaletLondon, false);
            x2 += w2[l];
        }
    }
}
