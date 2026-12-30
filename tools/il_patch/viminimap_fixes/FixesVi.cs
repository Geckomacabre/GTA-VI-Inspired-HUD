

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using GTA;
using GTA.Math;
using GTA.Native;

public class MiniMap : Script
{
    // ---- existing in ViMinimap.dll ----
    internal sealed class Renderer
    {
        internal Bitmap _mapBmp;
        internal byte[] _cover;
    }
    private static bool ViAltZoom() { return false; }
    internal static float ViPicZoom(float zoom) { return zoom; }
    internal static void Log(string msg) { }
    internal static bool ViIntOn() { return true; }
    internal static void ViIntLog(string msg) { }
    internal static bool ViRunning(int hash) { return false; }
    private static string _settingsPath;
    private static bool _vmOn;
    private static float _viNightF;
    private static Func<string> _viCoverFn;
    private static int _viCoverLookAt;
    private static int _viInternet;
    private static int _viCamera;
    public static Func<int, float, float, float, float, float[]> _viIntFn;
    public static int _viIntLookAt;
    public static int _viIntId;
    public static int _viIntAskAt;
    public static float _viIntFloorLo, _viIntFloorHi;
    public static volatile float[] _viIntPlan;
    public static volatile bool _viIntIn;
    public static float _viIntEase;
    public static int _viIntTick;
    public static int _viIntLogs;
    public static float _viIntZoomK;

    // ---- NEW ----
    public static Stopwatch _viFixClock;
    public static volatile bool _viAnyInt;          // the player is in some interior (whatever Interiors= says)
    public static volatile bool _viIntFoot;         // ... and on foot
    public static volatile bool _viIntAnswered;     // the current interior's ask has its answer (plan or none)
    public static volatile bool _viIntPending;      // an ask is out on the ThreadPool
    public static volatile object[] _viIntDone;     // its answer: { seq, interior id, float[] plan, log line }
    public static int _viIntSeq;
    public static float _viIntEase2;                // no-plan interior zoom, eased (map thread)
    public static float _viPeekEase;                // P12 zoom-out, eased (map thread)
    public static volatile int _viPeekUntil;        // ViNow time the tap's zoom-out ends
    public static int _viTapDown;
    public static bool _viTapWas;
    public static int _viFixAt;
    public static bool _viFixRead;
    public static volatile int _viOpDay, _viOpNight, _viPeekPct, _viIndoorPct;   // 0: not read yet
    public static volatile bool _viHeightIndoors;

    // ---------------------------------------------------------------- clock
    // Milliseconds from a Stopwatch, starting at 1,000,000: never 0 or negative, so "now - field >= 0" with a field
    // still at 0 always passes, however long Windows has been up.
    internal static int ViNow()
    {
        Stopwatch c = _viFixClock;
        if (c == null) { c = Stopwatch.StartNew(); _viFixClock = c; }
        return unchecked((int)(c.ElapsedMilliseconds + 1000000L));
    }

