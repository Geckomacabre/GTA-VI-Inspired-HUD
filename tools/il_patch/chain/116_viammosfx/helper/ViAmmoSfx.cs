

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;
using WT = GTA6Hud.WeaponTransfer;
using WS = GTA6Hud.WavSfx;

public static class ViAmmoSfx
{
    static bool _viAmmoSfxDone;
    static int _vasCfgAt;
    static bool _vasCfgRead;
    static bool _vasAmmo;
    static bool _vasSfx;

    // the share ViDropAmmo last worked out: the gun, the pool it read, what goes with the gun, when
    static int _vasHash;
    static int _vasPool;
    static int _vasShare;
    static int _vasAt;

    static object _vasGate;
    static System.Collections.Hashtable _vasFmt;   // non-generic: the chain's copier can't take a generic out
    static System.Collections.Hashtable _vasData;

    [DllImport("winmm.dll", EntryPoint = "waveOutOpen")]
    static extern int VasWoOpen(out IntPtr hwo, uint device, IntPtr fmt, IntPtr callback, IntPtr instance, uint flags);
    [DllImport("winmm.dll", EntryPoint = "waveOutPrepareHeader")]
    static extern int VasWoPrepare(IntPtr hwo, IntPtr hdr, uint size);
    [DllImport("winmm.dll", EntryPoint = "waveOutWrite")]
    static extern int VasWoWrite(IntPtr hwo, IntPtr hdr, uint size);
    [DllImport("winmm.dll", EntryPoint = "waveOutUnprepareHeader")]
    static extern int VasWoUnprepare(IntPtr hwo, IntPtr hdr, uint size);
    [DllImport("winmm.dll", EntryPoint = "waveOutReset")]
    static extern int VasWoReset(IntPtr hwo);
    [DllImport("winmm.dll", EntryPoint = "waveOutClose")]
    static extern int VasWoClose(IntPtr hwo);
    [DllImport("winmm.dll", EntryPoint = "waveOutMessage")]
    static extern int VasWoMessage(IntPtr hwo, uint msg, out uint dw1, out uint dw2);
    [DllImport("winmm.dll", EntryPoint = "waveOutGetNumDevs")]
    static extern uint VasWoCount();

    static void VasCfg()
    {
        H hud = H._vwHud;
        int now = H.VtTick();
        if (_vasCfgRead && now - _vasCfgAt < 2000 && now - _vasCfgAt >= 0) return;
        _viAmmoSfxDone = true;
        _vasCfgAt = now;
        _vasAmmo = _vasSfx = true;
        if (hud == null) return;
        _vasCfgRead = true;
        try
        {
            ScriptSettings s = hud.Settings;
            _vasAmmo = s.GetValue("Wheel", "DropOwnAmmo", true);
            _vasSfx = s.GetValue("Sfx", "OffThread", true);
        }
        catch { }
    }

    // ---- #30: a gun that goes takes its own rounds --------------------------------------------------------------

    // Stands for Weapon.Ammo where a single gun is dropped or stored: what goes with it.
    public static int ViDropAmmo(Weapon w)
    {
        _vasHash = 0;
        int pool = w.Ammo;
        try
        {
            VasCfg();
            if (!_vasAmmo || pool <= 0) return pool;
            Ped p = Game.Player.Character;
            if (p == null || !p.Exists()) return pool;
            uint hash = (uint)w.Hash;
            if (Function.Call<int>(Hash.GET_WEAPON_CLIP_SIZE, hash) <= 0) return pool;
            int type = Function.Call<int>(Hash.GET_PED_AMMO_TYPE_FROM_WEAPON, p, hash);
            if (type == 0 || VasSameAmmo(p, w.Hash, type) == null) return pool;   // the last gun of its ammo: all of it
            int clip = w.AmmoInClip;
            int share = Math.Max(0, Math.Min(pool, clip));
            _vasHash = (int)hash;
            _vasPool = pool;
            _vasShare = share;
            _vasAt = H.VtTick();
            return share;
        }
        catch
        {
            _vasHash = 0;
            return pool;
        }
    }

