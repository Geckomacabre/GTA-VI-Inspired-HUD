// How the world is held still while the 3D map is on screen (2026-12-04).
//
// The 3D map draws world-space polygons under a script camera. The 2026-12-03 test showed that, with the game paused
// (GTA6Hud's SET_GAME_PAUSED), the screen keeps the last game frame: the camera and the polygons don't show. The probe
// (build\c7_zoom\probe_run) says which hold works. GTA6Hud.ini [PauseMap] Map3DFreeze picks one:
//   Pause      (default) the game stays paused, as GTA6Hud left it (the 2026-12-03 behaviour)
//   TimeScale  while a 3D frame is drawn: the game unpaused, SET_TIME_SCALE 0, the clock paused, the player (and their
//              vehicle) frozen in place and made invincible. Back as it was the moment the 3D view stops (another page,
//              the 2D view, the menu closing, an error, the watchdog), and the game paused again if GTA6Hud's pause
//              menu is still open (GTA6Hud then unpauses it itself when the menu finishes closing).
// GTA6Hud needs no change: it keeps its own _pmPaused true the whole time (it is what it sends as io[9]), disables all
// controls every frame while the menu is up, and never pauses again while the menu stays open.
using System;
using System.IO;
using System.Reflection;
using GTA;
using GTA.Native;

namespace ViMap3D
{
    public static class Freeze
    {
        public static bool Held;                  // TimeScale mode: the world is ours to hold
        static int _mode;                         // 0 not read yet, 1 Pause, 2 TimeScale
        static Entity _frozen;
        static bool _wasInvincible;
        // Beta 11 (pausing at speed and opening the map left the car standing still afterwards). Freezing the
        // vehicle (FREEZE_ENTITY_POSITION) throws its speed away, and unfreezing doesn't bring it back. Its velocity is
        // now read just before the freeze and given back just after the unfreeze. If it is still standing once the
        // menu has closed and the game runs again (it was paused in between), it is given once more, then forgotten.
        // GTA6Hud.ini [PauseMap] Map3DKeepSpeed = False: as before (frozen, then let go at a standstill).
        static bool _keepSpeed = true;
        static GTA.Math.Vector3 _speedWas;
        static bool _speedHeld;                   // _speedWas is what _frozen had when it was frozen
        static Entity _again;                     // given its speed back in Let; looked at once more when the menu has closed
        static GTA.Math.Vector3 _againSpeed;
        static int _againAt;                      // Environment.TickCount of that Let
        static int _againRunFrom = -1;            // Game.GameTime when the menu was first seen closed (-1: not yet)
        const float MovingMs = 0.5f;              // slower than this (m/s) there's nothing worth giving back
        const int AgainMaxMs = 600000;            // a menu left open longer than this: forget it
        const int AgainRunMs = 100;               // game time that must pass with the menu closed (the game clock stands while paused)
        static FieldInfo _pauseOpen;
        static bool _looked;

