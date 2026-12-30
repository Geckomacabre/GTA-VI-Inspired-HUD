using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace ViExtras
{

    internal static class SideNotes
    {
        private static bool _loaded, _on;
        private static readonly HashSet<string> Whole = new HashSet<string>(StringComparer.Ordinal);
        private static readonly List<string> Start = new List<string>();
        private static readonly List<string> End = new List<string>();
        private static MethodInfo _notice;
        private static object _hud;
        private static Func<string, bool> _take;   // GTA6Hud step 43's ViSnTake: its own list, with the icons
        private static bool _takeLooked;

        /// <summary>True when the message was shown as a side note (and so isn't for the feed).</summary>
        public static bool Take(string text)
        {
            try
            {
                if (!_loaded) Load();
                if (!_on || string.IsNullOrEmpty(text)) return false;
                Func<string, bool> take = Take43();
                if (take != null) return take(text);
                string plain = Plain(text);
                if (!Match(plain)) return false;
                if (!Bind()) return false;
                _notice.Invoke(_hud, new object[] { Tr.T(plain) });
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("SideNotes", ex.Message);
                _on = false;
                return false;
            }
        }

        private static void Load()
        {
            _loaded = true;
            _on = Config.Get("Notes", "SideNotes", true);
            if (!_on || Paths.Scripts == null) return;
            string path = Path.Combine(Paths.Scripts, "Hud", "Data", "sidenotes.txt");
            if (!File.Exists(path)) { _on = false; return; }
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length < 2 || line[0] == '#') continue;
                string body = line.Substring(1);
                int bar = body.LastIndexOf('|');   // an icon name for GTA6Hud step 43
                if (bar >= 0) body = body.Substring(0, bar);
                if (line[0] == '=') Whole.Add(body);
                else if (line[0] == '^') Start.Add(body);
                else if (line[0] == '$') End.Add(body);
            }
            _on = Whole.Count + Start.Count + End.Count > 0;
        }

        private static bool Match(string plain)
        {
            if (Whole.Contains(plain)) return true;
            for (int i = 0; i < Start.Count; i++) if (plain.StartsWith(Start[i], StringComparison.Ordinal)) return true;
            for (int i = 0; i < End.Count; i++) if (plain.EndsWith(End[i], StringComparison.Ordinal)) return true;
            return false;
        }

        // the text without GTA's colour codes (~r~, ~s~, ~h~ ...)
        private static string Plain(string s)
        {
            if (s.IndexOf('~') < 0) return s.Trim();
            var b = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '~')
                {
                    int j = s.IndexOf('~', i + 1);
                    if (j > i && j - i <= 4) { i = j; continue; }
                }
                b.Append(s[i]);
            }
            return b.ToString().Trim();
        }

        private static Func<string, bool> Take43()
        {
            if (_take != null || _takeLooked) return _take;
            object hud = HudBridge.Gta6Hud();
            if (hud == null) return null;
            _takeLooked = true;
            MethodInfo m = hud.GetType().GetMethod("ViSnTake", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                null, new[] { typeof(string) }, null);
            if (m != null && m.ReturnType == typeof(bool))
            {
                try { _take = (Func<string, bool>)Delegate.CreateDelegate(typeof(Func<string, bool>), m); } catch { }
            }
            return _take;
        }

        private static bool Bind()
        {
            object hud = HudBridge.Gta6Hud();
            if (hud == null) return false;
            if (_notice != null && ReferenceEquals(hud, _hud)) return true;
            MethodInfo m = hud.GetType().GetMethod("InventoryNotice", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null, new[] { typeof(string) }, null);
            if (m == null) return false;
            _notice = m;
            _hud = hud;
            return true;
        }
    }
}
