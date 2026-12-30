

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using H = GTA6Hud.GTA6Hud;

public static class ViDupKeys
{
    public static bool _viDupKeysDone;

    // ---------------------------------------------------------------- duplicate keys

    public static string ViCore__UsSyncCore(string scripts, string saveRoot, string name, string dPath) { return null; }
    public static string GTA6Hud__UsSyncCore(string scripts, string saveRoot, string name, string dPath)
    {
        string said = null;
        try
        {
            if (string.Equals(name, "GTA6Hud.ini", StringComparison.OrdinalIgnoreCase)) said = VdkFold(scripts, saveRoot, name, dPath);
        }
        catch (Exception ex) { said = name + ": duplicate settings not folded: " + ex.Message; }
        string r = ViCore__UsSyncCore(scripts, saveRoot, name, dPath);
        if (said == null) return r;
        if (r == null || r.Length == 0) return said;
        return r + "; " + said;
    }

    // Every "section\nkey" (lower case) of an ini with its line, the section copy it's in (0 = the first [Section]
    // block of that name) and its value; the lines of `lines` (UsReadLines: the last element is the line break).
    static void VdkScan(List<string> lines, List<string> keys, List<int> at, List<int> copy, List<string> vals)
    {
        List<string> seen = new List<string>();
        List<int> seenN = new List<int>();
        string sec = "";
        int secCopy = 0;
        for (int i = 0; i < lines.Count - 1; i++)
        {
            string t = H.UsBare(lines[i]);
            if (H.UsComment(t)) continue;
            if (t.StartsWith("[") && t.EndsWith("]"))
            {
                sec = t.Substring(1, t.Length - 2).Trim();
                string low = sec.ToLowerInvariant();
                int s = seen.IndexOf(low);
                if (s < 0) { seen.Add(low); seenN.Add(0); secCopy = 0; }
                else { seenN[s] = seenN[s] + 1; secCopy = seenN[s]; }
                continue;
            }
            int eq = t.IndexOf('=');
            if (eq <= 0 || sec.Length == 0) continue;
            keys.Add((sec + "\n" + t.Substring(0, eq).Trim()).ToLowerInvariant());
            at.Add(i);
            copy.Add(secCopy);
            vals.Add(t.Substring(eq + 1).Trim());
        }
    }

