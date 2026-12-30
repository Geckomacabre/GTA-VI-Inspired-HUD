

using System;
using System.Drawing;
using System.IO;
using System.Text;
using GTA;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;

public static class ViTexPath
{
    public static bool _viTexPathDone;
    public static bool _vtpCfgRead;
    public static bool _vtpOn;
    public static string _vtpDir;
    public static bool _vtpDirTried;
    public static int _vtpLogged;

    // ---------------------------------------------------------------- Scene.Sprite's two constructors
    public static CustomSprite ViTexSprite3(string path, SizeF size, PointF pos)
    {
        return new CustomSprite(VtpPath(path), size, pos);
    }

    public static CustomSprite ViTexSprite6(string path, SizeF size, PointF pos, Color color, float rotation, bool centered)
    {
        return new CustomSprite(VtpPath(path), size, pos, color, rotation, centered);
    }

    static bool VtpAscii(string s)
    {
        if (s == null) return true;
        for (int i = 0; i < s.Length; i++) if (s[i] > 126 || s[i] < 32) return false;
        return true;
    }

    static string VtpPath(string path)
    {
        try
        {
            if (string.IsNullOrEmpty(path) || VtpAscii(path)) return path;
            if (!_vtpCfgRead)
            {
                _vtpCfgRead = true;
                _vtpOn = true;
                try
                {
                    H h = H._vwHud;
                    if (h != null) _vtpOn = h.Settings.GetValue("Settings", "AsciiTextures", true);
                }
                catch { }
            }
            if (!_vtpOn || !File.Exists(path)) return path;
            string dir = VtpDir(path);
            if (dir == null) return path;
            string name = Path.GetFileName(path);
            string ext = Path.GetExtension(path);
            // the same file name from two folders (Status\x.png, Keys\x.png) must not share a copy
            string tag = VtpHash(Path.GetDirectoryName(path) ?? "").ToString("x8");
            string copy = Path.Combine(dir, VtpAscii(name) ? tag + "_" + name : tag + "_" + VtpHash(name).ToString("x8") + ext);
            var src = new FileInfo(path);
            var dst = new FileInfo(copy);
            if (!dst.Exists || dst.Length != src.Length || dst.LastWriteTimeUtc != src.LastWriteTimeUtc)
            {
                File.Copy(path, copy, true);
                File.SetLastWriteTimeUtc(copy, src.LastWriteTimeUtc);
                if (_vtpLogged < 3)
                {
                    _vtpLogged++;
                    VtpLog("the game path has characters Script Hook V's texture loader can't read: pictures load from copies in " + dir);
                }
            }
            return copy;
        }
        catch (Exception ex)
        {
            if (_vtpLogged < 6)
            {
                _vtpLogged++;
                VtpLog("couldn't make an ASCII copy of a picture (" + ex.GetType().Name + "): the path is used as it is");
            }
            return path;
        }
    }

    static string VtpDir(string sample)
    {
        if (_vtpDirTried) return _vtpDir;
        _vtpDirTried = true;
        string a = null, b = null;
        try { a = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GTA VI HUD", "Textures"); } catch { }
        try { b = Path.Combine(Path.GetPathRoot(Path.GetFullPath(sample)), "GTA VI HUD Textures"); } catch { }
        for (int k = 0; k < 2; k++)
        {
            string d = k == 0 ? a : b;
            if (string.IsNullOrEmpty(d) || !VtpAscii(d)) continue;
            try
            {
                Directory.CreateDirectory(d);
                string probe = Path.Combine(d, ".probe");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                _vtpDir = d;
                return d;
            }
            catch { }
        }
        VtpLog("no ASCII folder to copy the pictures to (tried ProgramData and the drive's root): pictures load from the game path");
        return null;
    }

    static uint VtpHash(string s)
    {
        // FNV-1a over the lower-case UTF-16 text
        uint h = 2166136261;
        string t = s.ToLowerInvariant();
        for (int i = 0; i < t.Length; i++)
        {
            h ^= t[i];
            h *= 16777619;
        }
        return h;
    }

    static void VtpLog(string line)
    {
        try
        {
            H h = H._vwHud;
            string dir = h != null ? h.BaseDirectory : null;
            if (dir == null) return;
            File.AppendAllText(Path.Combine(dir, "GTA6Hud.textures.log"), DateTime.Now.ToString("HH:mm:ss") + " " + line + Environment.NewLine, Encoding.UTF8);
        }
        catch { }
    }

    // ---------------------------------------------------------------- the Lucia switch's outfit, checked
    public static void GTA6Hud__OutfitApply(Ped p, H.Outfit o)
    {
        if (p == null || o == null || !p.Exists()) return;
        for (int i = 0; i < 12; i++)
        {
            int d = o.D[i], t = o.T[i];
            if (d < 0) continue;
            int nd = Function.Call<int>(Hash.GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS, p, i);
            if (d >= nd) continue;
            int nt = Function.Call<int>(Hash.GET_NUMBER_OF_PED_TEXTURE_VARIATIONS, p, i, d);
            if (t < 0 || t >= nt) continue;
            if (!Function.Call<bool>(Hash.IS_PED_COMPONENT_VARIATION_VALID, p, i, d, t)) continue;
            Function.Call(Hash.SET_PED_COMPONENT_VARIATION, p, i, d, t, Math.Max(0, o.P[i]));
        }
        for (int j = 0; j < 8; j++)
        {
            int pi = o.PropI[j];
            if (pi < 0)
            {
                Function.Call(Hash.CLEAR_PED_PROP, p, j);
                continue;
            }
            int np = Function.Call<int>(Hash.GET_NUMBER_OF_PED_PROP_DRAWABLE_VARIATIONS, p, j);
            if (pi >= np) continue;
            int pt = Math.Max(0, o.PropT[j]);
            int npt = Function.Call<int>(Hash.GET_NUMBER_OF_PED_PROP_TEXTURE_VARIATIONS, p, j, pi);
            if (pt >= npt) pt = 0;
            if (npt <= 0) continue;
            Function.Call(Hash.SET_PED_PROP_INDEX, p, j, pi, pt, true);
        }
    }
}
