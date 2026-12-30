

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GTA;
using H = GTA6Hud.GTA6Hud;

public static class ViQuietFeed
{
    static bool _viQuietFeedDone;   // the patcher's marker
    static bool _viQfRead;
    static Dictionary<string, bool> _viQfWhole;
    static List<string> _viQfStart;
    static List<string> _viQfEnd;

    static void ViQfRead()
    {
        if (_viQfRead) return;
        _viQfRead = true;
        _viQuietFeedDone = true;
        try
        {
            string dir = null;
            try { dir = Path.GetDirectoryName(new Uri(typeof(H).Assembly.CodeBase).LocalPath); } catch { }
            if (dir == null || !File.Exists(Path.Combine(dir, "GTA6Hud.ini"))) dir = AppDomain.CurrentDomain.BaseDirectory;
            ScriptSettings s = ScriptSettings.Load(Path.Combine(dir, "GTA6Hud.ini"));
            string v = s.GetValue("Notifications", "CutRoutine", "true");
            if (v != null && (v.Trim().Equals("false", StringComparison.OrdinalIgnoreCase) || v.Trim() == "0")) return;
            string list = Path.Combine(Path.Combine(Path.Combine(dir, "Hud"), "Data"), "quietfeed.txt");
            if (!File.Exists(list)) return;
            Dictionary<string, bool> whole = new Dictionary<string, bool>();   // string keys: ordinal already
            List<string> start = new List<string>();
            List<string> end = new List<string>();
            string[] lines = File.ReadAllLines(list);
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].Trim();
                if (l.Length < 3) continue;
                char kind = l[0];
                string text = kind == '^' ? ViQfPlain(l.Substring(1)).TrimStart() : ViQfPlain(l.Substring(1));
                if (text.Length == 0) continue;
                if (kind == '=') whole[text] = true;
                else if (kind == '^') start.Add(text);
                else if (kind == '$') end.Add(text);
            }
            _viQfWhole = whole;
            _viQfStart = start;
            _viQfEnd = end;
        }
        catch
        {
            _viQfWhole = null;
            _viQfStart = null;
        }
    }

    // the text without ~x~ colour codes, trimmed
    static string ViQfPlain(string s)
    {
        if (s == null) return "";
        StringBuilder b = new StringBuilder(s.Length);
        int i = 0;
        while (i < s.Length)
        {
            if (s[i] == '~')
            {
                int end = s.IndexOf('~', i + 1);
                if (end > i && end - i <= 4) { i = end + 1; continue; }
            }
            b.Append(s[i]);
            i++;
        }
        return b.ToString().Trim();
    }

    public static bool ViQfCut(string message)
    {
        ViQfRead();
        if (_viQfWhole == null || string.IsNullOrEmpty(message)) return false;
        string plain = ViQfPlain(message);
        if (_viQfWhole.ContainsKey(plain)) return true;
        for (int i = 0; i < _viQfStart.Count; i++)
            if (plain.StartsWith(_viQfStart[i], StringComparison.Ordinal)) return true;
        for (int i = 0; i < _viQfEnd.Count; i++)
            if (plain.EndsWith(_viQfEnd[i], StringComparison.Ordinal)) return true;
        return false;
    }

    public static void GTA6Hud__Notify(string message)
    {
        if (ViQfCut(message)) return;
        ViCore__Notify(message);
    }

    public static void ViCore__Notify(string message) { }
}
