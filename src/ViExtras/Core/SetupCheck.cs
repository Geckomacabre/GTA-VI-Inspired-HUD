using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using GTA;
using GTA.Native;

namespace ViExtras
{

    public sealed class SetupCheck : Script
    {
        private const string PackTxd = "vifont";       // in vihudfonts (vifont.ytd), the pack every edition ships
        private const int PackWaitMs = 60000, PackAskMs = 1000, PackStepMs = 250;

        private readonly bool _on, _twoShvdn, _oldMinimap, _asiPlace, _xtreme, _edition, _packs;
        private bool _started, _told, _packDone;
        private int _packLast, _packAsked, _packWaited, _packAsks;   // _packWaited: play time only (see PackTick)
        private volatile List<string> _found;
        private volatile string _packWhy;      // why the packs aren't loaded, from the files (set by the check's thread)

        public SetupCheck()
        {
            Paths.Init(this);
            _on = Config.Get("SetupCheck", "Enabled", true);
            _twoShvdn = Config.Get("SetupCheck", "TwoShvdn", true);
            _oldMinimap = Config.Get("SetupCheck", "OldMinimap", true);
            _asiPlace = Config.Get("SetupCheck", "AsiPlace", true);
            _xtreme = Config.Get("SetupCheck", "XtremeTool", true);
            _edition = Config.Get("SetupCheck", "Edition", true);
            _packs = Config.Get("SetupCheck", "Packs", true);
            _packDone = !_packs;
            Tick += OnTick;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!_on || (_told && _packDone) || !GameReady.Now) return;
            if (!_started)
            {
                _started = true;
                _packLast = RealTime.Tick;
                _packAsked = _packLast - PackAskMs;
                new Thread(Check) { IsBackground = true, Name = "ViExtras setup check" }.Start();
                return;
            }
            if (!_told)
            {
                List<string> found = _found;
                if (found != null)
                {
                    _told = true;
                    foreach (string f in found) Feed.Post("GTA VI HUD setup: " + f);
                }
            }
            if (!_packDone) PackTick();
        }

