

using System;
using System.Collections.Generic;
using System.Drawing;
using GTA;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;
using HN = GTA6Hud;

public static class ViBrief
{
    static bool _viBriefDone;   // the patcher's marker

    // the log, oldest first: kind 0 dialogue, 1 help, 2 objective
    static List<int> _viBrKind;
    static List<string> _viBrWho;
    static List<string> _viBrText;
    static List<int> _viBrTint;
    static string _viBrLastSub;
    static string _viBrLastHelp;
    static string _viBrLastObj;
    static int _viBrFilter;

    static void ViCore__DrawSubtitles(H hud) { }

    static H.PmInput ViCore__ReadPauseInput(H hud) { return default(H.PmInput); }

    static void ViBrAdd(int kind, string who, string text, Color tint)
    {
        if (_viBrKind == null)
        {
            _viBrKind = new List<int>();
            _viBrWho = new List<string>();
            _viBrText = new List<string>();
            _viBrTint = new List<int>();
        }
        _viBrKind.Add(kind);
        _viBrWho.Add(who ?? "");
        _viBrText.Add(text);
        _viBrTint.Add(tint.ToArgb());
        if (_viBrKind.Count > 60)
        {
            _viBrKind.RemoveAt(0);
            _viBrWho.RemoveAt(0);
            _viBrText.RemoveAt(0);
            _viBrTint.RemoveAt(0);
        }
    }

    // who is speaking: the player, a cop, or someone else near, and the name's tint
    static void ViBrSpeaker(out string who, out Color tint)
    {
        who = "Local";
        tint = Color.FromArgb(255, 205, 205, 215);
        Ped me = Game.Player.Character;
        if (me == null || !me.Exists()) return;
        if (Function.Call<bool>(Hash.IS_ANY_SPEECH_PLAYING, me))
        {
            if (H.IsLucia(me))
            {
                who = "Lucia";
                tint = Color.FromArgb(255, 242, 115, 177);
                return;
            }
            Model m = me.Model;
            if (m == new Model(PedHash.Michael)) who = "Michael";
            else if (m == new Model(PedHash.Franklin)) who = "Franklin";
            else if (m == new Model(PedHash.Trevor)) who = "Trevor";
            else who = "You";
            tint = Color.FromArgb(255, 96, 190, 250);
            return;
        }
        Ped[] near = World.GetNearbyPeds(me, 30f);
        for (int i = 0; i < near.Length; i++)
        {
            Ped p = near[i];
            if (p == null || !p.Exists() || !Function.Call<bool>(Hash.IS_ANY_SPEECH_PLAYING, p)) continue;
            int type = Function.Call<int>(Hash.GET_PED_TYPE, p);
            if (type == 6 || type == 27)
            {
                who = "Cops";
                tint = Color.FromArgb(255, 233, 140, 82);
            }
            return;
        }
    }

    static void ViBrCapture(H hud)
    {
        float alpha;
        string sub = HN.Subtitles.Current(out alpha);
        if (sub != null && sub != _viBrLastSub)
        {
            string who;
            Color tint;
            ViBrSpeaker(out who, out tint);
            ViBrAdd(0, who, sub, tint);
        }
        _viBrLastSub = sub;
        string help = (hud._help.Active && !string.IsNullOrEmpty(hud._help.Text)) ? hud._help.Text
            : ((Game.GameTime < hud._tipUntil) ? hud._tipText : null);
        if (!string.IsNullOrEmpty(help) && help != _viBrLastHelp) ViBrAdd(1, "", help, Color.White);
        _viBrLastHelp = help;
        string obj = hud._briefLines.Count > 0 ? hud._briefLines[0] : null;
        if (!string.IsNullOrEmpty(obj) && obj != _viBrLastObj) ViBrAdd(2, "", obj, Color.White);
        _viBrLastObj = obj;
    }

    public static void GTA6Hud__DrawSubtitles(H hud)
    {
        try { ViBrCapture(hud); }
        catch { }
        ViCore__DrawSubtitles(hud);
    }

