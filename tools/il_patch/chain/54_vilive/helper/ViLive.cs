// GTA6Hud chain step 54 (2026-12-03, on 2ba4b17d = step 53b): GTA6Hud.ini read again while playing, and the hold-V
// menu's ALL OPTIONS row (opens ViExtras' HUD OPTIONS).
//  - Every second GTA6Hud looks at GTA6Hud.ini's write time. Changed by anything but GTA6Hud's own save: it loads the
//    file again and applies it the way F10 does (Ref, the [Hud]/[Menus]/[Gameplay] switches, colours, consumables,
//    controller style, text ratios, music, the kill / crash cameras; the [SlimJim] / [KeyCloner] / [KeyRemap] keys follow
//    because they re-read whenever the settings object changes). No notification.
//  - GTA6Hud's own saves (ViSaveSettings) write only the keys GTA6Hud changed since it loaded the file, onto the file as
//    it is now, so an edit made meanwhile (HUD OPTIONS) is never written back over.
//  - ALL OPTIONS: the last row, there only if ViExtras.dll sits next to GTA6Hud.dll. It sets
//    ViExtras.HudOptionsBridge.OpenRequested (found by reflection); while HudOptionsBridge.IsOpen the hold-V menu stays shut.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using GTA;
using H = GTA6Hud.GTA6Hud;
using R = GTA6Hud.Ref;

public static class ViLive
{
    public static bool _viLiveDone;
    public static int _vlPollAt;
    public static DateTime _vlStamp;
    public static object _vlSnapFrom;
    public static Dictionary<string, string> _vlSnap;
    public static FieldInfo _vbOpen, _vbIsOpen;
    public static int _vbLookAt;
    public static int _vlAllRow;   // 1: the row is there (ViExtras.dll found at load), 2: not

    static string IniPath(H hud)
    {
        try { return Path.Combine(hud.BaseDirectory, "GTA6Hud.ini"); } catch { return null; }
    }

    // (lower case: the copier can't carry a Dictionary built with a comparer)
    static string Key(string sec, string key) => (sec + "\n" + key).ToLowerInvariant();

    // the file's values as they are now, "section\nkey" -> value
    static Dictionary<string, string> Snap(string path)
    {
        var d = new Dictionary<string, string>();
        ScriptSettings f = ScriptSettings.Load(path);
        foreach (string sec in f.GetAllSectionNames())
            foreach (string key in f.GetAllKeyNames(sec))
                d[Key(sec, key)] = f.GetValue(sec, key, "");
        return d;
    }

    static void EnsureSnap(H hud, string path)
    {
        ScriptSettings s = hud.Settings;
        if (_vlSnap != null && ReferenceEquals(s, _vlSnapFrom)) return;
        try { _vlSnap = File.Exists(path) ? Snap(path) : new Dictionary<string, string>(); }
        catch { _vlSnap = null; }
        _vlSnapFrom = s;
    }

    // F10's reload, without the notification, plus the settings EnsureAssets reads once that a menu row can change
    public static void ViReloadIni(H hud, string path)
    {
        hud._configuration = ScriptSettings.Load(path);
        ScriptSettings s = hud.Settings;
        H.ViRefLoad(s);
        GTA6Hud.RefColor.Load(s);
        hud._consumables.Configure(s);
        GTA6Hud.ControllerIcons.Style = s.GetValue<string>("Controller", "Style", "Auto");
        hud._capToLineRatio = Math.Max(0.1f, Math.Min(2f, R.Number(s, "Text", "CapToLineRatio", 0.72f)));
        hud._textTopPadRatio = R.Number(s, "Text", "TextTopPadRatio", 0.16f);
        hud._killCameraEnabled = s.GetValue<bool>("Cinematics", "KillCamera", true);
        hud._crashCameraEnabled = s.GetValue<bool>("Cinematics", "CrashCamera", true);
        if (!R.MusicEnabled) hud._music.Stop();
        EnsureSnap(hud, path);
    }

    static void Poll(H hud)
    {
        int now = Environment.TickCount;
        if (now - _vlPollAt < 1000 && now - _vlPollAt >= 0) return;
        _vlPollAt = now;
        string path = IniPath(hud);
        if (path == null || !hud._assetsReady) return;
        try
        {
            if (!File.Exists(path)) return;
            EnsureSnap(hud, path);
            DateTime t = File.GetLastWriteTimeUtc(path);
            if (_vlStamp == default(DateTime)) { _vlStamp = t; return; }
            if (t == _vlStamp) return;
            _vlStamp = t;
            ViReloadIni(hud, path);
        }
        catch { }
    }

