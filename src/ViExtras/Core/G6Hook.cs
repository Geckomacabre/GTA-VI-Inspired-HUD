// GTA6Hud's options hook (GTA6Hud step 70): HUD OPTIONS rows that GTA6Hud applies itself, side effects included.
using System;
using System.Collections.Generic;
using System.Reflection;

namespace ViExtras
{

    public static class G6Hook
    {
        /// <summary>The GTA6Hud keys the hook takes ("Section/Key").</summary>
        public static readonly HashSet<string> Keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Hud/StatusBars", "WeaponsOnBack/Enabled", "WeaponsOnBack/EquipAnimations", "Music/Enabled", "Cinematics/KillCamera",
            "Cinematics/CrashCamera", "Driving/SpinOuts", "Wheel/AllWeapons", "MiniMap/DayNight", "MiniMap/OnlyInVehicle",
            "MiniMap/SearchCircle",
        };

        private static MethodInfo _get, _set;
        private static long _lookedAt = long.MinValue;
        private static bool _logged;

        /// <summary>The hook is there (GTA6Hud with step 70 loaded).</summary>
        public static bool Present => Find();

        private static bool Find()
        {
            if (_get != null && _set != null) return true;
            long now = RealTime.Tick;
            if (_lookedAt != long.MinValue && now - _lookedAt < 10000) return false;
            _lookedAt = now;
            const BindingFlags F = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            try
            {
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type hud;
                    try { hud = asm.GetType("GTA6Hud.GTA6Hud", false); }
                    catch { continue; }
                    if (hud == null) continue;
                    MethodInfo g = hud.GetMethod("ViOptGet", F, null, new[] { typeof(string) }, null);
                    MethodInfo s = hud.GetMethod("ViOptSet", F, null, new[] { typeof(string), typeof(bool) }, null);
                    if (g != null && g.ReturnType == typeof(string) && s != null && s.ReturnType == typeof(bool))
                    {
                        _get = g; _set = s;
                        Log.Write("HudMenu", "GTA6Hud's options hook found (ViOptGet / ViOptSet)");
                        return true;
                    }
                }
            }
            catch (Exception ex) { if (!_logged) Log.Write("HudMenu", "GTA6Hud's options hook: " + ex.Message); }
            if (!_logged) { _logged = true; Log.Write("HudMenu", "GTA6Hud's options hook isn't there (GTA6Hud missing or before step 70): the old rows"); }
            return false;
        }

        public static string Get(string key)
        {
            if (!Keys.Contains(key) || !Find()) return null;
            try { return _get.Invoke(null, new object[] { key }) as string; }
            catch (Exception ex) { Log.Write("HudMenu", "ViOptGet " + key + ": " + (ex.InnerException ?? ex).Message); return null; }
        }

        /// <summary>GTA6Hud applies and saves it; false without the hook, for a key it doesn't know, or when it fails.</summary>
        public static bool Set(string key, bool on)
        {
            if (!Keys.Contains(key) || !Find()) return false;
            try { return (bool)_set.Invoke(null, new object[] { key, on }); }
            catch (Exception ex) { Log.Write("HudMenu", "ViOptSet " + key + ": " + (ex.InnerException ?? ex).Message); return false; }
        }
    }
}