    // another gun the player has that takes this ammo type, or null
    static Weapon VasSameAmmo(Ped p, WeaponHash not, int type)
    {
        List<Weapon> owned = WT.Owned(p);
        for (int i = 0; i < owned.Count; i++)
        {
            Weapon o = owned[i];
            if (o == null || o.Hash == not || o.Hash == WeaponHash.Unarmed) continue;
            if (Function.Call<int>(Hash.GET_PED_AMMO_TYPE_FROM_WEAPON, p, (uint)o.Hash) == type) return o;
        }
        return null;
    }

    public static void WeaponTransfer__Remove(Ped player, Weapon weapon)
    {
        int hash = _vasHash, pool = _vasPool, share = _vasShare, at = _vasAt;
        _vasHash = 0;
        try
        {
            int age = H.VtTick() - at;
            if (hash != 0 && hash == (int)(uint)weapon.Hash && age >= 0 && age < 2500 && share < pool && weapon.Ammo == pool)
            {
                int type = Function.Call<int>(Hash.GET_PED_AMMO_TYPE_FROM_WEAPON, player, (uint)weapon.Hash);
                Weapon keep = VasSameAmmo(player, weapon.Hash, type);
                if (type != 0 && keep != null)
                {
                    player.Weapons.Remove(weapon);
                    Function.Call(Hash.SET_PED_AMMO, player, (uint)keep.Hash, pool - share);
                    return;
                }
            }
        }
        catch { }
        Function.Call(Hash.SET_PED_AMMO, player, (uint)weapon.Hash, 0);
        player.Weapons.Remove(weapon);
    }

    // ---- #44: GTA6Hud's .wav sounds off the game's thread, never through the wave mapper -------------------------

    public static void WavSfx__Play(string file)
    {
        try
        {
            if (WS._dir == null) return;
            VasCfg();
            if (_vasSfx)
            {
                string path = Path.Combine(WS._dir, file);
                if (_vasFmt == null)
                {
                    _vasGate = new object();
                    _vasFmt = new System.Collections.Hashtable();
                    _vasData = new System.Collections.Hashtable();
                }
                byte[] fmt, data;
                string key = path.ToLowerInvariant();
                if (_vasFmt.ContainsKey(key)) { fmt = (byte[])_vasFmt[key]; data = (byte[])_vasData[key]; }
                else
                {
                    VasLoad(path, out fmt, out data);
                    _vasFmt[key] = fmt;
                    _vasData[key] = data;
                }
                if (data != null && data.Length > 0 && fmt != null && fmt.Length == 16)
                {
                    ThreadPool.QueueUserWorkItem(new WaitCallback(VasRun), new object[] { fmt, data });
                    return;
                }
                if (fmt != null) return;   // PCM, but nothing in it
                // not a PCM wave file (or unreadable): GTA6Hud's own way, below
            }
            VasMciPlay(file);
        }
        catch { }
    }

    // GTA6Hud's WavSfx.Play as it was (step 115's body)
    static void VasMciPlay(string file)
    {
        try
        {
            if (WS._dir == null) return;
            string text = Path.Combine(WS._dir, file);
            if (File.Exists(text))
            {
                string text2 = "vihudsfx" + WS._next++ % 6;
                WS.mciSendString("close " + text2, null, 0, IntPtr.Zero);
                if (WS.mciSendString("open \"" + text + "\" type waveaudio alias " + text2, null, 0, IntPtr.Zero) == 0)
                    WS.mciSendString("play " + text2, null, 0, IntPtr.Zero);
            }
        }
        catch { }
    }