    static string VdkFold(string scripts, string saveRoot, string name, string dPath)
    {
        string lPath = Path.Combine(scripts, name);
        if (!File.Exists(lPath)) return null;
        List<string> l = H.UsReadLines(lPath);
        List<string> lk = new List<string>(), lv = new List<string>();
        List<int> la = new List<int>(), lc = new List<int>();
        VdkScan(l, lk, la, lc, lv);

        // the switch: the first [Settings] FixDuplicateKeys line, as every reader takes it
        int sw = lk.IndexOf("settings\nfixduplicatekeys");
        if (sw >= 0 && string.Equals(lv[sw], "false", StringComparison.OrdinalIgnoreCase)) return null;

        // what's documented (the shipped defaults): which keys, and in which copy of their section
        List<string> dk = new List<string>(), dv = new List<string>();
        List<int> da = new List<int>(), dc = new List<int>();
        if (File.Exists(dPath)) VdkScan(H.UsReadLines(dPath), dk, da, dc, dv);

        List<int> drop = new List<int>();
        int folded = 0;
        for (int i = 0; i < lk.Count; i++)
        {
            string key = lk[i];
            if (lk.IndexOf(key) != i) continue;   // seen before
            List<int> hits = new List<int>();
            for (int j = i; j < lk.Count; j++) if (lk[j] == key) hits.Add(j);
            if (hits.Count < 2) continue;
            // the line kept: the one in the documented copy of the section, else the first; its value: the first
            // line's, the one in effect until now
            int keep = hits[0];
            int di = dk.IndexOf(key);
            if (di >= 0)
                for (int h = 0; h < hits.Count; h++) if (lc[hits[h]] == dc[di]) { keep = hits[h]; break; }
            VdkPut(l, la[keep], VdkBare(lv[hits[0]]));
            lv[keep] = VdkBare(lv[hits[0]]);
            for (int h = 0; h < hits.Count; h++) if (hits[h] != keep) drop.Add(la[hits[h]]);
            folded++;
        }

        // F9's own names for documented switches (GTA6Hud's ViK reads the first and only then the second)
        string[] pairs = new string[] {
            "hud\nstatusbars", "settings\nstatusbars", "hud\nprompts", "interact\nenabled", "hud\nhelpbox", "helptext\nenabled",
            "hud\nlocation", "location\nenabled", "hud\nvehiclecard", "vehiclecard\nenabled", "menus\npausemenu", "pausemenu\nenabled",
            "menus\natm", "topright\natmenabled", "menus\ninteractionmenuonm", "settingsmenu\nreplacesinteractionmenu",
            "menus\ncharacterwheel", "swap\nenabled", "menus\ncustoms", "customs\nenabled" };
        for (int p = 0; p + 1 < pairs.Length; p += 2)
        {
            int f9 = lk.IndexOf(pairs[p]);
            if (f9 < 0 || dk.Contains(pairs[p]) || !dk.Contains(pairs[p + 1])) continue;
            // the documented line, and not one that's going
            int doc = -1;
            for (int j = 0; j < lk.Count; j++) if (lk[j] == pairs[p + 1] && !drop.Contains(la[j])) { doc = j; break; }
            if (doc < 0) continue;
            string v = VdkBare(lv[f9]).ToLowerInvariant();
            bool on = v == "true" || v == "1";
            if (!on && v != "false" && v != "0") continue;   // not a value GTA6Hud takes: left alone
            VdkPut(l, la[doc], on ? "True" : "False");
            for (int j = 0; j < lk.Count; j++) if (lk[j] == pairs[p] && !drop.Contains(la[j])) drop.Add(la[j]);
            folded++;
        }

        if (folded == 0) return null;
        drop.Sort();
        for (int i = drop.Count - 1; i >= 0; i--) l.RemoveAt(drop[i]);
        H.UsWriteLines(lPath, l);
        return name + ": " + folded + " settings written twice folded into one line each";
    }

    // a value without its inline "; comment"
    static string VdkBare(string v)
    {
        int c = v.IndexOf(';');
        return (c >= 0 ? v.Substring(0, c) : v).Trim();
    }

    // line i's value, the key as written and an inline "; comment" kept; a line that has it already isn't touched
    static void VdkPut(List<string> l, int i, string val)
    {
        string old = l[i];
        int eq = old.IndexOf('=');
        if (H.UsSameValue(VdkBare(old.Substring(eq + 1)), val)) return;
        int c = old.IndexOf(';', eq + 1);
        l[i] = old.Substring(0, eq + 1) + " " + val + (c > 0 ? " " + old.Substring(c) : "");
    }

    // ---------------------------------------------------------------- OTHER PLACES icon

    public static bool GTA6Hud__PmIcon(H h, string key, float cx, float cy, float size, Color c, float rot)
    {
        if (H._viInLegend && key != null && key.Length > 2 && key[0] == 'B' && key[1] == ':')
        {
            int sprite;
            if (int.TryParse(key.Substring(2), out sprite))
            {
                if (H.ViHasFilter(sprite) && H.ViPmfReady())
                {
                    H.ViTex("vix_pmfilter", "pmf_" + sprite, cx - size * 0.5f, cy - size * 0.5f, size, size, c, rot);
                    return true;
                }
                if (sprite == 1)
                {
                    if (h.PmIconCore(key, cx, cy, size, c, rot)) return true;
                    // OTHER PLACES (step 102): no picture for sprite 1; drawn like those blips on the map
                    h.PmIconCore("I:disc", cx, cy, size * 0.62f, Color.FromArgb((int)(c.A * 0.8f), 0, 0, 0), 0f);
                    h.PmIconCore("I:disc", cx, cy, size * 0.5f, c, 0f);
                    return true;
                }
            }
        }
        return h.PmIconCore(key, cx, cy, size, c, rot);
    }
}
