// ViMap3D: the 3D pause map (C7 part 2, B1). GTA6Hud (chain step for the 3D map) calls Map3D.Frame once a frame while
// its pause map is on screen, by reflection; this draws the miniature city with world-space polygons under a script
// camera and hands back the projection (a 3x4 matrix on world metres) so GTA6Hud puts its blips, waypoint and cursor on
// exactly the same spots. If anything here fails or isn't ready, Frame returns false and GTA6Hud draws its 2D map.
//
// Resources: the map data (ViMinimap's, ~2.5 MB gzip, ~6 MB in memory) is read when the map first opens and dropped
// when the menu closes (Release); textures are the pause map's own: vix_maphd / vix_maphdn (already loaded by then) and,
// from zoom 3, the middle level (vix_mm_ / vix_mmn_, 128-unit tiles) and from zoom 5.5 step 30's zoom cells (vix_mz_ /
// vix_mzn_), streamed here: at most 48 held, ~0.7 MB each, all handed back on Release.
// The camera is put back by Release, by the watchdog (no Frame for 250 ms) and when scripts stop.
//
// Never in live play: GTA6Hud passes its own pause state in io[9] (its _pmPaused, which moves with its SET_GAME_PAUSED;
// SHVDN's Game.IsPaused is IS_PAUSE_MENU_ACTIVE, the game's own menu, never true under GTA6Hud's). Anything but 1 there
// puts everything back and returns false. How the world is held still while 3D shows: Freeze.cs ([PauseMap] Map3DFreeze;
// with TimeScale the game is unpaused under the menu, time scale 0, and paused again when the 3D view stops).
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using GTA;
using GTA.Native;

namespace ViMap3D
{
    public static class Map3D
    {
        // io: in  [0] mx [1] my [2] zoom [3] heading [4] pitch [5] canvas width [6] alpha 0..1 [7] night 0..1 [8] budget
        //         [9] 1 while GTA6Hud has the game paused (its _pmPaused)  [10] 1 = rooms (interiors) off  [11] 1 = flip the
        //         winding (if the probe shows the game keeps the other side)  [12] rooms' minimum zoom (0 = Scene.MinZoom)
        //     out [20] 1 when drawn [21..32] projection rows (sx*w, sy*w, w) on world metres [33] triangles drawn
        //         [34] buildings drawn [35] ms spent [36] rooms shown
        public const int OutOk = 20, OutM = 21;

        static City _city;
        static bool _loadFailed;
        static Camera _cam;
        public static int LastFrame = -1;     // Environment.TickCount of the last drawn frame (-1: none); the game's frame
                                              // counter isn't trusted to move while paused
        static readonly List<int> _ids = new List<int>();
        static Submit _sub;
        static readonly List<Room> _rooms = new List<Room>();
        static int _playerPlace = -2;          // -2: not looked yet this opening; -1: not in one of ours
        static float _playerZ;
        public static string Status = "";

        public static bool Frame(float[] io)
        {
            var t0 = System.Diagnostics.Stopwatch.StartNew();
            io[OutOk] = 0;
            try
            {
                if (_loadFailed) return false;
                // never in live play: the script camera only while the game is really paused (else back to the 2D map)
                if (io[9] != 1f) { if (_cam != null || _city != null) Release(); return false; }
                CityNow();
                if (!GroundThere()) return false;
                if (_city == null && !Load()) return false;
                if (!Freeze.Hold()) return false;
                if (_sub == null) _sub = Submit.Make();
                _sub.Flip = io[11] == 1f;
                View v = View.Make(io[0], io[1], io[2], io[3], io[4], io[5]);
                if (!CameraTo(ref v)) return false;
                LastFrame = Environment.TickCount & int.MaxValue;
                float n = Math.Max(0f, Math.Min(1f, io[7]));
                int alpha = (int)(255 * Math.Max(0f, Math.Min(1f, io[6])));
                int budget = io[8] > 0 ? (int)io[8] : 6000;
                _sub.Sweep();
                int tris = Scene.Ground(_sub, ref v, n, alpha);
                if (io[10] != 1f)
                {
                    if (_playerPlace == -2) PlayerRoom();
                    Scene.UpdateRooms(_rooms, ref v, _playerPlace, _playerZ, io[12] > 0 ? io[12] : Scene.MinZoom, Scene.RoomShare(budget, v.Zoom));
                    tris += Scene.Rooms(_sub, _rooms, alpha);
                }
                else _rooms.Clear();
                tris += Scene.Sections(_sub, _city, _rooms, n, alpha);
                Lod.Pick(_city, ref v, Math.Max(0, budget - tris), _ids);
                tris += Scene.Buildings(_sub, _city, _ids, _rooms, n, alpha, v.Zoom);
                v.Matrix(io, OutM);
                io[OutOk] = 1;
                io[33] = tris; io[34] = _ids.Count; io[35] = (float)t0.Elapsed.TotalMilliseconds; io[36] = _rooms.Count;
                return true;
            }
            catch (Exception ex)
            {
                Log("frame: " + ex.GetType().Name + ": " + ex.Message);
                _loadFailed = true;    // don't keep failing every frame; the 2D map takes over until scripts reload
                Release();
                return false;
            }
        }

