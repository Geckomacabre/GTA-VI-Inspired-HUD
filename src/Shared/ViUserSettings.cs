

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

public static partial class ViUserSettings
{
    // ---------------------------------------------------------------- public

    /// <summary>Brings L, O and B in line (see the header). Returns what it did, for the log ("" = nothing to say).</summary>
    public static string UsSync(string scripts, string saveRoot, string name)
    {
        return UsRun(scripts, saveRoot, name, false);
    }

    /// <summary>Back to this release's defaults: O is kept aside as <name>.reset-<time>, L = D.</summary>
    public static string UsReset(string scripts, string saveRoot, string name)
    {
        return UsRun(scripts, saveRoot, name, true);
    }

    /// <summary>The folder the player's settings are kept in.</summary>
    public static string UsWhere(string scripts, string saveRoot)
    {
        return string.IsNullOrEmpty(saveRoot) ? Path.Combine(scripts, "Hud", "User") : Path.Combine(saveRoot, "Settings");
    }

    /// <summary>True when the package has the layer (D is there for this ini).</summary>
    public static bool UsOn(string scripts, string name)
    {
        try { return File.Exists(Path.Combine(scripts, "Hud", "Defaults", name)); }
        catch { return false; }
    }

    // ---------------------------------------------------------------- the run

    static string UsRun(string scripts, string saveRoot, string name, bool reset)
    {
        string dPath = Path.Combine(Path.Combine(scripts, "Hud", "Defaults"), name);
        if (!File.Exists(dPath)) return "";
        Mutex gate = null;
        bool held = false;
        try
        {
            gate = new Mutex(false, "Local\\GTAVIHUD_Settings");
            try { held = gate.WaitOne(5000); }
            catch (AbandonedMutexException) { held = true; }
            if (!held) return name + ": settings busy, left as they are this time";
            return reset ? UsResetCore(scripts, saveRoot, name, dPath) : UsSyncCore(scripts, saveRoot, name, dPath);
        }
        catch (Exception ex)
        {
            return name + ": settings layer failed: " + ex.Message;
        }
        finally
        {
            if (gate != null)
            {
                if (held) { try { gate.ReleaseMutex(); } catch { } }
                gate.Dispose();
            }
        }
    }

    static string UsSyncCore(string scripts, string saveRoot, string name, string dPath)
    {
        string user = UsWhere(scripts, saveRoot);
        Directory.CreateDirectory(user);
        string lPath = Path.Combine(scripts, name);
        string oPath = Path.Combine(user, name);
        string bPath = oPath + ".base";
        string forcePath = dPath + ".force";
        string changedPath = dPath + ".changed";

        List<string> d = UsReadLines(dPath);
        bool lThere = File.Exists(lPath);
        List<string> l = lThere ? UsReadLines(lPath) : null;
        List<string> forced = UsReadForce(forcePath);   // "section\nkey@release", lower case

        if (!File.Exists(oPath))
        {
            // first start with the layer (or after a reset that left no O)
            List<string> oKeys = new List<string>(), oVals = new List<string>(), oSecs = new List<string>(), oNames = new List<string>();
            string what;
            if (l != null)
            {
                List<string> stale = UsReadChanged(changedPath);   // "section\nkey=value", lower case
                UsDiff(l, d, oKeys, oVals, oSecs, oNames);
                for (int i = oKeys.Count - 1; i >= 0; i--)
                {
                    string token = oKeys[i] + "=" + oVals[i].Trim().ToLowerInvariant();
                    if (stale.Contains(token) || UsForcedKey(forced, oKeys[i]))
                    {
                        oKeys.RemoveAt(i); oVals.RemoveAt(i); oSecs.RemoveAt(i); oNames.RemoveAt(i);
                    }
                }
                string keep = oPath + ".before-layer";
                if (!File.Exists(keep)) File.Copy(lPath, keep, false);
                what = name + ": settings moved to the user layer (" + oKeys.Count + " changed from the defaults)";
            }
            else what = name + ": made from the defaults";
            UsWriteO(oPath, name, oKeys, oVals, oSecs, oNames, UsTokens(forced));
            File.Copy(dPath, bPath, true);
            UsWriteLines(lPath, UsMerge(d, oKeys, oVals, oSecs, oNames));
            return what;
        }

        // O is there: read it, then bring it up to date from L (against the defaults L was built from)
        List<string> applied = UsReadApplied(oPath);
        List<string> keys = new List<string>(), vals = new List<string>(), secs = new List<string>(), names = new List<string>();
        List<string> b = File.Exists(bPath) ? UsReadLines(bPath) : d;
        if (l != null) UsDiff(l, b, keys, vals, secs, names);
        else UsReadO(oPath, keys, vals, secs, names);

        bool update = !UsSame(b, d);
        string result = "";
        if (update)
        {
            int dropped = 0;
            for (int f = 0; f < forced.Count; f++)
            {
                if (applied.Contains(forced[f])) continue;
                applied.Add(forced[f]);
                string key = forced[f].Substring(0, forced[f].LastIndexOf('@'));
                for (int i = keys.Count - 1; i >= 0; i--)
                {
                    if (keys[i] != key) continue;
                    keys.RemoveAt(i); vals.RemoveAt(i); secs.RemoveAt(i); names.RemoveAt(i);
                    dropped++;
                }
            }
            result = name + ": new defaults, your " + keys.Count + " settings kept" + (dropped > 0 ? ", " + dropped + " reset by this release" : "");
        }

        // write O only when it changed (it's read back the same way)
        List<string> oldKeys = new List<string>(), oldVals = new List<string>(), oldSecs = new List<string>(), oldNames = new List<string>();
        UsReadO(oPath, oldKeys, oldVals, oldSecs, oldNames);
        if (update || !UsSameEntries(keys, vals, oldKeys, oldVals)) UsWriteO(oPath, name, keys, vals, secs, names, applied);
        if (update) File.Copy(dPath, bPath, true);
        if (update || l == null)
        {
            UsWriteLines(lPath, UsMerge(d, keys, vals, secs, names));
            if (!update) result = name + ": made again from the defaults and your " + keys.Count + " settings";
        }
        if (!File.Exists(bPath)) File.Copy(dPath, bPath, true);
        return result;
    }

