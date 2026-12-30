using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ViExtras
{

    internal static class Senders
    {
        private const string Default = "Notice";
        private static bool _loaded, _on;
        private static readonly List<KeyValuePair<string, string>> Rules = new List<KeyValuePair<string, string>>();

        /// <summary>shown with its sender in front, the sender found from message (the English text the rules are
        /// written for; shown may be its translation).</summary>
        public static string Tag(string message, string shown)
        {
            try
            {
                if (!_loaded) Load();
                if (!_on || string.IsNullOrEmpty(shown)) return shown;
                return Of(Plain(message ?? "")) + "|" + shown;
            }
            catch (Exception ex)
            {
                Log.Write("Senders", ex.Message);
                _on = false;
                return shown;
            }
        }

        private static string Of(string plain)
        {
            string low = plain.ToLowerInvariant();
            foreach (KeyValuePair<string, string> r in Rules)
            {
                string body = r.Value.Substring(1);
                switch (r.Value[0])
                {
                    case '^': if (low.StartsWith(body, StringComparison.Ordinal)) return r.Key; break;
                    case '=': if (low == body) return r.Key; break;
                    case '$': if (low.EndsWith(body, StringComparison.Ordinal)) return r.Key; break;
                    case '~': if (low.IndexOf(body, StringComparison.Ordinal) >= 0) return r.Key; break;
                }
            }
            return Default;
        }

        // the text without GTA's colour codes (~g~, ~s~, ~HUD_COLOUR_x~ up to 4 letters), as SideNotes reads it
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

        private static void Load()
        {
            _loaded = true;
            _on = Config.Get("Notes", "Senders", true);
            if (!_on || Paths.Scripts == null) return;
            string path = Path.Combine(Paths.Scripts, "Hud", "Data", "senders.txt");
            if (!File.Exists(path)) { _on = false; return; }
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int tab = line.IndexOf('\t');
                if (tab <= 0 || tab > 24) continue;
                string who = line.Substring(0, tab).Trim(), rule = line.Substring(tab + 1).Trim();
                if (who.Length == 0 || who.IndexOf('|') >= 0 || rule.Length < 2 || "^=$~".IndexOf(rule[0]) < 0) continue;
                Rules.Add(new KeyValuePair<string, string>(who, rule[0] + rule.Substring(1).ToLowerInvariant()));
            }
            Log.Write("Senders", Rules.Count + " sender rules");
        }
    }
}
