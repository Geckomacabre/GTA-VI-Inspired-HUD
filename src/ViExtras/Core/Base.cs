using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using GTA;

namespace ViExtras
{
    /// <summary>Where the extras live: scripts\ViExtras.ini and scripts\ViExtras\.</summary>
    internal static class Paths
    {
        public static string Scripts { get; private set; }
        public static string Root => Path.Combine(Scripts, "ViExtras");
        public static string Art(string name) => Path.Combine(Root, "Art", name);
        private static string _saveDir;
        private static long _saveRetryAt;

        /// <summary>
        /// A progress file under ViExtras\Save (ViExtras, ViCustoms, ViCrouch: Name's own files there too), in the
        /// saves folder (State). The folder is made once a session (SaveFile.Write makes it again if it goes
        /// meanwhile); one Windows won't let us write to yet is asked for again every few seconds rather than failing
        /// whoever wanted the path.
        /// </summary>
        public static string Save(string name)
        {
            string file = State(Path.Combine("ViExtras", "Save", name));
            string dir = Path.GetDirectoryName(file);
            if (_saveDir != dir && RealTime.Ms >= _saveRetryAt)
            {
                try
                {
                    Directory.CreateDirectory(dir);
                    _saveDir = dir;
                }
                catch (Exception ex)
                {
                    _saveRetryAt = RealTime.Ms + 5000;
                    Log.Write(Name, "can't make " + dir + " yet: " + ex.Message);
                }
            }
            return file;
        }

        // ---------------------------------------------------------------- the saves folder (3.0 saves folder.md)
        // Progress lives outside the game folder, one folder per edition, beside GTA's own saves:
        // Documents\Rockstar Games\GTA V\GTA VI HUD (Legacy) or ...\GTAV Enhanced\GTA VI HUD (Enhanced), with the
        // same relative paths as under scripts\ (scripts\X -> SaveRoot\X). GTA6Hud.ini [Saves] Folder: empty =
        // Documents, Game = the game folder as before, an absolute path = that folder. GTA6Hud's HudPaths.SaveRoot
        // (step 59) is the one answer when it's loaded; without it the same rules are worked out here.
        private static readonly object SaveGate = new object();
        private static readonly HashSet<string> _stateDone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> _stateOld = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool _rootKnown;
        private static string _saveRoot, _saveRootShown;

        public static string SaveRoot { get { Root0(); return _saveRoot; } }

        /// <summary>The saves folder as HUD OPTIONS shows it: DOCUMENTS\ROCKSTAR GAMES\GTA V\GTA VI HUD, GAME FOLDER...</summary>
        public static string SaveRootShown { get { Root0(); return _saveRootShown; } }

        /// <summary>Where the saves folder came from: "GTA6Hud" (its HudPaths) or "ViExtras" (worked out here).</summary>
        public static string SaveRootFrom { get; private set; }

        public static string SaveRootFailed { get; private set; }