    public static H.PmInput GTA6Hud__ReadPauseInput(H hud)
    {
        H.PmInput i = ViCore__ReadPauseInput(hud);
        if (hud._pmPage != 1 || H._viQuitOpen) return i;
        int was = _viBrFilter;
        if (i.Left) _viBrFilter = (_viBrFilter + 3) % 4;
        if (i.Right) _viBrFilter = (_viBrFilter + 1) % 4;
        if (!H.UsingPad() && i.Click && i.Mx >= 32f && i.Mx <= 512f && i.My >= 174f && i.My < 174f + 4f * 66f)
        {
            _viBrFilter = Math.Max(0, Math.Min(3, (int)((i.My - 174f) / 66f)));
            i.Click = false;
        }
        if (_viBrFilter != was)
        {
            hud._pmScroll = 0;
            H.PmSound("NAV_LEFT_RIGHT");
        }
        return i;
    }

    static bool ViBrShows(int kind)
    {
        if (_viBrFilter == 0) return true;
        if (_viBrFilter == 1) return kind == 0;
        if (_viBrFilter == 2) return kind == 1;
        return kind == 2;
    }

    public static void GTA6Hud__VpDrawBrief(H hud, float W, float a)
    {
        string[] filters = { "All", "Dialogue", "Help Text", "Objective Text" };
        for (int f = 0; f < 4; f++)
        {
            float fy = 174f + 66f * f;
            bool on = f == _viBrFilter;
            if (on) H.VpSelBar(hud, 32f, fy, 480f, 64f, a, 0.6f);
            H.VpText(hud, filters[f], 48f, fy + 22.85f, 18.3f, on ? H.VpAl(H.get_VpInk(), a) : H.VpAl(H.get_VpWhite(), a), Alignment.Left, 101);
        }
        float x = W * 0.48f;
        float top = 174f;
        H.VpHeaderLine(hud, x, top, W - 64f - x, a);
        hud.PmText((hud._briefTitle != null) ? hud._briefTitle.ToUpperInvariant() : "FREE ROAM", x, top + 26f, 22f, H.VpAl(H.get_VpWhite(), a), Alignment.Left, 100, false);
        float y = top + 80f;
        var rows = new List<int>();
        if (_viBrKind != null)
            for (int k = _viBrKind.Count - 1; k >= 0; k--)
                if (ViBrShows(_viBrKind[k])) rows.Add(k);
        if (rows.Count == 0)
        {
            H.VpText(hud, "Nothing here yet.", x, y, 15.2f, H.VpAl(H.get_VpWhite(), a), Alignment.Left, 101);
            H.VpText(hud, "What is said, the help you get and a mission's objectives are listed here.", x, y + 40f, 15.2f, H.VpAl(H.get_VpWhite(), a * 0.6f), Alignment.Left, 101);
            return;
        }
        hud._pmScroll = Math.Max(0, Math.Min(hud._pmScroll, rows.Count - 1));
        for (int r = hud._pmScroll; r < rows.Count; r++)
        {
            if (!(y < 940f)) break;
            int k = rows[r];
            float shade = (r == hud._pmScroll) ? 1f : 0.85f;
            int kind = _viBrKind[k];
            string label;
            Color lc;
            if (kind == 0)
            {
                label = _viBrWho[k] + ":";
                Color t = Color.FromArgb(_viBrTint[k]);
                lc = Color.FromArgb((int)(255f * a * shade), t.R, t.G, t.B);
            }
            else if (kind == 1)
            {
                label = "Help:";
                lc = Color.FromArgb((int)(255f * a * shade), 170, 196, 232);
            }
            else
            {
                label = "Objective:";
                lc = Color.FromArgb((int)(255f * a * shade), 230, 190, 96);
            }
            float lw = hud.PmText(label, x, y, 15.2f, lc, Alignment.Left, 101, false);
            int lines = hud.DrawGtaText(_viBrText[k], x + lw + 8f, y, 15.2f, 34f, W - 80f - x - lw, 3, (int)(255f * a * shade), false);
            y += (float)Math.Max(1, lines) * 34f + 42f;
        }
    }
}