    // GTA6Hud's save: only its own changes since the load go onto the file as it is now
    public static bool ViCore__ViSaveSettings(ScriptSettings s) { return false; }
    public static bool GTA6Hud__ViSaveSettings(ScriptSettings s)
    {
        H hud = H._viTgHud;
        string path = hud == null ? null : IniPath(hud);
        if (s == null || path == null || !ReferenceEquals(s, hud.Settings) || !File.Exists(path)) return ViCore__ViSaveSettings(s);
        try
        {
            EnsureSnap(hud, path);
            if (_vlSnap == null) return ViCore__ViSaveSettings(s);
            bool theirs = _vlStamp != default(DateTime) && File.GetLastWriteTimeUtc(path) != _vlStamp;
            ScriptSettings disk = ScriptSettings.Load(path);
            int n = 0;
            foreach (string sec in s.GetAllSectionNames())
                foreach (string key in s.GetAllKeyNames(sec))
                {
                    string v = s.GetValue(sec, key, "");
                    string was;
                    if (_vlSnap.TryGetValue(Key(sec, key), out was) && was == v) continue;
                    disk.SetValue(sec, key, v);
                    _vlSnap[Key(sec, key)] = v;
                    n++;
                }
            bool ok = n == 0 || ViCore__ViSaveSettings(disk);
            // an edit by someone else since the last look: leave the stamp, so the next poll loads it
            if (!theirs) _vlStamp = File.GetLastWriteTimeUtc(path);
            return ok;
        }
        catch
        {
            return ViCore__ViSaveSettings(s);
        }
    }

    // ---- ViExtras' HUD OPTIONS ----

    static bool Bridge()
    {
        if (_vbOpen != null) return true;
        int now = Environment.TickCount;
        if (_vbLookAt != 0 && now - _vbLookAt < 5000 && now - _vbLookAt >= 0) return false;
        _vbLookAt = now == 0 ? 1 : now;
        try
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = a.GetType("ViExtras.HudOptionsBridge", false);
                if (t == null) continue;
                FieldInfo open = t.GetField("OpenRequested", BindingFlags.Public | BindingFlags.Static);
                FieldInfo isOpen = t.GetField("IsOpen", BindingFlags.Public | BindingFlags.Static);
                if (open == null || open.FieldType != typeof(bool)) return false;
                _vbIsOpen = isOpen != null && isOpen.FieldType == typeof(bool) ? isOpen : null;
                _vbOpen = open;
                return true;
            }
        }
        catch { }
        return false;
    }

    static bool HudOptionsOpen()
    {
        try { return Bridge() && _vbIsOpen != null && (bool)_vbIsOpen.GetValue(null); } catch { return false; }
    }

    // every tick (TickCore calls it whatever the menu's state): the poll, and the menu kept shut under HUD OPTIONS
    public static void ViCore__UpdateAndDrawSettingsMenu(H hud, Ped player) { }
    public static void GTA6Hud__UpdateAndDrawSettingsMenu(H hud, Ped player)
    {
        Poll(hud);
        if (HudOptionsOpen())
        {
            hud._settingsOpen = false;
            hud._settingsOpenHeld = false;
            hud._settingsHeldFor = 0f;
            return;
        }
        ViCore__UpdateAndDrawSettingsMenu(hud, player);
    }

    static bool ExtrasThere()
    {
        try
        {
            string dir = Path.GetDirectoryName(typeof(H).Assembly.Location);
            return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "ViExtras.dll"));
        }
        catch { return false; }
    }

    // the static constructor's two calls: one more label and row (28) when ViExtras is installed
    public static string[] ViLiveLabels(string[] labels)
    {
        string[] a = H.ViMenuLabels(labels);
        _vlAllRow = 2;
        if (a.Length != 28 || !ExtrasThere()) return a;
        string[] b = new string[29];
        Array.Copy(a, b, 28);
        b[28] = "ALL OPTIONS";
        _vlAllRow = 1;
        return b;
    }

    public static int[] ViLiveRows(int[] rows, int labels)
    {
        if (labels != 29) return H.ViMenuRows(rows, labels);
        int[] a = H.ViMenuRows(rows, 28);
        int[] b = new int[a.Length + 1];
        Array.Copy(a, b, a.Length);
        b[a.Length] = 28;
        return b;
    }

    public static string ViLiveValue(H hud, int i)
    {
        if (i == 28) return "OPEN";
        return H.ViMenuValue(hud, i);
    }

    public static void ViLiveToggle(H hud, int i)
    {
        if (i != 28) { hud.SettingsToggle(i); return; }
        if (!Bridge())
        {
            H.Notify("HUD OPTIONS isn't loaded (ViExtras)");
            return;
        }
        hud._settingsOpen = false;
        try { if (H.ViPauseOpen) hud.ClosePauseMenu(false); } catch { }
        try { _vbOpen.SetValue(null, true); } catch { }
    }
}