    static string UsResetCore(string scripts, string saveRoot, string name, string dPath)
    {
        string user = UsWhere(scripts, saveRoot);
        Directory.CreateDirectory(user);
        string oPath = Path.Combine(user, name);
        if (File.Exists(oPath)) File.Move(oPath, oPath + ".reset-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        List<string> none = new List<string>();
        UsWriteO(oPath, name, none, new List<string>(), new List<string>(), new List<string>(), UsTokens(UsReadForce(dPath + ".force")));
        File.Copy(dPath, oPath + ".base", true);
        UsWriteLines(Path.Combine(scripts, name), UsReadLines(dPath));
        return name + ": back to the defaults";
    }

    // ---------------------------------------------------------------- ini text

    // Latin-1: every byte is one char and back, so a file is written back byte for byte (a UTF-8 comment, a BOM)
    static Encoding UsBytes()
    {
        return Encoding.GetEncoding(28591);
    }

    static List<string> UsReadLines(string path)
    {
        string text = UsBytes().GetString(File.ReadAllBytes(path));   // ReadAllText would drop a BOM
        string[] parts = text.Replace("\r\n", "\n").Split('\n');
        List<string> lines = new List<string>(parts.Length + 1);
        for (int i = 0; i < parts.Length; i++) lines.Add(parts[i]);
        // the file's line break ("\r\n" or "\n") rides along as one extra last element; UsWriteLines takes it off
        lines.Add(text.Contains("\r\n") || text.Length == 0 ? "\r\n" : "\n");
        return lines;
    }

    // lines from UsReadLines (the last element is the line break); written through a temp file
    static void UsWriteLines(string path, List<string> lines)
    {
        string nl = lines[lines.Count - 1];
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < lines.Count - 1; i++)
        {
            if (i > 0) sb.Append(nl);
            sb.Append(lines[i]);
        }
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, sb.ToString(), UsBytes());
        if (File.Exists(path)) File.Replace(tmp, path, null);
        else File.Move(tmp, path);
    }

    static string UsBare(string line)
    {
        // a BOM, as Latin-1 (EF BB BF) or as one char; a loop, not TrimStart(char[]): a constant array would bring another
        // type (<PrivateImplementationDetails>) the copier can't take
        string t = line.Trim();
        int i = 0;
        while (i < t.Length && (t[i] == 'ï' || t[i] == '»' || t[i] == '¿' || t[i] == '﻿')) i++;
        return i == 0 ? t : t.Substring(i).Trim();
    }

    static bool UsComment(string t)
    {
        return t.Length == 0 || t.StartsWith(";") || t.StartsWith("#") || t.StartsWith("//");
    }

    // The entries of an ini, in order: lower-case "section\nkey", value, line index, section and key as written.
    // The first of a duplicated key wins (later ones are left alone).
    static void UsParse(List<string> lines, List<string> keys, List<string> vals, List<int> at, List<string> secs, List<string> names)
    {
        string sec = "";
        for (int i = 0; i < lines.Count - 1; i++)
        {
            string t = UsBare(lines[i]);
            if (UsComment(t)) continue;
            if (t.StartsWith("[") && t.EndsWith("]")) { sec = t.Substring(1, t.Length - 2).Trim(); continue; }
            int eq = t.IndexOf('=');
            if (eq <= 0) continue;
            string name = t.Substring(0, eq).Trim();
            string key = (sec + "\n" + name).ToLowerInvariant();
            if (keys.Contains(key)) continue;
            keys.Add(key);
            vals.Add(t.Substring(eq + 1).Trim());
            at.Add(i);
            secs.Add(sec);
            names.Add(name);
        }
    }

    static bool UsSameValue(string a, string b)
    {
        return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    // The entries of `live` that differ from `defaults` (or that it lacks), in live's order.
    static void UsDiff(List<string> live, List<string> defaults, List<string> keys, List<string> vals, List<string> secs, List<string> names)
    {
        List<string> lk = new List<string>(), lv = new List<string>(), ls = new List<string>(), ln = new List<string>();
        List<int> la = new List<int>();
        UsParse(live, lk, lv, la, ls, ln);
        List<string> dk = new List<string>(), dv = new List<string>(), ds = new List<string>(), dn = new List<string>();
        List<int> da = new List<int>();
        UsParse(defaults, dk, dv, da, ds, dn);
        Dictionary<string, int> dIndex = new Dictionary<string, int>();
        for (int i = 0; i < dk.Count; i++) dIndex[dk[i]] = i;
        for (int i = 0; i < lk.Count; i++)
        {
            int j;
            if (dIndex.TryGetValue(lk[i], out j) && UsSameValue(lv[i], dv[j])) continue;
            keys.Add(lk[i]); vals.Add(lv[i]); secs.Add(ls[i]); names.Add(ln[i]);
        }
    }

    // D + O: each O value put into D's own line; keys D lacks after the last setting of their section; sections D
    // lacks at the end.
    static List<string> UsMerge(List<string> d, List<string> keys, List<string> vals, List<string> secs, List<string> names)
    {
        List<string> lines = UsCopy(d);
        for (int o = 0; o < keys.Count; o++)
        {
            List<string> k = new List<string>(), v = new List<string>(), s = new List<string>(), n = new List<string>();
            List<int> at = new List<int>();
            UsParse(lines, k, v, at, s, n);
            int hit = k.IndexOf(keys[o]);
            if (hit >= 0)
            {
                string raw = lines[at[hit]];
                int eq = raw.IndexOf('=');
                lines[at[hit]] = raw.Substring(0, eq).TrimEnd() + " = " + vals[o];
                continue;
            }
            string line = names[o] + " = " + vals[o];
            int head = -1, end = -1;
            for (int i = 0; i < lines.Count - 1; i++)
            {
                string t = UsBare(lines[i]);
                if (t.StartsWith("[") && t.EndsWith("]"))
                {
                    if (head >= 0) break;
                    if (string.Equals(t.Substring(1, t.Length - 2).Trim(), secs[o], StringComparison.OrdinalIgnoreCase)) { head = i; end = i; }
                    continue;
                }
                if (head >= 0 && !UsComment(t)) end = i;
            }
            if (head >= 0) { lines.Insert(end + 1, line); continue; }
            // a section D lacks: at the end (before a trailing empty line, if the file ends with a line break)
            int tail = lines.Count - 1;
            if (tail > 0 && lines[tail - 1].Length == 0) tail--;
            List<string> add = new List<string>();
            if (tail > 0 && UsBare(lines[tail - 1]).Length > 0) add.Add("");
            add.Add("[" + secs[o] + "]");
            add.Add(line);
            for (int a = add.Count - 1; a >= 0; a--) lines.Insert(tail, add[a]);
        }
        return lines;
    }

    static bool UsSame(List<string> a, List<string> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count - 1; i++) if (a[i] != b[i]) return false;
        return true;
    }

    static bool UsSameEntries(List<string> k1, List<string> v1, List<string> k2, List<string> v2)
    {
        if (k1.Count != k2.Count) return false;
        for (int i = 0; i < k1.Count; i++) if (k1[i] != k2[i] || v1[i] != v2[i]) return false;
        return true;
    }

    // ---------------------------------------------------------------- O, force, changed

    static void UsWriteO(string path, string name, List<string> keys, List<string> vals, List<string> secs, List<string> names, List<string> applied)
    {
        List<string> lines = new List<string>();
        lines.Add("; GTA VI HUD: your settings for " + name + ", kept here so updates don't reset them.");
        lines.Add("; Only what differs from the shipped defaults. Change settings in the game (HUD OPTIONS) or in");
        lines.Add("; scripts\\" + name + " as before: this file follows by itself. HUD OPTIONS > RESET ALL SETTINGS starts over.");
        StringBuilder done0 = new StringBuilder();
        for (int i = 0; i < applied.Count; i++) { if (i > 0) done0.Append('|'); done0.Append(applied[i].Replace('\n', '/')); }   // "Section/Key@release" on the one line
        lines.Add("; applied = " + done0.ToString());
        // grouped by section, in the order the sections first come
        List<string> done = new List<string>();
        for (int i = 0; i < keys.Count; i++)
        {
            string sl = secs[i].ToLowerInvariant();
            if (done.Contains(sl)) continue;
            done.Add(sl);
            lines.Add("");
            lines.Add("[" + secs[i] + "]");
            for (int j = i; j < keys.Count; j++)
                if (secs[j].ToLowerInvariant() == sl) lines.Add(names[j] + " = " + vals[j]);
        }
        lines.Add("");
        lines.Add("\r\n");
        UsWriteLines(path, lines);
    }

    static void UsReadO(string path, List<string> keys, List<string> vals, List<string> secs, List<string> names)
    {
        if (!File.Exists(path)) return;
        List<int> at = new List<int>();
        UsParse(UsReadLines(path), keys, vals, at, secs, names);
    }

    static List<string> UsReadApplied(string path)
    {
        List<string> list = new List<string>();
        if (!File.Exists(path)) return list;
        List<string> lines = UsReadLines(path);
        for (int i = 0; i < lines.Count - 1; i++)
        {
            string t = UsBare(lines[i]);
            if (!t.StartsWith("; applied =")) continue;
            string[] parts = t.Substring(11).Split('|');
            for (int p = 0; p < parts.Length; p++)
            {
                string tok = parts[p].Trim();
                int sl = tok.IndexOf('/');
                if (sl > 0) list.Add(tok.Substring(0, sl) + "\n" + tok.Substring(sl + 1));
            }
            break;
        }
        return list;
    }

    // "Section/Key = release" -> "section\nkey@release"
    static List<string> UsReadForce(string path)
    {
        List<string> list = new List<string>();
        if (!File.Exists(path)) return list;
        List<string> lines = UsReadLines(path);
        for (int i = 0; i < lines.Count - 1; i++)
        {
            string t = UsBare(lines[i]);
            if (UsComment(t)) continue;
            int eq = t.IndexOf('='), sl = t.IndexOf('/');
            if (eq <= 0 || sl <= 0 || sl > eq) continue;
            string key = (t.Substring(0, sl).Trim() + "\n" + t.Substring(sl + 1, eq - sl - 1).Trim()).ToLowerInvariant();
            list.Add(key + "@" + t.Substring(eq + 1).Trim().ToLowerInvariant());
        }
        return list;
    }

    static List<string> UsTokens(List<string> forced)
    {
        return UsCopy(forced);
    }

    // a copy by hand: List<T>(IEnumerable<T>) and InsertRange take a generic interface the copier can't import
    static List<string> UsCopy(List<string> from)
    {
        List<string> to = new List<string>(from.Count);
        for (int i = 0; i < from.Count; i++) to.Add(from[i]);
        return to;
    }

    static bool UsForcedKey(List<string> forced, string key)
    {
        for (int i = 0; i < forced.Count; i++)
            if (forced[i].StartsWith(key + "@", StringComparison.Ordinal)) return true;
        return false;
    }

    // "Section/Key = old | old" -> "section\nkey=old" each, lower case
    static List<string> UsReadChanged(string path)
    {
        List<string> list = new List<string>();
        if (!File.Exists(path)) return list;
        List<string> lines = UsReadLines(path);
        for (int i = 0; i < lines.Count - 1; i++)
        {
            string t = UsBare(lines[i]);
            if (UsComment(t)) continue;
            int eq = t.IndexOf('='), sl = t.IndexOf('/');
            if (eq <= 0 || sl <= 0 || sl > eq) continue;
            string key = (t.Substring(0, sl).Trim() + "\n" + t.Substring(sl + 1, eq - sl - 1).Trim()).ToLowerInvariant();
            string[] olds = t.Substring(eq + 1).Split('|');
            for (int p = 0; p < olds.Length; p++) list.Add(key + "=" + olds[p].Trim().ToLowerInvariant());
        }
        return list;
    }
}