        /// <summary>
        /// A progress file's path, given as it was under scripts\ (@"ViExtras\Save\x.txt", @"Hud\Save\x.txt"): the
        /// same path under SaveRoot. The first time a path is asked for in a session, a file only the game folder has
        /// is copied over (never moved: the old one stays, for a downgrade). The new path's folder is made. The old
        /// path when there's no saves folder, and for that session when a file there couldn't be copied (so the game
        /// folder's progress is still what's read and written, not a fresh file over it).
        /// </summary>
        public static string State(string relativeToScripts)
        {
            string old = Path.Combine(Scripts ?? ".", relativeToScripts);
            string root = SaveRoot;
            if (root == null) return old;
            string now = Path.Combine(root, relativeToScripts);
            lock (SaveGate)
            {
                if (_stateDone.Contains(now)) return now;
                if (_stateOld.Contains(now)) return old;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(now));
                    if (!File.Exists(now) && File.Exists(old))
                    {
                        File.Copy(old, now, false);
                        Log.Write(Name, "saves: copied " + relativeToScripts + " from the game folder");
                    }
                    _stateDone.Add(now);
                }
                catch (Exception ex)
                {
                    // a file that's there now (another DLL copied it first) is fine as it is; else the game folder's
                    // for this path, this session
                    if (File.Exists(now)) _stateDone.Add(now);
                    else
                    {
                        Log.Write(Name, "saves: " + relativeToScripts + " not copied (" + ex.Message + "); the game folder's this session");
                        _stateOld.Add(now);
                    }
                }
                if (_stateOld.Contains(now)) return old;
            }
            return now;
        }

        private static void Root0()
        {
            if (_rootKnown) return;
            lock (SaveGate)
            {
                if (_rootKnown) return;
                if (!FromGta6Hud()) OwnRoot();
                _rootKnown = true;
                Log.Write(Name, "saves: " + (_saveRoot ?? "the game folder") + " (" + SaveRootFrom
                    + (SaveRootFailed != null ? "; Documents can't be written: " + SaveRootFailed : "") + ")");
            }
        }

        // GTA6Hud's HudPaths.SaveRoot and SaveRootShown (step 59), when GTA6Hud is loaded and has them.
        private static bool FromGta6Hud()
        {
            try
            {
                const System.Reflection.BindingFlags Stat = System.Reflection.BindingFlags.Static
                    | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                foreach (System.Reflection.Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (asm.GetName().Name != "GTA6Hud") continue;
                    Type t = asm.GetType("GTA6Hud.HudPaths", false);
                    if (t == null) continue;
                    System.Reflection.PropertyInfo root = t.GetProperty("SaveRoot", Stat), shown = t.GetProperty("SaveRootShown", Stat);
                    if (root == null || root.PropertyType != typeof(string)) continue;
                    _saveRoot = root.GetValue(null) as string;
                    _saveRootShown = (shown?.GetValue(null) as string) ?? Shown(_saveRoot);
                    SaveRootFrom = "GTA6Hud";
                    return true;
                }
            }
            catch (Exception ex) { Log.Write(Name, "saves: GTA6Hud's folder not read (" + ex.Message + "), worked out here"); }
            return false;
        }

        private static void OwnRoot()
        {
            SaveRootFrom = "ViExtras";
            // the live file as it is: the settings layer's sync needs SaveRoot (and never changes [Saves] Folder)
            string set = Config.FileValueAsIs(Path.Combine(Scripts ?? ".", "GTA6Hud.ini"), "Saves", "Folder");
            if (string.Equals(set, "Game", StringComparison.OrdinalIgnoreCase)) { _saveRoot = null; _saveRootShown = "GAME FOLDER"; return; }
            string root = null;
            try
            {
                if (!string.IsNullOrEmpty(set) && Path.IsPathRooted(set)) root = Path.GetFullPath(set);
                else
                {
                    root = DocsRoot();
                    if (root == null) throw new IOException("no Documents folder");
                }
                Directory.CreateDirectory(root);
                string probe = Path.Combine(root, ".vihud-write-test-" + Process.GetCurrentProcess().Id + ".tmp");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                _saveRoot = root;
                _saveRootShown = Shown(root);
            }
            catch (Exception ex)
            {
                SaveRootFailed = ex.Message;
                _saveRoot = null;
                _saveRootShown = "GAME FOLDER";
            }
        }

        internal static string DocsRoot()
        {
            try
            {
                string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                return string.IsNullOrEmpty(docs) ? null : Path.Combine(docs, "Rockstar Games", Enhanced() ? "GTAV Enhanced" : "GTA V", "GTA VI HUD");
            }
            catch { return null; }
        }

        private static bool Enhanced()
        {
            try { return string.Equals(Process.GetCurrentProcess().ProcessName, "GTA5_Enhanced", StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        // "DOCUMENTS\ROCKSTAR GAMES\GTA V\GTA VI HUD" for a folder under Documents (whole: Enhanced's is 49 letters),
        // else the folder itself (its end, when it's long); "GAME FOLDER" for none.
        private static string Shown(string root)
        {
            if (string.IsNullOrEmpty(root)) return "GAME FOLDER";
            string docs = "";
            try { docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments).TrimEnd('\\'); } catch { }
            string s = docs.Length > 0 && root.StartsWith(docs + "\\", StringComparison.OrdinalIgnoreCase)
                ? "Documents" + root.Substring(docs.Length) : root;
            bool mine = s.StartsWith(@"Documents\Rockstar Games\", StringComparison.OrdinalIgnoreCase);
            s = s.ToUpperInvariant();
            return mine || s.Length <= 50 ? s : "..." + s.Substring(s.Length - 47);
        }
#if VICUSTOMS
        // ViCustoms.dll (the mod shop) and ViCrouch.dll (crouch and crawl), GPL-3,
        // keep their own settings and logs.
        public const string Name = "ViCustoms";
#elif VICROUCH
        public const string Name = "ViCrouch";
#else
        public const string Name = "ViExtras";
#endif
        public static string Ini => Path.Combine(Scripts, Name + ".ini");

        public static void Init(string scriptsDir)
        {
            if (Scripts == null)
            {
                Scripts = scriptsDir;
                // a new log each session, so its banner is this session's build and the file doesn't
                // grow for good; the last session's stays beside it, for a crash reported after a restart
                string log = Path.Combine(scriptsDir, Name + ".log");
                try { if (File.Exists(log)) File.Copy(log, Path.Combine(scriptsDir, Name + ".prev.log"), true); } catch { }
                try { File.WriteAllText(log, ""); } catch { }
                Log.Write(Name, Banner());
            }
            EnhancedPlayerInfo.TurnOff();
        }

        /// <summary>Init(script.BaseDirectory), and ConsoleGuard on the script.</summary>
        public static void Init(Script script)
        {
            Init(script.BaseDirectory);
            ConsoleGuard.Arm(script);
        }

        // The first line of every session in the log: which build this is (version and the
        // time it was built), on which game, under which Script Hook V .NET. What to ask a
        // player for when something goes wrong.
        private static string Banner()
        {
            string me = "?", game = "?", hook = "?";
            try
            {
                var asm = typeof(Paths).Assembly;
                var info = (System.Reflection.AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(asm, typeof(System.Reflection.AssemblyInformationalVersionAttribute));
                me = info?.InformationalVersion ?? asm.GetName().Version.ToString();
                // "2.5.4+<build time>.<commit>": the commit cut to its short form
                int plus = me.IndexOf('+'), dot = plus < 0 ? -1 : me.IndexOf('.', plus);
                if (dot > 0 && me.Length > dot + 8) me = me.Substring(0, dot + 8);
            }
            catch { }
            try
            {
                Process p = Process.GetCurrentProcess();
                game = (string.Equals(p.ProcessName, "GTA5_Enhanced", StringComparison.OrdinalIgnoreCase) ? "GTA V Enhanced " : "GTA V Legacy ")
                       + (p.MainModule?.FileVersionInfo.FileVersion ?? "");
            }
            catch { }
            try { hook = typeof(Script).Assembly.GetName().Name + " " + typeof(Script).Assembly.GetName().Version; } catch { }
            return "==== " + Name + " " + me + " on " + game.Trim() + " (" + hook + ") ====";
        }
    }

    /// <summary>
    /// Keeps Script Hook V .NET's console out of the way while it stops every script, which it
    /// does whenever GTA reloads (loading a save, leaving a mission replay). It stops them one
    /// after another without waiting, so each stopped script's thread writes its "Aborted script"
    /// line at the same moment as the others, and the console's line queue isn't thread-safe:
    /// two writes at once made it throw (ArgumentException in Queue.SetCapacity, under
    /// Console.AddLines), nothing caught it, and .NET closed the game (Legacy, 2026-11-13, right
    /// after a mission replay). SHVDN only writes to the console while the script domain's
    /// "Console" entry holds it, so the first of these scripts told it's stopping on the thread
    /// that started them (a reload, or SHVDN's own "Blocking script" timeout) clears that entry:
    /// the rest of the shutdown goes to ScriptHookVDotNet.log only. A script that stops itself
    /// after an error does so on its own thread and is left alone. The next reload makes a new
    /// domain, with the console back.
    /// </summary>
    internal static class ConsoleGuard
    {
        private static int _startThread = -1;
        private static bool _done;

        public static void Arm(Script script)
        {
            if (_startThread < 0) _startThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
            script.Aborted += Quiet;
        }

        private static void Quiet(object sender, EventArgs e)
        {
            if (_done || System.Threading.Thread.CurrentThread.ManagedThreadId != _startThread) return;
            _done = true;
            try { AppDomain.CurrentDomain.SetData("Console", null); } catch { }
            Log.Write(Paths.Name, "Script Hook V .NET is stopping the scripts: its console is left out until they're all stopped");
        }
    }

    /// <summary>
    /// On GTA V Enhanced (1.0.1158.16), Script Hook V .NET Enhanced 1.1.0.6 finds the
    /// player's CPlayerInfo at an offset into the player ped that is wrong there
    /// (0x10A0D7, far past the end of a ped), so every read built on it follows a
    /// junk pointer: Player.Wanted's timers and flags, and Player.IgnoredByPolice,
    /// which GTA6Hud's Heat, PoliceBrain and Detention read every frame. The game
    /// dies whenever the junk isn't mapped. The offset is public and every reader
    /// checks it for 0 first, so 0 makes them return their defaults instead.
    /// Shared by the whole script domain (ViSwitch does the same); set from the
    /// first script constructor, before anything ticks.
    /// </summary>
    internal static class EnhancedPlayerInfo
    {
        private static bool _done;

        public static void TurnOff()
        {
            if (_done) return;
            _done = true;
            try
            {
                if (!string.Equals(Process.GetCurrentProcess().ProcessName, "GTA5_Enhanced", StringComparison.OrdinalIgnoreCase)) return;
                foreach (System.Reflection.Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type t = asm.GetType("SHVDN.NativeMemory", false);
                    System.Reflection.PropertyInfo p = t?.GetProperty("PedPlayerInfoOffset",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (p == null || !p.CanWrite) continue;
                    int was = (int)p.GetValue(null);
                    if (was == 0) return;   // already off (another script got here first)
                    p.SetValue(null, 0);
                    Log.Write("Enhanced", "player info memory reads switched off (PedPlayerInfoOffset 0x" + was.ToString("X") + " -> 0)");
                    return;
                }
            }
            catch (Exception ex) { Log.Write("Enhanced", "player info reads: " + ex.Message); }
        }
    }

    /// <summary>
    /// Real time. Slow motion stretches the game timer, so anything that has to
    /// last a set number of real milliseconds (every cinematic here) uses this.
    /// </summary>
    internal static class RealTime
    {
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        public static long Ms => Clock.ElapsedMilliseconds;

        public static int Tick => unchecked((int)(Clock.ElapsedMilliseconds + 1000000L));
    }

    /// <summary>
    /// scripts\ViExtras.ini, read once and shared by every script.
    ///
    /// The file opens with [Switches]: one plain True / False line per feature, for
    /// players who only want to turn things on and off. Each switch stands in for
    /// the setting it names in the sections below (Crosshair for [Crosshair]
    /// Enabled), which is only read when the switch isn't there, so an older file
    /// without [Switches] reads as it always did. When both lines are there (a
    /// player wrote Enabled = False under [Crosshair] and the crosshair stayed, with
    /// Crosshair = True at the top), False on either one turns the feature off.
    /// Writing one of those settings (HUD OPTIONS) writes its switch, and the line
    /// under its section too when the file has one.
    /// </summary>
    internal static class Config
    {
        public const string Switches = "Switches";

        // [section/key] -> its switch in [Switches]
        private static readonly System.Collections.Generic.Dictionary<string, string> SwitchFor =
            new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Crosshair/Enabled"] = "Crosshair",
            ["Crosshair/KillMarks"] = "KillMarks",
            ["Crosshair/GtaViReticles"] = "GtaViReticles",
            ["WantedStars/Enabled"] = "WantedStars",
            ["WantedBox/Enabled"] = "WantedBox",
            ["Minimap/FeedBesideMap"] = "NotificationsBesideMap",
            ["Switcher/Enabled"] = "CharacterCards",
            ["CrashCam/Enabled"] = "CrashCamera",
            ["WeightedCam/Enabled"] = "CameraWeight",
            ["PoliceLights/Enabled"] = "PoliceLights",
            ["PoliceLights/Arrow"] = "PoliceArrow",
            ["PoliceForce/Enabled"] = "PoliceArrests",
            ["PoliceForce/StunGuns"] = "StunGuns",
            ["CarWeapon/Enabled"] = "KeepYourGunInCars",
            ["Memory/Witnesses"] = "Witnesses",
            ["WantedBox/IndoorCameras"] = "IndoorCameras",
            ["Memory/Enabled"] = "PeopleRemember",
            ["Memory/Interact"] = "GreetAndAntagonize",
            ["Memory/NpcSpeech"] = "PeopleTalk",
            ["Memory/PlayerSpeech"] = "YouTalk",
            ["Honor/Enabled"] = "Honor",
            ["Honor/NpcReactions"] = "PeopleFearPsychos",
            ["Honor/PetDogs"] = "PetDogs",
            ["Skills/Enabled"] = "Skills",
            ["Gym/Enabled"] = "Gym",
            ["Focus/Enabled"] = "Focus",
            ["Nitrous/Enabled"] = "Nitrous",
            ["Binoculars/Enabled"] = "Binoculars",
            ["Phone/Enabled"] = "BigPhone",
            ["Phone/Weather"] = "PhoneWeather",
            ["Phone/WhiteBody"] = "PhoneWhiteBody",
            ["Radio/Enabled"] = "RadioWheel",
            ["Radio/CustomMusic"] = "YourOwnMusic",
            ["Vangelico/Enabled"] = "VangelicoOpen",
            ["CompassStrip/Enabled"] = "CompassStrip",
            ["Notes/SideNotes"] = "SideNotes",
            ["Notes/Senders"] = "Senders",
            ["Notes/WeaponFlash"] = "WeaponFlash",
            ["DistrictTitle/Enabled"] = "DistrictTitle",
            ["HeliLights/Enabled"] = "HeliLights",
            ["HeliLights/EdgeGlow"] = "HeliGlow",
            ["AlertGlow/Enabled"] = "AlertGlow",
            ["ThreatRing/Glow"] = "GuardGlow",
            ["Inventory/Enabled"] = "Inventory",
        };

        public const string Looks = "Looks";

        // [section/key] -> the [Looks] piece that holds it off when that piece is GTA (3.0: "everything toggleable").
        // [Looks] X = GTA turns these off; VI, or no line, leaves them to their own switches.
        private static readonly System.Collections.Generic.Dictionary<string, string> LookFor =
            new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Crosshair/Enabled"] = "Crosshair",
            ["Crosshair/KillMarks"] = "Crosshair",
            ["Crosshair/GtaViReticles"] = "Crosshair",
            ["WantedStars/Enabled"] = "WantedStars",
            ["WantedBox/Enabled"] = "WantedStars",
            ["Minimap/FeedBesideMap"] = "Feed",
            ["Notes/Senders"] = "Feed",
            ["Notes/SideNotes"] = "Feed",
            ["Notes/WeaponFlash"] = "Feed",
            ["Phone/Enabled"] = "Phone",
            ["Phone/Weather"] = "Phone",
            ["Phone/WhiteBody"] = "Phone",
            ["Radio/Enabled"] = "RadioWheel",
            ["Switcher/Enabled"] = "CharacterWheel",
        };

        public static string LookOf(string section, string key) =>
            LookFor.TryGetValue(section + "/" + key, out string piece) ? piece : null;

        /// <summary>True when [Looks] piece = GTA (GTA V's own piece wanted).</summary>
        public static bool LookIsGta(string piece)
        {
            try { return piece != null && string.Equals(Ini.GetValue(Looks, piece, "VI").Trim(), "GTA", StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        private static ScriptSettings _ini;

        private static ScriptSettings Ini
        {
            get
            {
                if (_ini == null)
                {
                    UserLayer.Sync(Paths.Name + ".ini");   // the settings layer: defaults + the player's overlay first
                    _ini = ScriptSettings.Load(Paths.Ini);
                }
                return _ini;
            }
        }

        /// <summary>Read the own ini afresh at the next Get (after RESET ALL SETTINGS).</summary>
        public static void Reload() => _ini = null;

        /// <summary>ScriptSettings.Load for another ini (GTA6Hud.ini...): the settings layer synced first.</summary>
        public static ScriptSettings Load(string path)
        {
            UserLayer.SyncPath(path);
            return ScriptSettings.Load(path);
        }

        private static bool Has(string section, string key)
        {
            try { return Ini.ContainsKey(section, key); }
            catch { return false; }
        }

        // The [Switches] line standing in for section/key, when the file has it.
        private static string SwitchOf(string section, string key) =>
            SwitchFor.TryGetValue(section + "/" + key, out string name) && Has(Switches, name) ? name : null;

        // Beta 14: ScriptSettings reads numbers the PC's own way. Where decimals are written with a comma (German, Portuguese,
        // Russian, Turkish...) the shipped 0.35 came back as 35. Read with the point everywhere; a comma counts as one.
        private static T Decimal<T>(string section, string key, T fallback)
        {
            string text = (Ini.GetValue(section, key, "") ?? "").Trim();
            if (text.IndexOf('.') < 0) text = text.Replace(',', '.');
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (!double.TryParse(text, System.Globalization.NumberStyles.Float, inv, out double v) || double.IsNaN(v) || double.IsInfinity(v)) return fallback;
            return (T)Convert.ChangeType(v, typeof(T), inv);
        }

        public static T Get<T>(string section, string key, T fallback)
        {
            try
            {
                if (typeof(T) == typeof(bool) && LookIsGta(LookOf(section, key))) return (T)(object)false;
                if (typeof(T) == typeof(float) || typeof(T) == typeof(double)) return Decimal(section, key, fallback);
                string sw = SwitchOf(section, key);
                if (sw == null) return Ini.GetValue(section, key, fallback);
                T value = Ini.GetValue(Switches, sw, fallback);
                if (value is bool on && on && Has(section, key) && !Ini.GetValue(section, key, true)) return (T)(object)false;
                return value;
            }
            catch { return fallback; }
        }

        public static void Set<T>(string section, string key, T value)
        {
            try { Ini.SetValue(section, key, value); Ini.Save(); }
            catch { }
            UserLayer.Sync(Paths.Name + ".ini");   // the capture: the change goes into the player's overlay
        }

        /// <summary>
        /// Writes "key = value" into [section] of ViExtras.ini, changing that one
        /// line (or adding it under the section) and leaving the rest of the file,
        /// comments included, as it was: its line breaks too (Unix or Windows, and
        /// whether it ends with one). ScriptSettings.Save would rewrite the whole
        /// file without its comments.
        /// </summary>
        public static void SetLine(string section, string key, string value)
        {
            string sw = SwitchOf(section, key);
            // Its own line under the section as well: kept in step, or a False there would turn the feature back off
            // at the next start (Get).
            if (sw != null && Has(section, key)) WriteLine(Paths.Ini, section, key, value, false);
            if (sw != null) { section = Switches; key = sw; }
            WriteLine(Paths.Ini, section, key, value, true);
        }

        /// <summary>
        /// SetLine for another file (GTA6Hud.ini, ViWasted.ini, ViPacks.ini...): that one line changed or added under
        /// its section (the section added at the end when missing), the rest of the file as it was.
        /// </summary>
        public static void SetFileLine(string path, string section, string key, string value) => WriteLine(path, section, key, value, true);

        // Latin-1 maps every byte to one char and back, so a file is written back byte for byte (a player's UTF-8
        // comment, a BOM) whatever it holds; only the one line changes. The file is read as bytes and turned into
        // chars here: File.ReadAllText(path, Latin-1) still looks for a byte-order mark, and with one it decoded the
        // file as UTF-8, so the BOM went and any non-ASCII text came back as Latin-1 mojibake on the first write.
        private static readonly System.Text.Encoding Bytes = System.Text.Encoding.GetEncoding(28591);

        // the text going into the file, as the Latin-1 chars of its UTF-8 bytes (the file stays UTF-8)
        private static string Utf8Chars(string s) => Bytes.GetString(System.Text.Encoding.UTF8.GetBytes(s ?? ""));

        private static string Bare(string line) => line.Trim().TrimStart('\u00EF', '\u00BB', '\u00BF').Trim();

        public static string FileValue(string path, string section, string key)
        {
            UserLayer.SyncPath(path);
            return FileValueAsIs(path, section, key);
        }

        /// <summary>FileValue without the settings layer's sync (Paths.Root0: the sync needs the saves folder).</summary>
        internal static string FileValueAsIs(string path, string section, string key)
        {
            try
            {
                if (!File.Exists(path)) return null;
                bool inside = false;
                // as UTF-8 (a BOM dropped), the way the inis are written; ReadAllLines(path, Latin-1) read a file
                // without a BOM as Latin-1, so a non-ASCII value (a [Saves] Folder path) came back garbled
                byte[] data = File.ReadAllBytes(path);
                int skip = data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF ? 3 : 0;
                string all = System.Text.Encoding.UTF8.GetString(data, skip, data.Length - skip);
                foreach (string raw in all.Replace("\r\n", "\n").Split('\n'))
                {
                    string t = Bare(raw);
                    if (t.StartsWith("[")) { inside = string.Equals(t, "[" + section + "]", StringComparison.OrdinalIgnoreCase); continue; }
                    if (!inside || t.StartsWith(";") || t.StartsWith("#")) continue;
                    int eq = t.IndexOf('=');
                    if (eq <= 0 || !string.Equals(t.Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase)) continue;
                    string v = t.Substring(eq + 1);
                    int c = v.IndexOf(';');
                    if (c >= 0) v = v.Substring(0, c);
                    return v.Trim();
                }
            }
            catch { }
            return null;
        }

        // The line write. add: put the line in when the file doesn't have it.
        private static void WriteLine(string path, string section, string key, string value, bool add)
        {
            UserLayer.SyncPath(path);   // a fresh install's live file built before the line goes in
            try
            {
                string text = File.Exists(path) ? Bytes.GetString(File.ReadAllBytes(path)) : "";
                string nl = text.Contains("\r\n") || text.Length == 0 ? "\r\n" : "\n";
                bool endsWithNl = text.Length == 0 || text.EndsWith("\n");
                var lines = new System.Collections.Generic.List<string>(text.Length == 0 ? new string[0] : text.Replace("\r\n", "\n").Split('\n'));
                if (endsWithNl && lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
                // N20: a file can have the same [Section] more than once (GTA6Hud.ini has 36 twice: the switches at the
                // top, the details further down). The key is looked for in every block of that section and changed
                // wherever it is (every copy, so whichever one a reader takes is right); only when no block has it is it
                // added, to the first block. Looking in the first block only added a second copy when the key lived in a
                // later block, and that new copy then won over the documented line for good.
                int start = -1, end = lines.Count;
                bool inside = false, foundAny = false;
                string line = Utf8Chars(key + " = " + value);
                for (int i = 0; i < lines.Count; i++)
                {
                    string t = Bare(lines[i]);
                    if (t.StartsWith("["))
                    {
                        if (inside && start >= 0 && end == lines.Count && i > start) end = i;   // the end of the first block
                        inside = string.Equals(t, "[" + section + "]", StringComparison.OrdinalIgnoreCase);
                        if (inside && start < 0) start = i;
                        continue;
                    }
                    if (!inside) continue;
                    string k = lines[i].TrimStart();
                    int keq = k.IndexOf('=');
                    if (k.StartsWith(";") || keq <= 0 || !string.Equals(k.Substring(0, keq).Trim(), key, StringComparison.OrdinalIgnoreCase)) continue;
                    // only the value: the key as written, and an inline "; comment" after it, stay
                    string old = lines[i];
                    int eq = old.IndexOf('='), c = old.IndexOf(';', eq + 1);
                    lines[i] = old.Substring(0, eq + 1) + " " + Utf8Chars(value) + (c > 0 ? " " + old.Substring(c) : "");
                    foundAny = true;
                }
                if (foundAny) { }
                else if (!add) return;
                else if (start < 0)
                {
                    if (lines.Count > 0) lines.Add("");
                    lines.Add(Utf8Chars("[" + section + "]"));
                    lines.Add(line);
                }
                else
                {
                    int at = end;
                    while (at > start + 1 && lines[at - 1].Trim().Length == 0) at--;
                    lines.Insert(at, line);
                }
                File.WriteAllText(path, string.Join(nl, lines) + (endsWithNl ? nl : ""), Bytes);
                if (string.Equals(Path.GetFullPath(path), Path.GetFullPath(Paths.Ini), StringComparison.OrdinalIgnoreCase)) _ini = null;   // read afresh next time
            }
            catch (Exception ex) { Log.Write("Config", "could not write " + Path.GetFileName(path) + " " + section + "/" + key + ": " + ex.Message); }
            UserLayer.SyncPath(path);   // the capture: the change goes into the player's overlay
        }
    }

    internal static class UserLayer
    {
        public static readonly string[] Files = { "GTA6Hud.ini", "ViExtras.ini", "ViWasted.ini", "ViCustoms.ini", "ViCrouch.ini" };

        private static readonly object Gate = new object();
        private static readonly Dictionary<string, long> Stamps = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private static bool _busy;
        private static int _anyOn = -1;

        private static bool Layered(string name)
        {
            foreach (string f in Files) if (string.Equals(f, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Sync for a path: only one of the layered inis, in the scripts folder.</summary>
        public static void SyncPath(string path)
        {
            string scripts = Paths.Scripts;
            if (string.IsNullOrEmpty(path) || scripts == null) return;
            string name;
            try
            {
                name = Path.GetFileName(path);
                if (!Layered(name)) return;
                if (!string.Equals(Path.GetFullPath(Path.GetDirectoryName(path)).TrimEnd('\\'),
                        Path.GetFullPath(scripts).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
            }
            catch { return; }
            Sync(name);
        }

        public static void Sync(string name)
        {
            string scripts = Paths.Scripts;
            if (scripts == null) return;
            lock (Gate)
            {
                if (_busy) return;   // SaveRoot may read a file on the way
                long stamp = Stamp(scripts, name);
                if (Stamps.TryGetValue(name, out long was) && was == stamp) return;
                if (stamp != 1)
                {
                    _busy = true;
                    try
                    {
                        string r = ViUserSettings.UsSync(scripts, Root(scripts, name), name);
                        if (r.Length > 0) Log.Write("Settings", r);
                    }
                    catch (Exception ex) { Log.Write("Settings", name + ": " + ex.Message); }
                    finally { _busy = false; }
                    stamp = Stamp(scripts, name);
                }
                Stamps[name] = stamp;
            }
        }

        /// <summary>RESET ALL SETTINGS: every layered ini with shipped defaults back to them (the overlay kept aside).
        /// Returns how many were reset.</summary>
        public static int ResetAll()
        {
            string scripts = Paths.Scripts;
            if (scripts == null) return 0;
            int n = 0;
            lock (Gate)
            {
                _busy = true;
                try
                {
                    foreach (string name in Files)
                    {
                        if (!ViUserSettings.UsOn(scripts, name)) continue;
                        try
                        {
                            string r = ViUserSettings.UsReset(scripts, Root(scripts, name), name);
                            Log.Write("Settings", r.Length > 0 ? r : name + ": reset");
                            n++;
                        }
                        catch (Exception ex) { Log.Write("Settings", "reset " + name + ": " + ex.Message); }
                    }
                }
                finally { _busy = false; }
                foreach (string name in Files) Stamps[name] = Stamp(scripts, name);
            }
            Config.Reload();
            return n;
        }

        /// <summary>True when the package has the layer for any of the inis (checked once a session).</summary>
        public static bool AnyOn
        {
            get
            {
                if (_anyOn < 0)
                {
                    bool on = false;
                    if (Paths.Scripts != null) foreach (string f in Files) if (ViUserSettings.UsOn(Paths.Scripts, f)) { on = true; break; }
                    _anyOn = on ? 1 : 0;
                }
                return _anyOn == 1;
            }
        }

        /// <summary>The overlay folder as HUD OPTIONS shows it (the saves row's way).</summary>
        public static string Shown => Paths.SaveRoot == null ? "GAME FOLDER" : Paths.SaveRootShown + "\\SETTINGS";

        // the write times a sync depends on; 1 = the layer is off for this ini (no defaults file)
        private static long Stamp(string scripts, string name)
        {
            try
            {
                string d = Path.Combine(scripts, "Hud", "Defaults", name);
                if (!File.Exists(d)) return 1;
                string l = Path.Combine(scripts, name);
                long live = File.Exists(l) ? File.GetLastWriteTimeUtc(l).Ticks : 2;
                return unchecked(live * 31 + File.GetLastWriteTimeUtc(d).Ticks);
            }
            catch { return 3; }
        }

        private static string Root(string scripts, string name)
        {
            if (!File.Exists(Path.Combine(scripts, "GTA6Hud.ini")))
                return File.Exists(Path.Combine(scripts, "Hud", "User", name)) ? null : Paths.DocsRoot();
            return Paths.SaveRoot;
        }
    }

    /// <summary>
    /// Whether the game is in a state where the scripts can touch the player. Not
    /// while a loading screen is up, there is no player ped, or a character switch
    /// is under way (the game swaps the ped's model then); and not for the first
    /// three seconds after any of that ends, nor after the scripts start or are
    /// reloaded. On Enhanced, a ped native called on a ped the game is still
    /// building or swapping reads freed memory and takes the game down.
    /// </summary>
    internal static class GameReady
    {
        private const int SettleMs = 3000;
        private static int _frame = -1;
        private static bool _now;
        private static long _okSince = -1;

        public static bool Now
        {
            get
            {
                int frame = Game.FrameCount;
                if (frame == _frame) return _now;
                _frame = frame;
                bool ok = !GTA.Native.Function.Call<bool>(GTA.Native.Hash.GET_IS_LOADING_SCREEN_ACTIVE)
                    && GTA.Native.Function.Call<bool>(GTA.Native.Hash.DOES_ENTITY_EXIST, GTA.Native.Function.Call<int>(GTA.Native.Hash.PLAYER_PED_ID))
                    && !GTA.Native.Function.Call<bool>(GTA.Native.Hash.IS_PLAYER_SWITCH_IN_PROGRESS);
                long now = RealTime.Ms;
                if (!ok) _okSince = -1;
                else if (_okSince < 0) _okSince = now;
                _now = ok && now - _okSince >= SettleMs;
                return _now;
            }
        }
    }

    /// <summary>
    /// A ticker in GTA's feed, through the natives: SHVDN's Notification.PostTicker
    /// (string, bool, bool) is not in Script Hook V .NET Enhanced, and a script
    /// calling it stops there.
    /// </summary>
    internal static class Feed
    {
        public static void Post(string text) => Post(text, null);

        /// <summary>A ticker; shown: the text as it goes on screen when the caller translated it itself (GTA6Hud's
        /// own, through its ViTr), else Tr.T(text).</summary>
        public static bool Post(string text, string shown)
        {
            if (string.IsNullOrEmpty(text) || Quiet.Cut(text)) return false;
            if (SideNotes.Take(text)) return false;   // a short note on the right instead (Hud\Data\sidenotes.txt)
            string message = text;
            text = Senders.Tag(message, shown ?? Tr.T(message));   // "Bank|...": the sender on the feed card (Hud\Data\senders.txt)
            GTA.Native.Function.Call(GTA.Native.Hash.BEGIN_TEXT_COMMAND_THEFEED_POST, "CELL_EMAIL_BCON");
            for (int i = 0; i < text.Length; i += 99)
                GTA.Native.Function.Call(GTA.Native.Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text.Substring(i, Math.Min(99, text.Length - i)));
            GTA.Native.Function.Call(GTA.Native.Hash.END_TEXT_COMMAND_THEFEED_POST_TICKER, false, false);
            return true;
        }
    }

    /// <summary>
    /// The routine messages left out of the feed (3.0 notifications.md): GTA6Hud's own check, ViQfCut (chain step 38:
    /// Hud\Data\quietfeed.txt, GTA6Hud.ini [Notifications] CutRoutine), so one list and one switch serve both mods.
    /// Without that GTA6Hud nothing is cut.
    /// </summary>
    internal static class Quiet
    {
        private static bool _tried;
        private static int _lookedAt;
        private static Func<string, bool> _cut;

        public static bool Cut(string text)
        {
            // looked for again (every 5 s at most) until it's there: a post can come before GTA6Hud has loaded
            if (_cut == null && (!_tried || unchecked(RealTime.Tick - _lookedAt) > 5000))
            {
                _tried = true;
                _lookedAt = RealTime.Tick;
                foreach (System.Reflection.Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        Type hud = asm.GetType("GTA6Hud.GTA6Hud", false);
                        System.Reflection.MethodInfo m = hud?.GetMethod("ViQfCut", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public
                            | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(string) }, null);
                        if (m == null || m.ReturnType != typeof(bool)) continue;
                        _cut = (Func<string, bool>)Delegate.CreateDelegate(typeof(Func<string, bool>), m);
                        break;
                    }
                    catch { }
                }
            }
            try { return _cut != null && _cut(text); }
            catch { return false; }
        }
    }

    /// <summary>
    /// Player saves (skills XP, NPC memory): written to a temporary file and then
    /// swapped in, so a crash mid-write can't leave half a file; and a save that
    /// can't be read is set aside under a new name instead of being overwritten.
    /// </summary>
    internal static class SaveFile
    {
        public static void Write(string path, string text)
        {
            string tmp = path + ".tmp";
            try { File.WriteAllText(tmp, text); }
            catch (DirectoryNotFoundException)
            {
                // the Save folder, made once a session (Paths.Save), has gone since
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(tmp, text);
            }
            try
            {
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            catch (IOException)
            {
                File.Copy(tmp, path, true);
                File.Delete(tmp);
            }
        }

        // Saves made during play (skills XP, honor) are written off the script thread, so
        // no frame waits on the disk: the text is taken on the script thread, and one
        // writer at a time writes it (Write, above), in order. A newer save of a file
        // replaces one of it still waiting; one that fails waits for the next save or Flush.
        private static readonly object Queue = new object(), Writer = new object();
        private static readonly List<string> Order = new List<string>();
        private static readonly Dictionary<string, string[]> Waiting = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        private static bool _draining;

        /// <summary>Writes `text` to `path` soon, on a pool thread. `who` names it in the log if it fails.</summary>
        public static void WriteLater(string path, string text, string who)
        {
            lock (Queue)
            {
                if (!Waiting.ContainsKey(path)) Order.Add(path);
                Waiting[path] = new[] { text, who };
                if (_draining) return;
                _draining = true;
            }
            System.Threading.ThreadPool.QueueUserWorkItem(_ => { try { Drain(); } catch { } });
        }

        /// <summary>Writes whatever is still waiting, here and now: a script stopping, or a save about to be read.</summary>
        public static void Flush() => Drain();

        private static void Drain()
        {
            lock (Writer)
            {
                List<KeyValuePair<string, string[]>> failed = null;
                while (true)
                {
                    string path;
                    string[] job;
                    lock (Queue)
                    {
                        if (Order.Count == 0)
                        {
                            if (failed != null)
                                foreach (KeyValuePair<string, string[]> f in failed)
                                    if (!Waiting.ContainsKey(f.Key)) { Order.Add(f.Key); Waiting[f.Key] = f.Value; }
                            _draining = false;
                            return;
                        }
                        path = Order[0];
                        Order.RemoveAt(0);
                        job = Waiting[path];
                        Waiting.Remove(path);
                    }
                    try { Write(path, job[0]); }
                    catch (Exception ex)
                    {
                        Log.Write(job[1], "save " + Path.GetFileName(path) + ": " + ex.Message);
                        (failed ?? (failed = new List<KeyValuePair<string, string[]>>())).Add(new KeyValuePair<string, string[]>(path, job));
                    }
                }
            }
        }

        public static void SetAside(string path, string who)
        {
            try
            {
                string to = path + ".unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
                File.Move(path, to);
                Log.Write(who, "could not read " + Path.GetFileName(path) + "; kept it as " + Path.GetFileName(to) + " and started a new one");
            }
            catch (Exception ex) { Log.Write(who, "could not set aside " + path + ": " + ex.Message); }
        }
    }

    internal static class Log
    {
        private static readonly object Gate = new object();

        public static void Write(string who, string text)
        {
            try
            {
                lock (Gate)
                    File.AppendAllText(Path.Combine(Paths.Scripts ?? ".", Paths.Name + ".log"),
                        DateTime.Now.ToString("HH:mm:ss") + " [" + who + "] " + text + Environment.NewLine);
            }
            catch { }
        }
    }

    internal static class Num
    {
        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;

        /// <summary>CSS cubic-bezier(x1, y1, x2, y2) at progress x.</summary>
        public static float Bezier(float x1, float y1, float x2, float y2, float x)
        {
            if (x <= 0f) return 0f;
            if (x >= 1f) return 1f;
            float lo = 0f, hi = 1f, t = x;
            for (int i = 0; i < 24; i++)
            {
                t = (lo + hi) * 0.5f;
                float bx = Cubic(x1, x2, t);
                if (bx < x) lo = t; else hi = t;
            }
            return Cubic(y1, y2, t);
        }

        private static float Cubic(float p1, float p2, float t)
        {
            float u = 1f - t;
            return 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t;
        }

        /// <summary>CSS ease-in-out.</summary>
        public static float EaseInOut(float x) => Bezier(0.42f, 0f, 0.58f, 1f, x);
        /// <summary>CSS ease.</summary>
        public static float Ease(float x) => Bezier(0.25f, 0.1f, 0.25f, 1f, x);
        /// <summary>CSS ease-out.</summary>
        public static float EaseOut(float x) => Bezier(0f, 0f, 0.58f, 1f, x);
    }
}