        /// <summary>For GTA6Hud's zoom limit (by reflection): Scene.MaxZoomAt; 0 if the data isn't there (keep your own).</summary>
        public static float MaxZoomAt(float mx, float my)
        {
            try { return Interiors.Index() ? Scene.MaxZoomAt(mx, my) : 0f; } catch (Exception) { return 0f; }
        }

        // Beta 14: no ground picture loaded (neither the sharp one nor the pause menu's own) for a second and a half: the 2D
        // map shows instead of grey buildings on nothing, and 3D is tried again after 5 s.
        static int _noGroundSince, _flatUntil;
        static bool _saidFlat;
        static bool GroundThere()
        {
            int now = Environment.TickCount & int.MaxValue;
            if (_flatUntil != 0 && now < _flatUntil && _flatUntil - now <= 5000) return false;
            _flatUntil = 0;
            if (Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, Scene.Px + "maphd") || Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vipause"))
            {
                _noGroundSince = 0;
                return true;
            }
            Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, Scene.Px + "maphd", false);
            Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, "vipause", false);
            if (_noGroundSince == 0 || now < _noGroundSince || now - _noGroundSince > 30000) _noGroundSince = Math.Max(1, now);
            if (now - _noGroundSince < 1500) return true;
            _noGroundSince = 0;
            _flatUntil = now + 5000;
            if (!_saidFlat) { _saidFlat = true; Log("no ground picture loaded (maphd, vipause): the 2D map shows meanwhile"); }
            Release();
            return false;
        }

        // [PauseMap] CityStyle, read once like GTA6Hud does. The new look while its tiles are loaded or on their way; not
        // there after 8 s of an open map: the old look meanwhile. GTA6Hud's 2D map goes by the same rule (V15CityNow).
        static bool _styleRead, _styleOn, _saidStyle;
        static int _citySince, _cityLast, _cityAsk;
        static void CityNow()
        {
            if (!_styleRead)
            {
                _styleRead = true;
                _styleOn = true;
                try
                {
                    string v = Freeze.IniValue(Path.Combine(Interiors.Dir(), "GTA6Hud.ini"), "PauseMap", "CityStyle");
                    _styleOn = v == null || !v.Trim().Equals("False", StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception) { }
            }
            if (!_styleOn) { Scene.CityStyle = false; return; }
            int now = Environment.TickCount & int.MaxValue;
            if (Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vic_maphd")) { _citySince = 0; _cityLast = now; Scene.CityStyle = true; return; }
            if (_citySince == 0 || now - _cityLast > 1000 || now < _cityLast) { _citySince = Math.Max(1, now); _cityAsk = 0; }
            _cityLast = now;
            if (_cityAsk == 0 || now - _cityAsk > 1000 || now < _cityAsk)
            {
                _cityAsk = Math.Max(1, now);
                Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, "vic_maphd", false);
            }
            Scene.CityStyle = now - _citySince <= 8000;
            if (!Scene.CityStyle && !_saidStyle) { _saidStyle = true; Log("the city look's tiles (vic_maphd) didn't load in 8 s: the old look until they do"); }
        }

        // Every exit (menu closed, unpaused, error, watchdog, scripts unloading): game camera back, ours destroyed, the
        // streaming focus back on the player (CLEAR_FOCUS last: the default focus is the player and follows a switch).
        public static void Release() { ReleaseAll(true); }

        /// <summary>repause false only when scripts unload (Freeze.Let).</summary>
        public static void ReleaseAll(bool repause)
        {
            if (_cam != null)
            {
                try { Function.Call(Hash.RENDER_SCRIPT_CAMS, false, false, 0, true, false, 0); } catch (Exception ex) { Log("release cams: " + ex.Message); }
                try { _cam.Delete(); } catch (Exception ex) { Log("release camera: " + ex.Message); }
                _cam = null;
                try { Function.Call(Hash.SET_FOCUS_ENTITY, Game.Player.Character); } catch (Exception) { }
                try { Function.Call(Hash.CLEAR_FOCUS); } catch (Exception ex) { Log("release focus: " + ex.Message); }
            }
            _city = null;          // the data goes with the menu (read again on the next opening, ~70 ms)
            _rooms.Clear(); Scene.Failed.Clear();   // and the rooms
            if (_sub != null) _sub.DropAll();        // and the zoom cells' dictionaries
            _playerPlace = -2;
            LastFrame = -1;
            Freeze.Let(repause);     // after the camera: the world is unfrozen with the game camera back
            Freeze.Reset();
        }

        // ---------------------------------------------------------------- data
        static bool Load()
        {
            try
            {
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Stream s = null;
                    try { s = a.GetManifestResourceStream("GrandTheftAutoVI.Resources.MiniMap.Data"); } catch (Exception) { }
                    if (s == null) continue;
                    using (s) _city = City.Parse(City.Unzip(s));
                    Status = "city: " + _city.Count + " buildings, " + _city.Triangles + " triangles";
                    Log(Status);
                    return true;
                }
                Log("no map data: ViMinimap.dll isn't loaded; the 2D map stays");
            }
            catch (Exception ex) { Log("load: " + ex.Message); }
            _loadFailed = true;
            return false;
        }

        // the player's interior, once an opening (the game is paused: the player doesn't move)
        static void PlayerRoom()
        {
            _playerPlace = -1;
            try
            {
                Ped p = Game.Player.Character;
                int id = Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, p);
                if (id == 0) return;
                OutputArgument at = new OutputArgument(), hash = new OutputArgument();
                Function.Call(Hash.GET_INTERIOR_LOCATION_AND_NAMEHASH, id, at, hash);
                GTA.Math.Vector3 ip = at.GetResult<GTA.Math.Vector3>();
                _playerPlace = Interiors.Nearest(ip.X, ip.Y, ip.Z, unchecked((uint)hash.GetResult<int>()), 3f);
                _playerZ = p.Position.Z;
            }
            catch (Exception ex) { Log("player room: " + ex.Message); }
        }

        // ---------------------------------------------------------------- camera
        static bool CameraTo(ref View v)
        {
            if (_cam == null)
            {
                _cam = World.CreateCamera(new GTA.Math.Vector3(v.Pos.X, v.Pos.Y, v.Pos.Z), GTA.Math.Vector3.Zero, View.Fov);
                if (_cam == null || !_cam.Exists()) { _cam = null; Log("camera: couldn't be made"); return false; }
                _cam.IsActive = true;
                Function.Call(Hash.RENDER_SCRIPT_CAMS, true, false, 0, true, false, 0);
            }
            // the camera floats over the miniature (out at sea): the streaming focus must stay on the player every frame,
            // or the world round the player unloads (LOD models, no collision)
            Function.Call(Hash.SET_FOCUS_ENTITY, Game.Player.Character);
            _cam.Position = new GTA.Math.Vector3(v.Pos.X, v.Pos.Y, v.Pos.Z);
            V3 r = v.Rot();
            Function.Call(Hash.SET_CAM_ROT, _cam.Handle, r.X, r.Y, r.Z, 2);
            _cam.FieldOfView = View.Fov;
            return true;
        }

        public static void Log(string s)
        {
            try { File.AppendAllText(Path.Combine(Interiors.Dir(), "ViMap3D.log"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + Environment.NewLine); }
            catch (Exception) { }
        }
    }

    /// <summary>The only part that knows how polygons reach the game (swap it if the probe says so). Scene sends front
    /// faces counter-clockwise seen from outside; Flip reverses them all.</summary>
    public class Submit : ISink
    {
        public bool Flip;
        public static Submit Make() { return new Submit(); }

        // the middle tiles' and zoom cells' dictionaries (step 30's rules): wanted this frame, nearest first, at most Cap
        // held; let go after a second unwanted and when the map closes; one that doesn't load in 8 s isn't asked again this
        // opening, and if none of its family (vix_mm_, vix_mzn_, ...: the name up to the numbers) has loaded by then (a
        // pack without that level) none of that family is
        public const int Cap = 48;
        readonly List<string> _name = new List<string>(), _want = new List<string>(), _bad = new List<string>();
        readonly List<int> _seen = new List<int>(), _first = new List<int>();
        readonly List<float> _dist = new List<float>();
        readonly HashSet<string> _loaded = new HashSet<string>(), _none = new HashSet<string>();

        static string Family(string dict)
        {
            int i = dict.IndexOfAny("0123456789".ToCharArray());
            return i < 0 ? dict : dict.Substring(0, i);
        }

        public virtual bool Want(string dict, float d)
        {
            if (_bad.Contains(dict) || _none.Contains(Family(dict))) return false;
            _want.Add(dict); _dist.Add(d);
            return _name.IndexOf(dict) >= 0 && Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, dict);
        }

        public void Sweep()
        {
            int now = Environment.TickCount;
            int m = _want.Count;
            for (int a = 1; a < m; a++)
            {
                float dk = _dist[a]; string nk = _want[a]; int b = a - 1;
                while (b >= 0 && _dist[b] > dk) { _dist[b + 1] = _dist[b]; _want[b + 1] = _want[b]; b--; }
                _dist[b + 1] = dk; _want[b + 1] = nk;
            }
            for (int a = 0; a < m && a < Cap; a++)
            {
                int k = _name.IndexOf(_want[a]);
                if (k >= 0) { _seen[k] = now; continue; }
                if (_name.Count >= Cap) continue;
                Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, _want[a], false);
                _name.Add(_want[a]); _seen.Add(now); _first.Add(now);
            }
            _want.Clear(); _dist.Clear();
            for (int k = _name.Count - 1; k >= 0; k--)
            {
                if (now - _seen[k] > 1000) { Drop(k); continue; }
                if (_first[k] == 0) continue;
                if (Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, _name[k])) { _first[k] = 0; _loaded.Add(Family(_name[k])); }
                else if (now - _first[k] > 8000)
                {
                    string fam = Family(_name[k]);
                    // the whole-city picture is never given up on: without it there is no ground
                    if (fam.StartsWith("vix_maphd", StringComparison.Ordinal) || fam.StartsWith("vic_maphd", StringComparison.Ordinal))
                    {
                        Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, _name[k], false);
                        _first[k] = now;
                        continue;
                    }
                    bool none = !_loaded.Contains(fam);
                    Map3D.Log("map texture didn't load in 8 s: " + _name[k] + (none ? " (none of " + fam + " loaded: not in the installed pack?)" : ""));
                    if (none) _none.Add(fam);
                    _bad.Add(_name[k]); Drop(k);
                }
                else if ((now - _first[k]) % 1000 < 20) Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, _name[k], false);
            }
        }

        void Drop(int k)
        {
            try { Function.Call(Hash.SET_STREAMED_TEXTURE_DICT_AS_NO_LONGER_NEEDED, _name[k]); } catch (Exception) { }
            _name.RemoveAt(k); _seen.RemoveAt(k); _first.RemoveAt(k);
        }

        public void DropAll()
        {
            for (int k = _name.Count - 1; k >= 0; k--) Drop(k);
            _bad.Clear(); _none.Clear(); _loaded.Clear(); _want.Clear(); _dist.Clear();
        }

        public virtual void Poly(V3 a, V3 b, V3 c, int r, int g, int bl, int al)
        {
            if (Flip) { V3 t = b; b = c; c = t; }
            Function.Call(Hash.DRAW_POLY, a.X, a.Y, a.Z, b.X, b.Y, b.Z, c.X, c.Y, c.Z, r, g, bl, al);
        }

        public virtual void Tex(V3 a, V3 b, V3 c, string txd, string tex, float ua, float va, float ub, float vb, float uc, float vc, int al)
        {
            if (Flip) { V3 t = b; b = c; c = t; float f = ub; ub = uc; uc = f; f = vb; vb = vc; vc = f; }
            Function.Call((Hash)0x29280002282F1928UL, a.X, a.Y, a.Z, b.X, b.Y, b.Z, c.X, c.Y, c.Z, 255, 255, 255, al,
                txd, tex, ua, va, 1f, ub, vb, 1f, uc, vc, 1f);
        }
    }

    /// <summary>The watchdog: no Frame for 250 ms (the map closed, another page, GTA6Hud failed) puts the camera back.
    /// Wall clock, not frames. GTA6Hud also calls Release itself when it leaves the map page.</summary>
    public class Map3DScript : Script
    {
        public Map3DScript()
        {
            Interval = 0;
            Tick += delegate
            {
                int last = Map3D.LastFrame;
                if (last >= 0 && (((Environment.TickCount & int.MaxValue) - last) & int.MaxValue) > 250) Map3D.Release();
                Freeze.Again();   // beta 11: the vehicle's speed, once more if the menu's closing lost it (does nothing otherwise)
            };
            Aborted += delegate { Map3D.ReleaseAll(false); };
        }
    }
}