        public static bool TimeScaleMode()
        {
            if (_mode == 0)
            {
                _mode = 1;
                try
                {
                    string v = IniValue(Path.Combine(Interiors.Dir(), "GTA6Hud.ini"), "PauseMap", "Map3DFreeze");
                    if (v != null && v.Trim().Equals("TimeScale", StringComparison.OrdinalIgnoreCase)) _mode = 2;
                    string k = IniValue(Path.Combine(Interiors.Dir(), "GTA6Hud.ini"), "PauseMap", "Map3DKeepSpeed");
                    _keepSpeed = k == null || !k.Trim().Equals("False", StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception) { }
                Map3D.Log("hold while 3D: " + (_mode == 2 ? "TimeScale (unpaused, time scale 0, player frozen" + (_keepSpeed ? ", its speed given back after" : "") + ")" : "Pause (the game stays paused)"));
            }
            return _mode == 2;
        }

        /// <summary>Called by Frame before the camera, every 3D frame. False only if holding failed (then 2D).</summary>
        public static bool Hold()
        {
            if (!TimeScaleMode()) return true;
            if (!Held)
            {
                Ped p = Game.Player.Character;
                if (p == null || !p.Exists()) return false;
                Function.Call(Hash.SET_GAME_PAUSED, false);
                Function.Call(Hash.PAUSE_CLOCK, true);
                Entity e = p.IsInVehicle() ? (Entity)p.CurrentVehicle : p;
                if (e != null && e.Exists() && !e.IsPositionFrozen)
                {
                    _speedHeld = false;
                    if (_keepSpeed)
                    {
                        // back on the map within the same menu: the speed given back a moment ago is still the one to keep
                        // (and if the pause in between dropped it, the one remembered from then)
                        try
                        {
                            GTA.Math.Vector3 v = e.Velocity;
                            if (_again != null && _again.Handle == e.Handle && v.Length() < _againSpeed.Length() * 0.1f) v = _againSpeed;
                            _speedWas = v; _speedHeld = true;
                        }
                        catch (Exception ex) { Map3D.Log("hold speed: " + ex.Message); }
                    }
                    _again = null;
                    e.IsPositionFrozen = true; _frozen = e;
                }
                _wasInvincible = Function.Call<bool>(Hash.GET_PLAYER_INVINCIBLE, Game.Player);
                Function.Call(Hash.SET_PLAYER_INVINCIBLE, Game.Player, true);
                Held = true;
                Map3D.Log("hold: unpaused, time scale 0, clock paused, " + (_frozen != null ? (_frozen is Vehicle ? "vehicle" : "player") + " frozen" : "nothing frozen (already)"));
            }
            // every frame: other scripts (and GTA6Hud's own effects) may set the time scale
            Function.Call(Hash.SET_TIME_SCALE, 0f);
            return true;
        }

        /// <summary>From Release: everything back. repause: pause again when GTA6Hud's menu is still open (not when
        /// scripts unload: GTA6Hud may be gone and nothing would unpause).</summary>
        public static void Let(bool repause)
        {
            if (!Held) return;
            Held = false;
            try { Function.Call(Hash.SET_TIME_SCALE, 1f); } catch (Exception ex) { Map3D.Log("let time scale: " + ex.Message); }
            try { Function.Call(Hash.PAUSE_CLOCK, false); } catch (Exception) { }
            bool gave = false;
            try
            {
                if (_frozen != null && _frozen.Exists())
                {
                    _frozen.IsPositionFrozen = false;
                    if (_keepSpeed && _speedHeld && _speedWas.Length() > MovingMs)
                    {
                        _frozen.Velocity = _speedWas;
                        _again = _frozen; _againSpeed = _speedWas; _againAt = Environment.TickCount; _againRunFrom = -1;
                        gave = true;
                    }
                }
            }
            catch (Exception ex) { Map3D.Log("let unfreeze: " + ex.Message); }
            _frozen = null;
            _speedHeld = false;
            try { Function.Call(Hash.SET_PLAYER_INVINCIBLE, Game.Player, _wasInvincible); } catch (Exception) { }
            bool menu = repause && HudMenuOpen() && !Function.Call<bool>(Hash.IS_PAUSE_MENU_ACTIVE);
            if (menu) { try { Function.Call(Hash.SET_GAME_PAUSED, true); } catch (Exception) { } }
            Map3D.Log("let: time scale 1, clock on, unfrozen" + (gave ? ", its speed given back (" + _againSpeed.Length().ToString("0.0") + " m/s)" : "") + (menu ? ", paused again (menu still open)" : ""));
        }

        /// <summary>From the watchdog's tick, every frame: once GTA6Hud's menu has closed after a Let that gave a speed
        /// back, a vehicle that is standing all the same gets it once more (the pause in between may have dropped it).
        /// One look, then forgotten; nothing while the world is held, the menu is still open or the game is paused.</summary>
        public static void Again()
        {
            if (_again == null || Held) return;
            try
            {
                if (((Environment.TickCount - _againAt) & int.MaxValue) > AgainMaxMs) { _again = null; return; }
                if (HudMenuOpen() || Function.Call<bool>(Hash.IS_PAUSE_MENU_ACTIVE)) { _againRunFrom = -1; return; }
                // not while the game is still paused under the closing menu: the look waits until the game's own
                // clock has moved on a little with the menu closed
                int t = Game.GameTime;
                if (_againRunFrom < 0) { _againRunFrom = t; return; }
                if (t - _againRunFrom < AgainRunMs) return;
                Entity e = _again;
                _again = null;
                if (e == null || !e.Exists() || e.IsPositionFrozen) return;
                Ped p = Game.Player.Character;
                // only what the player is still in (or is): not a car they have left since
                bool mine = p != null && p.Exists() && (e.Handle == p.Handle || (p.IsInVehicle() && p.CurrentVehicle != null && p.CurrentVehicle.Handle == e.Handle));
                if (!mine) return;
                float now = e.Velocity.Length(), was = _againSpeed.Length();
                if (now < was * 0.1f)
                {
                    e.Velocity = _againSpeed;
                    Map3D.Log("menu closed: still standing (" + now.ToString("0.0") + " m/s), its speed given back once more (" + was.ToString("0.0") + " m/s)");
                }
            }
            catch (Exception ex) { _again = null; Map3D.Log("speed again: " + ex.Message); }
        }

        /// <summary>A new menu opening reads the ini again.</summary>
        public static void Reset() { _mode = 0; }

        static bool HudMenuOpen()
        {
            if (!_looked)
            {
                _looked = true;
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type t = null;
                    try { t = a.GetType("GTA6Hud.GTA6Hud", false); } catch (Exception) { }
                    if (t == null) continue;
                    _pauseOpen = t.GetField("ViPauseOpen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    break;
                }
            }
            try { return _pauseOpen != null && (bool)_pauseOpen.GetValue(null); } catch (Exception) { return false; }
        }

        internal static string IniValue(string path, string section, string key)
        {
            if (!File.Exists(path)) return null;
            bool inSec = false;
            foreach (string raw in File.ReadAllLines(path))
            {
                string l = raw.Trim();
                if (l.StartsWith("[")) { inSec = l.Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase); continue; }
                if (!inSec || l.StartsWith(";")) continue;
                int eq = l.IndexOf('=');
                if (eq > 0 && l.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return l.Substring(eq + 1).Split(';')[0].Trim();
            }
            return null;
        }
    }
}