        // The packs: vifont asked for once a second; loaded = fine. Not there after PackWaitMs of play (time counts only
        // while the game runs unpaused, at most PackStepMs a frame, so a pause, Alt-Tab or a hitch adds nothing), at least
        // that many requests, and a full second since the last one: not loaded.
        private void PackTick()
        {
            int now = RealTime.Tick;
            int step = Math.Max(0, Math.Min(PackStepMs, now - _packLast));
            _packLast = now;
            if (Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, PackTxd))
            {
                _packDone = true;
                Log.Write("SetupCheck", "the HUD's packs are loaded (" + PackTxd + " after " + _packWaited / 1000 + " s of play)");
                return;
            }
            if (!Game.IsPaused) _packWaited += step;
            if (_packWaited < PackWaitMs || _packAsks < PackWaitMs / PackAskMs || now - _packAsked < PackAskMs)
            {
                if (now - _packAsked >= PackAskMs) { _packAsked = now; _packAsks++; Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, PackTxd, false); }
                return;
            }
            if (_found == null) return;   // the file check hasn't finished: wait for its why
            _packDone = true;
            string why = _packWhy ?? "install the HUD's package again, after your other mods.";
            string text = "the HUD's packs aren't loaded (" + PackTxd + " didn't load in " + PackWaitMs / 1000 + " s): " + why;
            Log.Write("SetupCheck", text);
            Feed.Post("GTA VI HUD setup: " + text);
        }

        private void Check()
        {
            var found = new List<string>();
            try
            {
                string game = Path.GetDirectoryName(Path.GetFullPath(Paths.Scripts.TrimEnd('\\', '/')));
                bool enhanced = File.Exists(Path.Combine(game, "GTA5_Enhanced.exe"));
                Func<string, bool> has = n => File.Exists(Path.Combine(game, n));

                if (_twoShvdn)
                {
                    var shvdn = new List<string>();
                    // one runtime is one .asi (the 3.7 nightly: ScriptHookVDotNet-Loader.asi; SHVDN Enhanced:
                    // ScriptHookVDotNet.asi). The pattern also matches ".asi_off" and the like (Windows matches longer
                    // extensions on a 3-letter one), which are switched off, so only an exact ".asi" counts.
                    foreach (string f in Directory.GetFiles(game, "ScriptHookVDotNet*.asi"))
                        if (string.Equals(Path.GetExtension(f), ".asi", StringComparison.OrdinalIgnoreCase))
                            shvdn.Add(Path.GetFileName(f));
                    if (shvdn.Count > 1)
                        found.Add("two Script Hook V .NET runtimes load (" + string.Join(", ", shvdn) + "): keep only the one for your edition"
                            + (enhanced ? " (Enhanced: Script Hook V .NET Enhanced; remove ScriptHookVDotNet-Loader.asi and the nightly's files)" : "") + ".");
                }

                if (_oldMinimap)
                {
                    foreach (string old in new[] { "MiniMap.asi", "MiniMapHudPresent.asi" })
                        if (has(old)) found.Add("an old minimap mod is still in the game folder (" + old + "): remove it, ViMinimap.asi replaces it.");
                    if (File.Exists(Path.Combine(game, "scripts", "MiniMap.dll")))
                        found.Add("an old minimap script is still in scripts (MiniMap.dll): remove it, ViMinimap.asi replaces it.");
                }

                if (_asiPlace)
                {
                    foreach (string ours in new[] { "ViMinimap.asi", "ViPreload.asi" })
                    {
                        if (has(ours)) continue;
                        bool elsewhere = File.Exists(Path.Combine(game, "mods", ours)) || File.Exists(Path.Combine(game, "scripts", ours));
                        found.Add(ours + " isn't next to the game's exe" + (elsewhere ? " (it's in mods or scripts)" : "") + ": put it next to "
                            + (enhanced ? "GTA5_Enhanced.exe" : "GTA5.exe") + (ours == "ViMinimap.asi" ? " or there's no minimap." : "."));
                    }
                }

                if (_xtreme && enhanced && has("XtremeTool.asi"))
                    found.Add("XtremeTool.asi is in the game folder: on Enhanced it has kept the game from starting with the HUD's minimap. If the game won't start, move it out.");

                // the packs, where the game reads them: NaturalVision's onigiri on Enhanced, else mods\update (else update)
                string onigiri = Path.Combine(game, "onigiri");
                string inOnigiri = Path.Combine(onigiri, "dlcpacks", "vihudfonts", "dlc.rpf");
                string inMods = Path.Combine(game, "mods", "update", "x64", "dlcpacks", "vihudfonts", "dlc.rpf");
                string inUpdate = Path.Combine(game, "update", "x64", "dlcpacks", "vihudfonts", "dlc.rpf");
                bool nve = enhanced && Directory.Exists(onigiri);
                string pack = nve && File.Exists(inOnigiri) ? inOnigiri : File.Exists(inMods) ? inMods : File.Exists(inUpdate) ? inUpdate : null;

                if (_edition && pack != null)
                {
                    string exe = Process.GetCurrentProcess().ProcessName;
                    bool runsEnhanced = string.Equals(exe, "GTA5_Enhanced", StringComparison.OrdinalIgnoreCase);
                    bool runsLegacy = string.Equals(exe, "GTA5", StringComparison.OrdinalIgnoreCase);
                    int v = PackResourceVersion(pack);
                    Log.Write("SetupCheck", "vihudfonts textures: resource version " + v + " (13 = Legacy, 5 = Enhanced), game " + exe);
                    if (runsEnhanced && v == 13)
                        found.Add("the Legacy package's packs are installed on GTA V Enhanced: run the HUD's uninstaller, then install the Enhanced package (Enhanced.oiv).");
                    else if (runsLegacy && v == 5)
                        found.Add("the Enhanced package's packs are installed on GTA V Legacy: run the HUD's uninstaller, then install the Legacy package (Legacy.oiv).");
                }

                if (pack == null)
                    _packWhy = nve
                        ? "they aren't in onigiri\\dlcpacks. With NaturalVision the game reads onigiri: put the vihud folders in onigiri\\dlcpacks and their lines in onigiri\\common\\data\\dlclist.xml (install guide, NaturalVision)."
                        : "they aren't installed (no vihudfonts in mods\\update\\x64\\dlcpacks). Install the HUD's package again.";
                else if (pack == inMods && !has("RageOpenV.asi") && !has(enhanced ? "OpenRPF.asi" : "OpenIV.asi"))
                    _packWhy = "the game doesn't read the mods folder: " + (enhanced ? "OpenRPF.asi" : "OpenIV.asi") + " isn't next to "
                        + (enhanced ? "GTA5_Enhanced.exe (install guide, OpenRPF)." : "GTA5.exe (OpenIV: Tools > ASI Manager > OpenIV.asi).");
                else if (nve && pack != inOnigiri)
                    _packWhy = "NaturalVision (onigiri) is installed, and the game reads its dlclist.xml: put the vihud folders in onigiri\\dlcpacks and their lines in onigiri\\common\\data\\dlclist.xml (install guide, NaturalVision).";
                else
                    _packWhy = "they're installed but not switched on: another mod's dlclist.xml replaced the HUD's (a mod installed after it). Install the HUD's package again, after your other mods.";
            }
            catch (Exception ex)
            {
                Log.Write("SetupCheck", "the check stopped: " + ex.Message);
            }
            foreach (string f in found) Log.Write("SetupCheck", f);
            if (found.Count == 0) Log.Write("SetupCheck", "the game folder looks right");
            _found = found;
        }

        /// <summary>The resource version of the first resource inside an RPF7 pack (nested archives followed), from the
        /// pack's own table: 13 for Legacy textures, 5 for Enhanced ones. -1 when it can't be read for certain (an
        /// encrypted table, no resource, anything unexpected).</summary>
        internal static int PackResourceVersion(string path)
        {
            try
            {
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var r = new BinaryReader(f))
                    return Walk(r);
            }
            catch (Exception) { return -1; }
        }

        // the archive at 0, then the archives inside it (a queue, at most 3 deep); the first resource's version
        private static int Walk(BinaryReader r)
        {
            Stream s = r.BaseStream;
            var queue = new Queue<KeyValuePair<long, int>>();
            queue.Enqueue(new KeyValuePair<long, int>(0, 0));
            while (queue.Count > 0)
            {
                KeyValuePair<long, int> next = queue.Dequeue();
                long at = next.Key;
                int depth = next.Value;
                if (depth > 3 || at < 0 || at + 16 > s.Length) continue;
                s.Position = at;
                uint magic = r.ReadUInt32(), count = r.ReadUInt32(), namesLength = r.ReadUInt32(), encryption = r.ReadUInt32();
                if (magic != 0x52504637 || (encryption != 0 && encryption != 0x4E45504F) || count > 100000 || namesLength > 4000000) continue;
                byte[] toc = r.ReadBytes((int)count * 16);
                byte[] names = r.ReadBytes((int)namesLength);
                if (toc.Length != count * 16 || names.Length != namesLength) continue;
                for (int i = 0; i < count; i++)
                {
                    int e = i * 16;
                    if (BitConverter.ToUInt32(toc, e + 4) == 0x7FFFFF00) continue;   // a folder
                    int offset = toc[e + 5] | toc[e + 6] << 8 | toc[e + 7] << 16;
                    if ((offset & 0x800000) != 0)
                    {
                        uint system = BitConverter.ToUInt32(toc, e + 8), graphics = BitConverter.ToUInt32(toc, e + 12);
                        return (int)(((system >> 28) & 0xF) << 4 | ((graphics >> 28) & 0xF));
                    }
                    int nameAt = BitConverter.ToUInt16(toc, e);
                    if (nameAt < names.Length && EntryName(names, nameAt).EndsWith(".rpf", StringComparison.OrdinalIgnoreCase))
                        queue.Enqueue(new KeyValuePair<long, int>(at + (long)offset * 512, depth + 1));
                }
            }
            return -1;
        }

        private static string EntryName(byte[] names, int at)
        {
            int end = Array.IndexOf(names, (byte)0, at);
            return System.Text.Encoding.ASCII.GetString(names, at, (end < 0 ? names.Length : end) - at);
        }
    }
}
