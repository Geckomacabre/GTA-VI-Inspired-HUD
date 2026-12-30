// The 3D minimap's city picture. ViMinimap asks for it here (bound by reflection, the way it binds Interiors.MinimapPlan):
//     int ViMap3D.CityMap.Draw(float[] values, IntPtr bgra, int stride, byte[] cover)      0 = drawn
// The picture is drawn by ViMap3D\vimap.dll (tools\vimap) on its own off-screen Direct3D 11 device, from ViMap3D\city.bin,
// ground.bin and masks.bin (tools\mapbake: Los Santos's own far-distance models, roads, water, sand, greenery, hills).
// Anything missing or failing gives a non-zero answer and ViMinimap draws its old map, so this can never take the map away.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace ViMap3D
{
    public static class CityMap
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibraryW(string path);
        [DllImport("vimap.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        static extern int VM_Init(string dataDir);
        [DllImport("vimap.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern int VM_Draw(float[] a, int n, IntPtr bgra, int stride, byte[] cover);
        [DllImport("vimap.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr VM_Error();
        [DllImport("vimap.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern void VM_Close();

        /// <summary>How many values Draw wants (vimap.h, VM_A_*): x, y, cos, sin, pixels a metre, width, height, den0, altA, anchor, tk,
        /// night, lift, persp, tilt, height scale, height ceiling, sink0, sink1, haze, shadow, outline, hill, supersampling, palette, lanes.</summary>
        public const int Values = 26;

        /// <summary>The folder holding vimap.dll and the three data files. Set before the first Draw to use another one.</summary>
        public static string Folder;
        public static string LastError = "";

        static readonly object Gate = new object();
        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static bool _loaded, _ready;
        static int _fails;              // starts in a row that failed
        static long _retryAt;           // no new start before this (Clock ms)
        static bool _said;

        /// <summary>Draws the map into bgra (premultiplied, opaque, top row first, stride bytes a row). cover, if given, gets
        /// width * height bytes: how much of each pixel a standing building covers. 0 = drawn.</summary>
        public static int Draw(float[] a, IntPtr bgra, int stride, byte[] cover)
        {
            if (a == null || a.Length < Values || bgra == IntPtr.Zero) return 90;
            int pw = (int)(a[5] + 0.5f), ph = (int)(a[6] + 0.5f);
            if (pw < 8 || ph < 8 || pw > 4096 || ph > 4096 || stride < pw * 4) return 91;
            if (cover != null && cover.Length < pw * ph) return 92;
            lock (Gate)
            {
                if (!_ready && !Start()) return 93;
                int rc;
                try { rc = VM_Draw(a, Values, bgra, stride, cover); }
                catch (Exception e) { rc = 94; LastError = e.GetType().Name + ": " + e.Message; }
                if (rc == 0) { _fails = 0; return 0; }
                if (rc != 94) LastError = Text();
                // 1 = the renderer closed itself (the graphics device went away); 94 = the call itself failed
                if (rc == 1 || rc == 94) { _ready = false; Failed("draw " + rc + ": " + LastError); }
                else if (!_said) { _said = true; Map3D.Log("city map: draw " + rc + ": " + LastError); }
                return rc;
            }
        }

        /// <summary>Lets go of the device and the data (the next Draw starts again).</summary>
        public static void Close()
        {
            lock (Gate)
            {
                if (_loaded) { try { VM_Close(); } catch (Exception) { } }
                _ready = false;
            }
        }

        static bool Start()
        {
            long now = Clock.ElapsedMilliseconds;
            if (_fails >= 5 || now < _retryAt) return false;
            try
            {
                string dir = Folder ?? Path.Combine(Interiors.Dir(), "ViMap3D");
                string dll = Path.Combine(dir, "vimap.dll");
                if (!File.Exists(dll) || !File.Exists(Path.Combine(dir, "city.bin")) || !File.Exists(Path.Combine(dir, "ground.bin")) || !File.Exists(Path.Combine(dir, "masks.bin")))
                {
                    _fails = 5; LastError = "files missing in " + dir; Map3D.Log("city map: " + LastError + " (the old minimap stays)");
                    return false;
                }
                if (!_loaded)
                {
                    if (LoadLibraryW(dll) == IntPtr.Zero) { Failed("vimap.dll did not load: error " + Marshal.GetLastWin32Error()); return false; }
                    _loaded = true;
                }
                int rc = VM_Init(dir);
                if (rc != 0) { Failed("start " + rc + ": " + Text()); return false; }
                _ready = true; _said = false;
                Map3D.Log("city map: ready (" + dir + ")");
                return true;
            }
            catch (Exception e) { Failed("start: " + e.GetType().Name + ": " + e.Message); return false; }
        }

        static void Failed(string why)
        {
            _fails++; _retryAt = Clock.ElapsedMilliseconds + 10000L * _fails; LastError = why;
            Map3D.Log("city map: " + why + (_fails >= 5 ? " (given up: the old minimap stays)" : ""));
        }

        static string Text()
        {
            try { IntPtr p = VM_Error(); return p == IntPtr.Zero ? "" : Marshal.PtrToStringAnsi(p); }
            catch (Exception) { return ""; }
        }
    }
}