    // fmt: the 16 bytes of a PCM "fmt " chunk (null: not a PCM wave file); data: the samples (null: no file / unreadable)
    static void VasLoad(string path, out byte[] fmt, out byte[] data)
    {
        fmt = null;
        data = null;
        try
        {
            if (!File.Exists(path)) { fmt = new byte[0]; return; }
            byte[] file = File.ReadAllBytes(path);
            if (file.Length < 12 || file[0] != (byte)'R' || file[1] != (byte)'I' || file[2] != (byte)'F' || file[3] != (byte)'F') return;
            byte[] f = null, d = null;
            int at = 12;
            while (at + 8 <= file.Length)
            {
                int len = BitConverter.ToInt32(file, at + 4);
                int body = at + 8;
                if (len < 0 || body + len > file.Length) len = file.Length - body;
                if (file[at] == (byte)'f' && file[at + 1] == (byte)'m' && file[at + 2] == (byte)'t' && file[at + 3] == (byte)' ' && len >= 16)
                {
                    f = new byte[16];
                    Buffer.BlockCopy(file, body, f, 0, 16);
                }
                else if (file[at] == (byte)'d' && file[at + 1] == (byte)'a' && file[at + 2] == (byte)'t' && file[at + 3] == (byte)'a')
                {
                    d = new byte[len];
                    Buffer.BlockCopy(file, body, d, 0, len);
                }
                at = body + len + (len & 1);
            }
            if (f == null || d == null || BitConverter.ToUInt16(f, 0) != 1) return;   // only plain PCM
            fmt = f;
            data = d;
        }
        catch
        {
            fmt = null;
            data = null;
        }
    }

    // Windows' preferred playback device by number, or -1 if there is none
    static int VasPreferred()
    {
        try
        {
            if (VasWoCount() == 0) return -1;
            uint dev, flags;
            if (VasWoMessage(new IntPtr(-1), 0x2000 + 21, out dev, out flags) == 0 && dev != 0xFFFFFFFF) return (int)dev;
            return 0;
        }
        catch { return -1; }
    }

    // a pool thread: one sound, start to end
    static void VasRun(object state)
    {
        IntPtr hwo = IntPtr.Zero, pf = IntPtr.Zero, buf = IntPtr.Zero, hdr = IntPtr.Zero;
        bool prepared = false;
        int ptr = IntPtr.Size;
        int hdrSize = ptr * 4 + 16;          // WAVEHDR: lpData, 2 DWORD, dwUser, 2 DWORD (dwFlags, dwLoops), lpNext, reserved
        int flagsAt = ptr * 2 + 8;
        try
        {
            object[] a = (object[])state;
            byte[] fmt = (byte[])a[0];
            byte[] data = (byte[])a[1];
            pf = Marshal.AllocHGlobal(18);
            Marshal.Copy(fmt, 0, pf, 16);
            Marshal.WriteInt16(pf, 16, 0);
            lock (_vasGate)
            {
                int dev = VasPreferred();
                if (dev < 0) return;
                if (VasWoOpen(out hwo, (uint)dev, pf, IntPtr.Zero, IntPtr.Zero, 0) != 0) { hwo = IntPtr.Zero; return; }
            }
            buf = Marshal.AllocHGlobal(data.Length);
            Marshal.Copy(data, 0, buf, data.Length);
            hdr = Marshal.AllocHGlobal(hdrSize);
            for (int i = 0; i < hdrSize; i++) Marshal.WriteByte(hdr, i, 0);
            Marshal.WriteIntPtr(hdr, 0, buf);
            Marshal.WriteInt32(hdr, ptr, data.Length);
            if (VasWoPrepare(hwo, hdr, (uint)hdrSize) != 0) return;
            prepared = true;
            if (VasWoWrite(hwo, hdr, (uint)hdrSize) != 0) return;
            int bytesPerSec = Math.Max(1, BitConverter.ToInt32(fmt, 8));
            DateTime giveUp = DateTime.UtcNow.AddSeconds(data.Length / (double)bytesPerSec + 2.0);
            while (DateTime.UtcNow < giveUp)
            {
                if ((Marshal.ReadInt32(hdr, flagsAt) & 1) != 0) break;   // WHDR_DONE
                Thread.Sleep(20);
            }
        }
        catch { }
        finally
        {
            try
            {
                if (hwo != IntPtr.Zero)
                {
                    VasWoReset(hwo);
                    if (prepared) VasWoUnprepare(hwo, hdr, (uint)hdrSize);
                    lock (_vasGate) VasWoClose(hwo);
                }
            }
            catch { }
            if (hdr != IntPtr.Zero) Marshal.FreeHGlobal(hdr);
            if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf);
            if (pf != IntPtr.Zero) Marshal.FreeHGlobal(pf);
        }
    }
}
