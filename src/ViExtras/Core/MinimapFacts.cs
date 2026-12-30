using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using GTA;

namespace ViExtras
{
    /// <summary>
    /// Beta 11: the minimap (ViMinimap.dll) writes no log of its own, so a report of a map that draws wrong (pale or
    /// grey with only the blips, in the wrong place, no icons) comes with nothing to read. Once per session, about
    /// 20 s in, what such a report needs is written to ViExtras.log under [Minimap]: which minimap files are there
    /// (size, date), whether the in-game plugin is loaded, the whole of scripts\MiniMap.settings, the map pictures
    /// switch and folder, how many icon pictures there are, the plugin's last log line, the screen size and the other
    /// .asi plugins in the game folder. Files are only looked at and ViMinimap's own switches are only read; nothing
    /// is changed. ViExtras.ini [Minimap] LogFacts = False: as before (nothing written).
    /// </summary>
    public sealed class MinimapFacts : Script
    {
        private const int AfterSeconds = 20;
        private int _seconds;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandleW(string name);

        [DllImport("kernel32.dll")]
        private static extern ulong GetTickCount64();

        public MinimapFacts()
        {
            Paths.Init(this);
            if (!Config.Get("Minimap", "LogFacts", true)) return;
            Interval = 1000;
            Tick += OnTick;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (Game.IsLoading || ++_seconds < AfterSeconds) return;
            Tick -= OnTick;
            try { Write(); }
            catch (Exception ex) { Log.Write("Minimap", "facts: " + ex.Message); }
        }

        private static void Write()
        {
            string scripts = Paths.Scripts;
            if (string.IsNullOrEmpty(scripts)) return;
            string root = Path.GetDirectoryName(scripts.TrimEnd('\\', '/')) ?? scripts;

            Part("files", () => FileFact(Path.Combine(scripts, "ViMinimap.dll")) + "; " + FileFact(First(root, scripts, "ViMinimap.asi"))
                + "; " + FileFact(Path.Combine(scripts, "ViMap3D.dll")) + "; " + FileFact(Path.Combine(scripts, "GTA6Hud.dll")));
            Part("running", () =>
            {
                bool asi = GetModuleHandleW("ViMinimap.asi") != IntPtr.Zero;
                return "in-game plugin (ViMinimap.asi) " + (asi ? "loaded" : "NOT loaded: the map can only show in its overlay window")
                    + "; ViMinimap " + Statics();
            });
            Part("MiniMap.settings", () =>
            {
                string path = Path.Combine(scripts, "MiniMap.settings");
                if (!File.Exists(path)) return "not there (everything at its default: opacity 85 by day, 50 at night)";
                var sb = new StringBuilder();
                foreach (string raw in File.ReadAllLines(path))
                {
                    string l = raw.Trim();
                    if (l.Length == 0) continue;
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append(l);
                    if (sb.Length > 900) { sb.Append(" ..."); break; }
                }
                return sb.ToString();
            });
            Part("map pictures", () =>
            {
                string v = Config.FileValue(Path.Combine(scripts, "GTA6Hud.ini"), "MapPictures", "Enabled");
                string dir = Path.Combine(scripts, "ViMap");
                string folder = "scripts\\ViMap not there";
                if (Directory.Exists(dir))
                {
                    string[] sets = Directory.GetDirectories(dir);
                    folder = "scripts\\ViMap with " + sets.Length + " folder(s)"
                        + (sets.Length > 0 ? ", " + Directory.GetFiles(sets[0], "*.png").Length + " PNG in " + Path.GetFileName(sets[0]) : "");
                }
                return "[MapPictures] Enabled = " + (v ?? "(no line)") + "; " + folder;
            });
            Part("icons", () =>
            {
                string dir = Path.Combine(scripts, "Hud", "Minimap");
                if (!Directory.Exists(dir)) return "scripts\\Hud\\Minimap NOT there (no icon pictures: blips draw as plain marks)";
                string blips = Path.Combine(dir, "Blips");
                return "scripts\\Hud\\Minimap " + Directory.GetFiles(dir, "*.png").Length + " PNG, Blips "
                    + (Directory.Exists(blips) ? Directory.GetFiles(blips, "*.png").Length + " PNG" : "folder NOT there");
            });
            Part("plugin log", () =>
            {
                string path = First(root, scripts, "MiniMapHudPresent.log");
                if (!File.Exists(path)) return "MiniMapHudPresent.log not there";
                return Path.GetFileName(path) + " " + File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm") + ", last line: " + LastLine(path);
            });
            Part("screen", () =>
            {
                System.Drawing.Size r = GTA.UI.Screen.Resolution;
                return r.Width + " x " + r.Height + "; Windows up " + (GetTickCount64() / 86400000.0).ToString("0.0") + " days";
            });
            Part("other plugins", () =>
            {
                var names = new List<string>();
                foreach (string f in Directory.GetFiles(root, "*.asi"))
                {
                    if (names.Count >= 30) { names.Add("..."); break; }
                    names.Add(Path.GetFileName(f));
                }
                return names.Count == 0 ? "no .asi in the game folder" : string.Join(", ", names);
            });
        }

        // one line of the report; a part that can't be read says so and the rest still gets written
        private static void Part(string what, Func<string> read)
        {
            string text;
            try { text = read(); }
            catch (Exception ex) { text = "can't be read (" + ex.Message + ")"; }
            Log.Write("Minimap", what + ": " + text);
        }

        // the file in the game folder, else in scripts (the first that is there; the game folder's path when neither)
        private static string First(string root, string scripts, string name)
        {
            string a = Path.Combine(root, name), b = Path.Combine(scripts, name);
            return File.Exists(a) || !File.Exists(b) ? a : b;
        }

        private static string FileFact(string path)
        {
            string name = Path.GetFileName(path);
            if (!File.Exists(path)) return name + " NOT there";
            var fi = new FileInfo(path);
            return name + " " + fi.Length + " bytes " + fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm");
        }

        // ViMinimap's own switches as it holds them now (read only): Enabled (off: GTA V's radar), Buildings3D, and
        // whether it draws the map from pictures (_vmOn) instead of its own vector map
        private static string Statics()
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                string n;
                try { n = a.GetName().Name; } catch { continue; }
                if (n == null || !n.StartsWith("ViMinimap", StringComparison.OrdinalIgnoreCase)) continue;
                Type t = a.GetType("MiniMap", false);
                if (t == null) return "loaded, but its MiniMap type wasn't found";
                return "loaded: Enabled " + Static(t, "Enabled") + ", Buildings3D " + Static(t, "Buildings3D") + ", map from pictures " + Static(t, "_vmOn");
            }
            return "NOT loaded (scripts\\ViMinimap.dll missing, blocked or failed to start: see ScriptHookVDotNet.log)";
        }

        private static string Static(Type t, string field)
        {
            try
            {
                FieldInfo f = t.GetField(field, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                return f == null ? "?" : Convert.ToString(f.GetValue(null));
            }
            catch { return "?"; }
        }

        // the last line with text, from the file's last 4 KB (the plugin may still have the file open)
        private static string LastLine(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                int take = (int)Math.Min(4096, fs.Length);
                fs.Seek(-take, SeekOrigin.End);
                var buf = new byte[take];
                int got = fs.Read(buf, 0, take);
                string[] lines = Encoding.UTF8.GetString(buf, 0, got).Split('\n');
                for (int i = lines.Length - 1; i >= 0; i--)
                {
                    string l = lines[i].Trim();
                    if (l.Length > 0) return l.Length > 300 ? l.Substring(0, 300) : l;
                }
            }
            return "(empty)";
        }
    }
}
