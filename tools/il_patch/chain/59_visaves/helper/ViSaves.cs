

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using H = GTA6Hud.GTA6Hud;

public static class ViSaves
{
    public static bool _viSavesDone;
    public static string _vsRoot;
    public static string _vsShown;
    public static bool _vsReady;
    public static object _vsLock;
    public static HashSet<string> _vsDone;
    public static string _vsScripts;
    public static string _vsNote;

    static object VsLock()
    {
        if (_vsLock == null) Interlocked.CompareExchange(ref _vsLock, new object(), null);
        return _vsLock;
    }

    static string VsScripts()
    {
        if (_vsScripts != null) return _vsScripts;
        try { _vsScripts = Path.GetDirectoryName(typeof(H).Assembly.Location); } catch { }
        if (string.IsNullOrEmpty(_vsScripts)) _vsScripts = "";
        return _vsScripts;
    }

    // [Saves] Folder from GTA6Hud.ini, read straight from the file (null when absent)
    static string VsSetting(string scripts)
    {
        try
        {
            string ini = Path.Combine(scripts, "GTA6Hud.ini");
            if (!File.Exists(ini)) return null;
            bool inSaves = false;
            foreach (string raw in File.ReadAllLines(ini))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;
                if (line[0] == '[')
                {
                    inSaves = string.Equals(line, "[Saves]", StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                if (!inSaves) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                if (!string.Equals(line.Substring(0, eq).Trim(), "Folder", StringComparison.OrdinalIgnoreCase)) continue;
                return line.Substring(eq + 1).Trim().Trim('"');
            }
        }
        catch { }
        return null;
    }

    static bool VsEnhanced()
    {
        try { return Process.GetCurrentProcess().ProcessName.IndexOf("Enhanced", StringComparison.OrdinalIgnoreCase) >= 0; }
        catch { return false; }
    }

    // works out SaveRoot once (under the lock)
    static void VsInit()
    {
        if (_vsReady) return;
        string scripts = VsScripts();
        string setting = VsSetting(scripts);
        string root = null, docs = null, why = null;
        if (setting != null && string.Equals(setting, "Game", StringComparison.OrdinalIgnoreCase))
        {
            _vsRoot = null;
            _vsShown = "GAME FOLDER";
            _vsReady = true;
            return;
        }
        if (!string.IsNullOrEmpty(setting) && Path.IsPathRooted(setting)) root = setting;
        else
        {
            try { docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } catch { }
            if (string.IsNullOrEmpty(docs)) why = "no Documents folder";
            else root = Path.Combine(docs, "Rockstar Games", VsEnhanced() ? "GTAV Enhanced" : "GTA V", "GTA VI HUD");
        }
        if (root != null)
        {
            try
            {
                Directory.CreateDirectory(root);
                string probe = Path.Combine(root, ".probe_" + Process.GetCurrentProcess().Id + ".tmp");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
            }
            catch (Exception ex)
            {
                why = ex.GetType().Name + ": " + ex.Message;
                root = null;
            }
        }
        if (root == null)
        {
            _vsRoot = null;
            _vsShown = "GAME FOLDER";
            _vsNote = "Saves stay in the game folder this session: " + (setting != null && setting.Length > 0 ? "the [Saves] folder" : "Documents") + " can't be written (" + why + ")";
            try
            {
                File.AppendAllText(Path.Combine(scripts, "GTA6Hud.saves.log"), DateTime.Now.ToString("s") + "  " + _vsNote + Environment.NewLine);
            }
            catch { }
        }
        else
        {
            _vsRoot = root;
            string shown = root;
            if (docs != null && root.StartsWith(docs, StringComparison.OrdinalIgnoreCase)) shown = "DOCUMENTS" + root.Substring(docs.Length);
            _vsShown = shown.ToUpperInvariant();
        }
        _vsReady = true;
    }

    // HudPaths.SaveRoot / SaveRootShown's getters (the patcher adds the properties)
    internal static string VsPropSaveRoot()
    {
        try { lock (VsLock()) { VsInit(); return _vsRoot; } } catch { return null; }
    }

    internal static string VsPropSaveRootShown()
    {
        try { lock (VsLock()) { VsInit(); return _vsShown ?? "GAME FOLDER"; } } catch { return "GAME FOLDER"; }
    }

    // a progress file's path: under SaveRoot (copied there from the game folder the first time), else as it was
    internal static string ViState(string full)
    {
        if (string.IsNullOrEmpty(full)) return full;
        try
        {
            lock (VsLock())
            {
                VsInit();
                if (_vsRoot == null) return full;
                string scripts = VsScripts();
                if (scripts.Length == 0 || full.Length <= scripts.Length + 1
                    || !full.StartsWith(scripts, StringComparison.OrdinalIgnoreCase)
                    || (full[scripts.Length] != '\\' && full[scripts.Length] != '/'))
                    return full;
                string mapped = Path.Combine(_vsRoot, full.Substring(scripts.Length + 1));
                if (_vsDone == null) _vsDone = new HashSet<string>();
                string key = mapped.ToLowerInvariant();
                if (!_vsDone.Contains(key))
                {
                    _vsDone.Add(key);
                    try
                    {
                        string dir = Path.GetDirectoryName(mapped);
                        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                        if (!File.Exists(mapped) && File.Exists(full)) File.Copy(full, mapped, false);
                    }
                    catch { }
                }
                return mapped;
            }
        }
        catch
        {
            return full;
        }
    }

    // HudPaths.Save: <root>\Save\<file>, through ViState; the folder made as before
    public static string HudPaths__Save(string root, string file)
    {
        string old = Path.Combine(root, "Save");
        string path = ViState(Path.Combine(old, file));
        try
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && dir != _vsSaveMade)
            {
                Directory.CreateDirectory(dir);
                _vsSaveMade = dir;
            }
        }
        catch { }
        return path;
    }

    public static string _vsSaveMade;

    // the 8 progress files outside Save: their final Path.Combine, mapped
    internal static string ViStateP2(string a, string b) { return ViState(Path.Combine(a, b)); }
    internal static string ViStateP3(string a, string b, string c) { return ViState(Path.Combine(a, b, c)); }

    // the fallback's feed line, once, from the script's own tick
    public static void ViCore__TrackCashPickups(H hud, GTA.Ped player) { }
    public static void GTA6Hud__TrackCashPickups(H hud, GTA.Ped player)
    {
        string note = _vsNote;
        if (note != null)
        {
            _vsNote = null;
            try { H.Notify(note); } catch { }
        }
        ViCore__TrackCashPickups(hud, player);
    }
}