    // ---------------------------------------------------------------- game side (OnTick)
    private static bool ViIntAltZoom()
    {
        try
        {
            ViFixSettings();
            ViPeekTick();
            Ped p = Game.Player.Character;
            int any = Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, p);
            _viAnyInt = any != 0;
            _viIntFoot = any != 0 && !p.IsInVehicle();    // road tunnels are interiors too: the room zoom only on foot
            int id = any != 0 && ViIntOn() ? any : 0;
            ViIntTake();
            if (id == 0)
            {
                if (_viIntId != 0) ViIntLog("left interior " + _viIntId);
                _viIntIn = false;
                _viIntId = 0;
                _viIntAnswered = true;       // rooms off, or outside: nothing to wait for
            }
            else
            {
                Vector3 pos = p.Position;
                int now = ViNow();
                if (id != _viIntId) _viIntAnswered = false;   // a new interior: no "no plan" zoom until its answer is in
                bool floorChanged = _viIntPlan != null && (pos.Z < _viIntFloorLo || pos.Z > _viIntFloorHi);
                if ((id != _viIntId || floorChanged) && now - _viIntAskAt >= 0 && !_viIntPending)
                {
                    _viIntAskAt = now + 1000;
                    _viIntId = id;
                    _viIntSeq++;
                    bool asked = false;
                    if (ViIntBind())
                    {
                        OutputArgument at = new OutputArgument(), hash = new OutputArgument();
                        Function.Call(Hash.GET_INTERIOR_LOCATION_AND_NAMEHASH, id, at, hash);
                        Vector3 ip = at.GetResult<Vector3>();
                        int h = hash.GetResult<int>();
                        object[] job = new object[] { _viIntSeq, id, h, ip.X, ip.Y, ip.Z, pos.X, pos.Y, pos.Z };
                        _viIntPending = true;
                        asked = ThreadPool.QueueUserWorkItem(new WaitCallback(ViIntWork), job);
                        if (!asked) _viIntPending = false;
                    }
                    if (!asked)
                    {
                        // no ViMap3D: no plan, as before
                        _viIntIn = false;
                        _viIntPlan = null;
                        _viIntAnswered = true;
                    }
                }
                _viIntIn = _viIntPlan != null;
            }
        }
        catch (Exception e)
        {
            _viIntIn = false;
            if (_viIntLogs < 40) { _viIntLogs++; ViIntLog("interior: " + e.Message); }
        }
        return ViAltZoom();
    }

    // The ThreadPool side of an ask: ViMap3D's plan for the interior (pure managed code: no natives here). Nothing may
    // escape a ThreadPool callback (it would end the game), so everything is caught; the log line is written by ViIntTake.
    internal static void ViIntWork(object state)
    {
        try
        {
            object[] job = (object[])state;
            float[] plan = null;
            string line;
            try
            {
                int id = (int)job[1], h = (int)job[2];
                float ix = (float)job[3], iy = (float)job[4], iz = (float)job[5], px = (float)job[6], py = (float)job[7], pz = (float)job[8];
                Func<int, float, float, float, float, float[]> fn = _viIntFn;
                plan = fn != null ? fn(h, ix, iy, iz, pz) : null;
                line = "interior " + id + " hash " + h.ToString("X8") + " at " + ix.ToString("0.00") + "," + iy.ToString("0.00") + "," + iz.ToString("0.00") +
                    ", player " + px.ToString("0.00") + "," + py.ToString("0.00") + "," + pz.ToString("0.00");
                if (plan == null) line += ": no plan (not one of ours)";
                else
                {
                    float c = (float)Math.Cos(plan[3]), s = (float)Math.Sin(plan[3]), dx = px - plan[0], dy = py - plan[1];
                    line += ": placement " + plan[0].ToString("0.00") + "," + plan[1].ToString("0.00") + "," + plan[2].ToString("0.00") + " heading " +
                        (plan[3] * 57.29578f).ToString("0.0") + " deg, floor " + (int)plan[5] + " (z " + plan[4].ToString("0.00") + "), player local " +
                        (dx * c + dy * s).ToString("0.00") + "," + (-dx * s + dy * c).ToString("0.00") + "," + (pz - plan[2]).ToString("0.00") + ", " + plan.Length + " values";
                }
            }
            catch (Exception e) { plan = null; line = "interior: " + e.Message; }
            _viIntDone = new object[] { job[0], job[1], plan, line };
        }
        catch (Exception) { }
        _viIntPending = false;
    }

    // The ask's answer, on the game thread: dropped if a newer ask went out since or the player is elsewhere now.
    internal static void ViIntTake()
    {
        object[] d = _viIntDone;
        if (d == null) return;
        _viIntDone = null;
        if (d[3] is string) ViIntLog((string)d[3]);
        if ((int)d[0] != _viIntSeq || (int)d[1] != _viIntId) return;
        float[] plan = d[2] as float[];
        if (plan != null)
        {
            float fz = plan[2] + plan[4];
            _viIntFloorLo = fz - 0.8f;
            _viIntFloorHi = fz + 3.2f;
            // In before the plan: the map thread drops a plan only while In is false (and only the one it saw)
            _viIntIn = true;
            _viIntPlan = plan;
        }
        else
        {
            _viIntIn = false;
            _viIntPlan = null;
        }
        _viIntAnswered = true;
    }

    // ViMap3D.Interiors.MinimapPlan, bound once (looked for again every 5 s until then)
    internal static bool ViIntBind()
    {
        if (_viIntFn != null) return true;
        int now = ViNow();
        if (now - _viIntLookAt < 0) return false;
        _viIntLookAt = now + 5000;
        try
        {
            Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].GetName().Name != "ViMap3D") continue;
                Type t = all[i].GetType("ViMap3D.Interiors", false);
                MethodInfo m = t != null ? t.GetMethod("MinimapPlan", BindingFlags.Public | BindingFlags.Static, null,
                    new Type[] { typeof(int), typeof(float), typeof(float), typeof(float), typeof(float) }, null) : null;
                if (m != null && m.ReturnType == typeof(float[]))
                {
                    _viIntFn = (Func<int, float, float, float, float, float[]>)Delegate.CreateDelegate(typeof(Func<int, float, float, float, float, float[]>), m);
                    ViIntLog("interiors from ViMap3D");
                    return true;
                }
            }
        }
        catch (Exception e) { ViIntLog("interiors: " + e.Message); }
        return false;
    }

    // ViExtras.ScreenCover.Why, bound once; the game's own answer without it (viminimap_cover's, on ViNow)
    internal static string ViCoverWhy()
    {
        int now = ViNow();
        if (_viCoverFn == null && now - _viCoverLookAt >= 0)
        {
            _viCoverLookAt = now + 5000;
            try
            {
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length && _viCoverFn == null; i++)
                {
                    if (all[i].GetName().Name != "ViExtras") continue;
                    Type t = all[i].GetType("ViExtras.ScreenCover", false);
                    MethodInfo m = t != null ? t.GetMethod("Why", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null) : null;
                    if (m != null && m.ReturnType == typeof(string))
                    {
                        _viCoverFn = (Func<string>)Delegate.CreateDelegate(typeof(Func<string>), m);
                        Log("hides with ViExtras' ScreenCover");
                    }
                }
            }
            catch (Exception e) { Log("ScreenCover: " + e.Message); }
        }
        if (_viCoverFn != null)
        {
            try { return _viCoverFn(); }
            catch (Exception e) { _viCoverFn = null; Log("ScreenCover: " + e.Message); }
        }
        if (_viInternet == 0)
        {
            _viInternet = Game.GenerateHash("appinternet");
            _viCamera = Game.GenerateHash("appcamera");
        }
        if (ViRunning(_viInternet)) return "the phone's internet browser";
        if (ViRunning(_viCamera)) return "the phone's camera";
        if (Function.Call<bool>(Hash.IS_HUD_HIDDEN)) return "the game hides its HUD";
        return null;
    }

    // ViAltGather's "_viAltAir = ViAltZoom()": no height view inside any interior (B10), unless HeightIndoors=1
    internal static bool ViFixAltAir()
    {
        if (_viAnyInt && !_viHeightIndoors) return true;
        return ViAltZoom();
    }

    // P12: a tap of INPUT_MULTIPLAYER_INFO (Z / d-pad down) starts the 2.5 s zoom-out; a hold doesn't
    internal static void ViPeekTick()
    {
        bool down = false;
        try { down = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 20) || Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, 20); }
        catch (Exception) { }
        int now = ViNow();
        if (down && !_viTapWas) _viTapDown = now;
        if (!down && _viTapWas && now - _viTapDown <= 300) _viPeekUntil = now + 2500;
        _viTapWas = down;
    }

    // MiniMap.settings MapOpacity, MapOpacityNight, PeekZoomOut, IndoorZoom (percent), HeightIndoors (0/1); every 2 s
    internal static void ViFixSettings()
    {
        int now = ViNow();
        if (_viFixRead && now - _viFixAt < 2000) return;
        _viFixRead = true;
        _viFixAt = now;
        int day = 85, night = 50, peek = 200, indoor = 200;
        bool height = false;
        try
        {
            string path = _settingsPath;
            if (path != null && System.IO.File.Exists(path))
            {
                string[] lines = System.IO.File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string t = lines[i];
                    int eq = t.IndexOf('=');
                    if (eq <= 0 || t.TrimStart().StartsWith(";")) continue;
                    string k = t.Substring(0, eq).Trim(), v = t.Substring(eq + 1).Trim();
                    int n;
                    if (!int.TryParse(v, out n)) continue;
                    if (string.Equals(k, "MapOpacity", StringComparison.OrdinalIgnoreCase)) day = Math.Max(20, Math.Min(100, n));
                    else if (string.Equals(k, "MapOpacityNight", StringComparison.OrdinalIgnoreCase)) night = Math.Max(20, Math.Min(100, n));
                    else if (string.Equals(k, "PeekZoomOut", StringComparison.OrdinalIgnoreCase)) peek = Math.Max(100, Math.Min(400, n));
                    else if (string.Equals(k, "IndoorZoom", StringComparison.OrdinalIgnoreCase)) indoor = Math.Max(100, Math.Min(400, n));
                    else if (string.Equals(k, "HeightIndoors", StringComparison.OrdinalIgnoreCase)) height = n != 0;
                }
            }
        }
        catch (Exception) { }
        _viOpDay = day; _viOpNight = night; _viPeekPct = peek; _viIndoorPct = indoor; _viHeightIndoors = height;
    }

    // ---------------------------------------------------------------- the map side (Render, its own thread)
    internal static float ViIntPicZoom(float zoom)
    {
        float z = ViPicZoom(zoom);
        int now = ViNow();
        float dt = _viIntTick == 0 ? 0f : Math.Max(0f, Math.Min(0.1f, (now - _viIntTick) / 1000f));
        _viIntTick = now | 1;
        float[] plan = _viIntPlan;

        // B10: an interior with no plan (its answer in): IndoorZoom, eased over 0.4 s
        float inK = (_viIndoorPct > 0 ? _viIndoorPct : 200) / 100f;
        float t2 = _viIntFoot && _viIntAnswered && plan == null && inK > 1.001f ? 1f : 0f;
        if (_viIntEase2 < t2) _viIntEase2 = Math.Min(t2, _viIntEase2 + dt / 0.4f);
        else if (_viIntEase2 > t2) _viIntEase2 = Math.Max(t2, _viIntEase2 - dt / 0.4f);
        if (_viIntEase2 > 0f)
        {
            float e2 = _viIntEase2 * _viIntEase2 * (3f - 2f * _viIntEase2);
            z *= 1f + (Math.Max(1f, inK) - 1f) * e2;
        }

        // P12: the tap's zoom-out, eased over 0.25 s (not with the pictures: ViPicZoom has its own)
        float peekK = (_viPeekPct > 0 ? _viPeekPct : 200) / 100f;
        float tp = !_vmOn && peekK > 1.001f && _viPeekUntil - now > 0 ? 1f : 0f;
        if (_viPeekEase < tp) _viPeekEase = Math.Min(tp, _viPeekEase + dt / 0.25f);
        else if (_viPeekEase > tp) _viPeekEase = Math.Max(tp, _viPeekEase - dt / 0.25f);
        float peekDiv = 1f;
        if (_viPeekEase > 0f)
        {
            float ep = _viPeekEase * _viPeekEase * (3f - 2f * _viPeekEase);
            peekDiv = 1f + (Math.Max(1f, peekK) - 1f) * ep;
        }

        // the planned room (viminimap_interior's, unchanged)
        float target = _viIntIn && plan != null ? 1f : 0f;
        if (_viIntEase < target) _viIntEase = Math.Min(target, _viIntEase + dt / 0.4f);
        else if (_viIntEase > target) _viIntEase = Math.Max(target, _viIntEase - dt / 0.4f);
        if (_viIntEase <= 0f)
        {
            if (!_viIntIn && plan != null) Interlocked.CompareExchange(ref _viIntPlan, null, plan);   // eased out: the plan goes, unless a new one just came
            return z / peekDiv;
        }
        if (plan == null) return z / peekDiv;
        float e = _viIntEase * _viIntEase * (3f - 2f * _viIntEase);
        float fit = 0.7f * 113f / Math.Max(4f, plan[6]) / Math.Max(0.01f, z);
        fit = Math.Max(2f, Math.Min(4f, fit)) * (_viIntZoomK > 0f ? _viIntZoomK : 2f);   // VI is close: a few metres around the player
        return z * (1f + (fit - 1f) * e) / peekDiv;
    }

    // B9: the map's ground at MapOpacity by day, MapOpacityNight by night (percent, mixed by the night fraction the
    // colours use); roads and buildings a fifth of the rest more opaque. Icons, the route and the frame stay opaque.
    internal static void ViMapAlpha(Renderer r)
    {
        Bitmap bmp = r._mapBmp;
        byte[] cover = r._cover;
        int width = bmp.Width, height = bmp.Height;
        float day = (_viOpDay > 0 ? _viOpDay : 85) / 100f, night = (_viOpNight > 0 ? _viOpNight : 50) / 100f;
        float f = Math.Max(0f, Math.Min(1f, _viNightF));
        float lo = Math.Max(0.2f, Math.Min(1f, day + (night - day) * f));
        float hi = lo + 0.2f * (1f - lo);
        BitmapData d = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
        try
        {
            byte[] row = new byte[d.Stride];
            bool hasCover = cover != null && cover.Length >= width * height;
            for (int i = 0; i < height; i++)
            {
                IntPtr p = d.Scan0 + i * d.Stride;
                Marshal.Copy(p, row, 0, d.Stride);
                for (int j = 0; j < width; j++)
                {
                    float c = hasCover ? cover[i * width + j] / 255f : 0f;
                    float k = lo + (hi - lo) * c;
                    int o = j * 4;
                    row[o] = (byte)(row[o] * k + 0.5f);
                    row[o + 1] = (byte)(row[o + 1] * k + 0.5f);
                    row[o + 2] = (byte)(row[o + 2] * k + 0.5f);
                    row[o + 3] = (byte)(255f * k + 0.5f);
                }
                Marshal.Copy(row, 0, p, d.Stride);
            }
        }
        finally { bmp.UnlockBits(d); }
    }
}
