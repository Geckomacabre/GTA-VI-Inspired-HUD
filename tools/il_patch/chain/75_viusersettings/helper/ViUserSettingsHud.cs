// GTA6Hud chain step 75: GTA6Hud's part of ViUserSettings (the shared part is src\Shared\ViUserSettings.cs, compiled
// in by ViUserSettings.csproj). The copier puts both into GTA6Hud as one type.
//
// GTA6Hud.ini is synced (UsSync: D + the player's overlay, see the shared file's header) before anything reads it:
//  - the first tick (OnTick: the constructor only hooks events);
//  - the first Settings read (GTA6Hud.Settings, while _configuration is still null: SHVDN's own load);
//  - every ScriptSettings.Load of GTA6Hud.ini in the DLL (redirected to ViUsLoad by the patcher): F10, ViReloadIni,
//    the snapshot of step 54, the one-key helpers (AimRay, CutRoutine, SideNotes, StatsCard...);
//  - VsInit (the saves folder: [Saves] Folder read by hand), ViFrameMode and ViJasonModel (they read the file by hand).
// And captured after every write: ViSaveSettingsCore (the comment-keeping writer behind ViSaveSettings) and every
// ScriptSettings.Save (redirected to ViUsSave).
// A sync runs only when the live or the defaults file changed since the last one (their write times): two or three file
// times per load, otherwise nothing. Without scripts\Hud\Defaults\GTA6Hud.ini (an older package) nothing happens.
using System;
using System.IO;
using GTA;
using H = GTA6Hud.GTA6Hud;

public static partial class ViUserSettings
{
    static bool _viUserSettingsDone;   // the patcher's marker
    static bool _viUsBusy;
    static long _viUsStamp;

    // the write times a sync depends on; 1 = the layer is off (no defaults file)
    static long ViUsFiles(string scripts)
    {
        try
        {
            string d = Path.Combine(Path.Combine(scripts, "Hud", "Defaults"), "GTA6Hud.ini");
            if (!File.Exists(d)) return 1;
            string l = Path.Combine(scripts, "GTA6Hud.ini");
            long live = File.Exists(l) ? File.GetLastWriteTimeUtc(l).Ticks : 2;
            return unchecked(live * 31 + File.GetLastWriteTimeUtc(d).Ticks);
        }
        catch
        {
            return 3;
        }
    }

    static void ViUsEnsure(string scripts)
    {
        if (_viUsBusy || string.IsNullOrEmpty(scripts)) return;
        if (ViUsFiles(scripts) == _viUsStamp) return;
        _viUsBusy = true;
        try
        {
            string r = UsSync(scripts, ViUsRoot(scripts), "GTA6Hud.ini");
            if (r.Length > 0) H.ViLog("settings: " + r);
        }
        catch
        {
        }
        finally
        {
            _viUsBusy = false;
        }
        _viUsStamp = ViUsFiles(scripts);
    }

    // where the overlay is: the saves folder (step 59), or scripts\Hud\User when progress stays in the game folder.
    // With a live ini: VsInit's own answer (GTA6Hud's original, called here directly, so no cycle through the wrapper);
    // a sync never changes [Saves] Folder. With no live ini yet (fresh install, or deleted) [Saves] Folder can't be
    // read, and VsInit isn't run (it would keep that answer for the session): an overlay in Hud\User says Game,
    // otherwise Documents. (A custom absolute [Saves] Folder can't be found without the live ini: that player's
    // overlay is picked up again once the live ini names the folder.)
    static string ViUsRoot(string scripts)
    {
        if (!File.Exists(Path.Combine(scripts, "GTA6Hud.ini")))
        {
            if (File.Exists(Path.Combine(Path.Combine(scripts, "Hud", "User"), "GTA6Hud.ini"))) return null;
            try
            {
                string docs = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
                if (string.IsNullOrEmpty(docs)) return null;
                return Path.Combine(Path.Combine(docs, "Rockstar Games"), Path.Combine(H.VsEnhanced() ? "GTAV Enhanced" : "GTA V", "GTA VI HUD"));
            }
            catch
            {
                return null;
            }
        }
        lock (H.VsLock())
        {
            ViCore__VsInit();
            return H._vsRoot;
        }
    }

    static string ViUsScripts()
    {
        return H.VsScripts();
    }

    // ---- redirected calls

    public static ScriptSettings ViUsLoad(string path)
    {
        try
        {
            if (path != null && string.Equals(Path.GetFileName(path), "GTA6Hud.ini", StringComparison.OrdinalIgnoreCase))
                ViUsEnsure(Path.GetDirectoryName(path));
        }
        catch
        {
        }
        return ScriptSettings.Load(path);
    }

    public static bool ViUsSave(ScriptSettings s)
    {
        bool ok = s.Save();
        ViUsEnsure(ViUsScripts());
        return ok;
    }

    // ---- wrapped methods (ViCore__X is GTA6Hud's own X, kept as XCore)

    public static ScriptSettings ViCore__get_Settings(H hud) { return null; }
    public static ScriptSettings GTA6Hud__get_Settings(H hud)
    {
        if (hud._configuration == null) ViUsEnsure(ViUsScripts());
        return ViCore__get_Settings(hud);
    }

    // the first tick syncs before anything (the constructor only hooks events; the one-key helpers fall back to the game
    // root when the live ini is missing, so on a fresh install it must exist before the first of them runs)
    public static void ViCore__OnTick(H hud, object sender, EventArgs e) { }
    public static void GTA6Hud__OnTick(H hud, object sender, EventArgs e)
    {
        if (_viUsStamp == 0) ViUsEnsure(ViUsScripts());
        ViCore__OnTick(hud, sender, e);
    }

    // the saves folder's first use syncs first (anything may ask for a save path before the first Settings read)
    public static void ViCore__VsInit() { }
    public static void GTA6Hud__VsInit()
    {
        if (!H._vsReady) ViUsEnsure(ViUsScripts());
        ViCore__VsInit();
    }

    public static int ViCore__ViFrameMode() { return 0; }
    public static int GTA6Hud__ViFrameMode()
    {
        if (!H._viFrameRead) ViUsEnsure(ViUsScripts());
        return ViCore__ViFrameMode();
    }

    public static int ViCore__ViJasonModel() { return 0; }
    public static int GTA6Hud__ViJasonModel()
    {
        if (!H._viJasonRead) ViUsEnsure(ViUsScripts());
        return ViCore__ViJasonModel();
    }

    public static bool ViCore__ViSaveSettingsCore(ScriptSettings s) { return false; }
    public static bool GTA6Hud__ViSaveSettingsCore(ScriptSettings s)
    {
        bool ok = ViCore__ViSaveSettingsCore(s);
        ViUsEnsure(ViUsScripts());
        return ok;
    }
}
