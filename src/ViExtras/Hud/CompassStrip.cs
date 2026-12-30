using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using GTA;
using GTA.Math;
using GTA.Native;

namespace ViExtras
{

    public sealed class CompassStrip : Script
    {
        internal static bool On;

        private const float Reach = 268.9f;        // x of a bearing 120 degrees off the heading (338 frame px)
        private const float SineK = 0.75f;         // x = Reach * sin(SineK * a)
        private const float HalfLength = 290.3f;   // the line runs 290 px either side of the middle (365 frame px)
        private const float EdgeDeg = 120f;        // the sine's peak
        private const float GoneDeg = 150f;        // past EdgeDeg things slide to the line's end, gone by here
        private const float ShrinkDeg = 90f;       // icons and letters shrink and dim from here
        private const float ShrinkPerDeg = 0.0085f;
        // GTA VI's compass (general.hud.Compass): thin core 5 in an 11 outline, thick core 18 in a 24 outline (4K);
        // the escape gap lerps 41 -> 572.5 wide and its soft edges 34 -> 10 with how far you've got (4K)
        private const float ThinCore = 2.5f, ThinOutline = 5.5f, ThickCore = 9f, ThickOutline = 12f;
        private const float GapMin = 20.5f, GapMax = 286.25f, GapEdgeFrom = 17f, GapEdgeTo = 5f;
        private const float IdleAlpha = 0.3f;
        private const float DiscD = 19.4f;
        private const float RowGap = 26.5f;        // the line to the letters' baseline and the icons' centres
        private const float LetterSize = 15.6f;    // kit font size: capitals 11 px
        private const float IconSize = 25.4f;
        private const float DestRing = 43.4f;      // the broken ring: icon + 18, as GTA6Hud's map rings its pick
        private const float DistanceGap = 36.5f;   // the icons' centres to the distance's baseline
        private const float DistanceSize = 15.2f;
        private const float GlowLength = 100f;     // the red's edge glow, into the red

        private static readonly Color Grey = Color.FromArgb(255, 150, 150, 155);      // COLOR_GRAY_MID (its value isn't in the files)
        private static readonly Color ThinEdge = Color.FromArgb(150, 0, 0, 0);
        private static readonly Color BlueEdge = Color.FromArgb(235, 16, 36, 82);
        private static readonly Color Blue = Color.FromArgb(255, 21, 86, 200);    // ViMinimap's "told" blue
        private static readonly Color BarBlack = Color.FromArgb(235, 13, 13, 13);
        private static readonly Color Red = Color.FromArgb(255, 175, 5, 36);
        private static readonly Color HeatRed = Color.FromArgb(255, 114, 0, 5);

        private static readonly Color FlashBlue = Color.FromArgb(255, 62, 82, 198);
        private const int FlashMs = 1740;
        // the escape's sweeping highlight: every 2 s, 0.95 s long, about 175 px in from each end, about 60 px wide
        private const int SweepMs = 2000;
        private const float SweepRunMs = 950f, SweepTravel = 175f, SweepWidth = 60f;
        private static readonly Color LetterColour = Color.FromArgb(235, 208, 208, 213);
        private static readonly Color LabelColour = Color.FromArgb(255, 228, 228, 232);

        private static readonly string[] Cardinals = { "N", "E", "S", "W" };

        private enum Mode { Plain, Told, Seen, Search, Heat }

        // ---- settings ([CompassStrip]) ----
        private readonly float _lineY;
        private readonly bool _icons, _distance;
        private readonly float _iconRange;
        private readonly int _maxIcons;
        private readonly float _fallbackRadius;

        private bool _broken, _loaded;
        private float _shown;   // fades in over a quarter second

        public CompassStrip()
        {
            Paths.Init(this);
            On = Config.Get("CompassStrip", "Enabled", true);
            _lineY = Config.Get("CompassStrip", "Y", 30.8f);
            _icons = Config.Get("CompassStrip", "Icons", true);
            _iconRange = Math.Max(0f, Config.Get("CompassStrip", "IconRange", 500f));
            _maxIcons = Math.Max(0, Math.Min(MaxScan, Config.Get("CompassStrip", "MaxIcons", 24)));
            _distance = Config.Get("CompassStrip", "Distance", true);
            _fallbackRadius = Math.Max(10f, Config.Get("CompassStrip", "SearchRadius", 180f));
            Tick += OnTick;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!On || _broken || !GameReady.Now) { _shown = 0f; return; }
            try
            {
                if (Hidden()) { _shown = 0f; return; }
                if (!_loaded && !Load()) return;
                long now = RealTime.Ms;
                _shown = Math.Min(1f, _shown + Math.Max(0f, Game.LastFrameTime) * 5f);   // HUD_FADE_IN_DURATION 0.2 s (1c2a4000.psin)
                Ped me = Game.Player.Character;
                Vector3 pos = me.Position;
                Scan(me, pos, now);   // the icons, and a mission's GPS blip for the destination
                Destination(pos, now);
                Draw(pos, now);
            }
            catch (Exception ex)
            {
                Log.Write("CompassStrip", ex.ToString());
                _broken = true;
            }
        }

        // ================================================================== when it shows

        /// <summary>Whenever the HUD is off the screen, the strip is too: ScreenCover, and the strip's own rules.</summary>
        private bool Hidden()
        {
            if (ScreenCover.Covered || HudBridge.Gta6HudUiOpen) return true;

            if (HudBridge.MinimapHeldHidden || RadioWheel.IsOpen) return true;
            // GTA6Hud isn't running: there's no HUD for the strip to be part of
            if (HudBridge.Gta6Hud() == null) return true;
            Ped me = Game.Player.Character;
            if (me == null || !me.Exists() || me.IsDead) return true;
            if (!Function.Call<bool>(Hash.IS_SCREEN_FADED_IN) || Function.Call<bool>(Hash.IS_CUTSCENE_ACTIVE)) return true;
            return false;
        }

        // ================================================================== the HUD's art and font

        private struct Cell
        {
            public string Tex;
            public float U0, V0, U1, V1;
        }

        private struct Glyph
        {
            public float X, Y, W, H, Ox, Oy, Adv;
        }

        private readonly Dictionary<string, Cell> _cells = new Dictionary<string, Cell>(StringComparer.Ordinal);
        private Cell[] _blipCells;          // by sprite
        private int[] _sprites;             // sprites with a picture, scanned in turn
        private readonly Dictionary<int, Glyph> _glyphs = new Dictionary<int, Glyph>();
        private readonly Dictionary<char, float> _cap = new Dictionary<char, float>();
        private float _fontW = 1024f, _fontH = 1088f;

        // GTA6Hud's pause atlas (its blips, B:sprite, and markers, I:name, all in vipause) and its kit font's layout.
        private bool Load()
        {
            _loaded = true;
            string atlas = Path.Combine(Paths.Scripts, "Hud", "PauseMenu", "atlas.txt");
            string font = Path.Combine(Paths.Scripts, "Hud", "Layout", "font_hud.txt");
            if (!File.Exists(atlas) || !File.Exists(font))
            {
                Log.Write("CompassStrip", "GTA6Hud's atlas or font layout is missing (" + atlas + ", " + font + "): the strip stays off");
                _broken = true;
                return false;
            }
            var sprites = new List<int>();
            _blipCells = new Cell[1024];
            foreach (string line in File.ReadAllLines(atlas))
            {
                if (line.Length < 3 || line[0] == '#') continue;
                string[] p = line.Split('\t');
                if (p.Length < 6) continue;
                bool blip = p[0].StartsWith("B:", StringComparison.Ordinal);
                if (!blip && !p[0].StartsWith("I:", StringComparison.Ordinal)) continue;
                var c = new Cell { Tex = p[1], U0 = F(p[2]), V0 = F(p[3]), U1 = F(p[4]), V1 = F(p[5]) };
                if (!blip) { _cells[p[0]] = c; continue; }
                // 8 is the waypoint (the strip's destination) and 6 the player, as GTA6Hud's map leaves them out
                if (int.TryParse(p[0].Substring(2), NumberStyles.Integer, CultureInfo.InvariantCulture, out int sprite)
                    && sprite > 0 && sprite < _blipCells.Length && sprite != 8 && sprite != 6)
                {
                    _blipCells[sprite] = c;
                    sprites.Add(sprite);
                }
            }
            // 1, the plain blip most missions' destinations are (no picture of its own): scanned for its GPS route only
            sprites.Insert(0, 1);
            _sprites = sprites.ToArray();
            foreach (string line in File.ReadAllLines(font))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                string[] p = line.Split('\t');
                if (p[0] == "@size" && p.Length >= 3) { _fontW = F(p[1]); _fontH = F(p[2]); continue; }
                if (p[0].Length == 2 && p[0][0] == '@') { _cap[p[0][1]] = F(p[1]); continue; }
                if (p.Length < 9 || p[0].Length != 1) continue;
                if (!int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int ch)) continue;
                _glyphs[p[0][0] * 65536 + ch] = new Glyph { X = F(p[2]), Y = F(p[3]), W = F(p[4]), H = F(p[5]), Ox = F(p[6]), Oy = F(p[7]), Adv = F(p[8]) };
            }
            Log.Write("CompassStrip", _sprites.Length + " map icons, " + _cells.Count + " markers and " + _glyphs.Count + " letters from GTA6Hud's vipause");
            return true;
        }

        private static float F(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        private static void Pic(Cell c, float cx, float cy, float size, Color col)
        {
            float h = size * 0.5f;
            Canvas.GamePart("vipause", c.Tex, cx - h, cy - h, size, size, c.U0, c.V0, c.U1, c.V1, col);
        }

        private void Marker(string key, float cx, float cy, float size, Color col)
        {
            if (_cells.TryGetValue(key, out Cell c)) Pic(c, cx, cy, size, col);
        }

        // The dark marker (navigation_dark): vix_compass once the pack has it, else the loose file on Legacy.
        private long _darkAskedAt = -1;
        private bool _darkLogged, _darkGaveUp;
        private string _darkLoose;

        private void DarkDisc(float cx, float cy, float size, Color col)
        {
            Art.Entry e = _darkGaveUp ? null : Art.Get("compass_nav_dark");
            if (e != null)
            {
                if (_darkAskedAt < 0) _darkAskedAt = RealTime.Ms;
                if (Canvas.GameDictReady(e.Txd))
                {
                    Canvas.GamePart(e.Txd, e.Tex, cx - size * 0.5f, cy - size * 0.5f, size, size, 0f, 0f, 1f, 1f, col);
                    return;
                }
                if (RealTime.Ms - _darkAskedAt < 3000) return;   // still streaming in
                _darkGaveUp = true;                               // not in the pack: asked no more this session
            }
            if (!Canvas.Enhanced)
            {
                if (_darkLoose == null) _darkLoose = Path.Combine(Paths.Scripts, "Hud", "Minimap", "navigation_dark.png");
                if (File.Exists(_darkLoose)) Canvas.Image(_darkLoose, cx, cy, size, size, col, true);
            }
            if (!_darkLogged)
            {
                _darkLogged = true;
                Log.Write("CompassStrip", "vix_compass isn't in the vihudfonts pack yet: the dark marker is "
                    + (Canvas.Enhanced ? "left out on Enhanced" : "drawn from Hud\\Minimap\\navigation_dark.png"));
            }
        }

        private float Measure(string s, char font, float size)
        {
            float w = 0f;
            foreach (char ch in s)
                if (_glyphs.TryGetValue(font * 65536 + ch, out Glyph g)) w += g.Adv;
            return w * size / 64f;
        }

        private float CapHeight(char font, float size) => (_cap.TryGetValue(font, out float cap) ? cap : 45f) * size / 64f;

        // GTA6Hud's KitTextAt: its outline is the text eight times over in black, `outline` px round it.
        private void Text(string s, char font, float size, float pen, float baseline, Color c, float outline, int outlineAlpha)
        {
            if (c.A < 4) return;
            if (outline > 0f)
            {
                Color o = Color.FromArgb(c.A * outlineAlpha / 255, 0, 0, 0);
                for (int i = 0; i < 8; i++)
                {
                    double t = i * Math.PI / 4.0;
                    Glyphs(s, font, size, pen + (float)Math.Cos(t) * outline, baseline + (float)Math.Sin(t) * outline, o);
                }
            }
            Glyphs(s, font, size, pen, baseline, c);
        }

        private void Glyphs(string s, char font, float size, float pen, float baseline, Color c)
        {
            float k = size / 64f;
            foreach (char ch in s)
            {
                if (!_glyphs.TryGetValue(font * 65536 + ch, out Glyph g)) continue;
                if (ch != ' ' && g.W > 0f && g.H > 0f)
                    Canvas.GamePart("vipause", "hud_font", pen + g.Ox * k, baseline + g.Oy * k, g.W * k, g.H * k,
                        g.X / _fontW, g.Y / _fontH, (g.X + g.W) / _fontW, (g.Y + g.H) / _fontH, c);
                pen += g.Adv * k;
            }
        }

        // ================================================================== the map's icons

        private struct Item
        {
            public float X, Y;
            public int Sprite;
        }

        private const int MaxScan = 192;
        private const int SpritesPerFrame = 48;
        private Item[] _scan = new Item[MaxScan], _list = new Item[MaxScan];
        private float[] _scanD2 = new float[MaxScan], _listD2 = new float[MaxScan];
        private int _scanCount, _listCount, _scanAt;
        private long _nextPass;
        private bool _routeSeen;
        private Vector3 _routeAt;

        /// <summary>
        /// The blips the minimap shows (ViMinimap's rule: on the radar, not see-through, not you, your car or the
        /// police; a short-range one within IconRange), a few sprites a frame, a full pass a second.
        /// </summary>
        private void Scan(Ped me, Vector3 pos, long now)
        {
            if (_scanAt == 0)
            {
                if (now < _nextPass) return;
                _scanCount = 0;
                _routeSeen = false;
            }
            int player = me.Handle;
            Vehicle veh = me.CurrentVehicle;
            int car = veh != null ? veh.Handle : 0;
            int end = Math.Min(_sprites.Length, _scanAt + SpritesPerFrame);
            for (; _scanAt < end; _scanAt++) ScanSprite(_sprites[_scanAt], pos, player, car);
            if (_scanAt < _sprites.Length) return;

            // a pass done: the nearest MaxIcons, swapped in whole
            Array.Sort(_scanD2, _scan, 0, _scanCount);
            Item[] t = _list; _list = _scan; _scan = t;
            float[] d = _listD2; _listD2 = _scanD2; _scanD2 = d;
            _listCount = Math.Min(_scanCount, _maxIcons);
            _routeBlip = _routeSeen;
            _routeBlipAt = _routeAt;
            _scanAt = 0;
            _nextPass = now + 1000;
        }

        private void ScanSprite(int sprite, Vector3 pos, int player, int car)
        {
            bool routeOnly = _blipCells[sprite].Tex == null;
            int b = Function.Call<int>(Hash.GET_FIRST_BLIP_INFO_ID, sprite);
            for (int guard = 0; guard < 64 && b != 0; guard++, b = Function.Call<int>(Hash.GET_NEXT_BLIP_INFO_ID, sprite))
            {
                if (!Function.Call<bool>(Hash.DOES_BLIP_EXIST, b)) break;
                // the blip with the GPS route is the destination, drawn as such, however far
                if (Function.Call<bool>(Hash.DOES_BLIP_HAVE_GPS_ROUTE, b))
                {
                    if (!_routeSeen) { _routeSeen = true; _routeAt = Function.Call<Vector3>(Hash.GET_BLIP_INFO_ID_COORD, b); }
                    continue;
                }
                if (routeOnly) continue;
                if (!OnRadar(Function.Call<int>(Hash.GET_BLIP_INFO_ID_DISPLAY, b))) continue;
                if (Function.Call<int>(Hash.GET_BLIP_ALPHA, b) <= 0) continue;
                int type = Function.Call<int>(Hash.GET_BLIP_INFO_ID_TYPE, b);
                if (type == 1 || type == 2 || type == 3)
                {
                    int ent = Function.Call<int>(Hash.GET_BLIP_INFO_ID_ENTITY_INDEX, b);
                    if (ent != 0 && (ent == player || ent == car || Police(ent))) continue;
                }
                Vector3 p = Function.Call<Vector3>(Hash.GET_BLIP_INFO_ID_COORD, b);
                if (Math.Abs(p.X) < 0.001f && Math.Abs(p.Y) < 0.001f) continue;
                float dx = p.X - pos.X, dy = p.Y - pos.Y, d2 = dx * dx + dy * dy;
                if (Function.Call<bool>(Hash.IS_BLIP_SHORT_RANGE, b) && d2 > _iconRange * _iconRange) continue;
                if (_scanCount >= MaxScan) return;
                _scan[_scanCount] = new Item { X = p.X, Y = p.Y, Sprite = sprite };
                _scanD2[_scanCount++] = d2;
            }
        }

        private static bool OnRadar(int display) =>
            display == 2 || display == 4 || display == 5 || display == 6 || display == 8 || display == 9 || display == 10;

        private static bool Police(int ent)
        {
            if (!Function.Call<bool>(Hash.DOES_ENTITY_EXIST, ent)) return false;
            if (Function.Call<bool>(Hash.IS_ENTITY_A_PED, ent))
            {
                int t = Function.Call<int>(Hash.GET_PED_TYPE, ent);
                return t == 6 || t == 27 || t == 29;   // cop, SWAT, army
            }
            return Function.Call<bool>(Hash.IS_ENTITY_A_VEHICLE, ent) && Function.Call<int>(Hash.GET_VEHICLE_CLASS, ent) == 18;
        }

        // ================================================================== the destination

        private int _destKind;               // 0 none, 1 the waypoint, 2 a mission's GPS route
        private Vector3 _dest;
        private bool _routeBlip;
        private Vector3 _routeBlipAt;
        private long _distAt;
        private float _distMetres;
        private string _distText;
        private int _distKey = int.MinValue;

        private void Destination(Vector3 pos, long now)
        {
            if (Function.Call<bool>(Hash.IS_WAYPOINT_ACTIVE))
            {
                int b = Function.Call<int>(Hash.GET_FIRST_BLIP_INFO_ID, 8);
                if (b != 0 && Function.Call<bool>(Hash.DOES_BLIP_EXIST, b))
                {
                    _destKind = 1;
                    _dest = Function.Call<Vector3>(Hash.GET_BLIP_INFO_ID_COORD, b);
                }
                else _destKind = 0;
            }
            else if (_routeBlip)
            {
                _destKind = 2;
                _dest = _routeBlipAt;
            }
            else _destKind = 0;
            if (_destKind == 0 || !_distance || now < _distAt) return;
            _distAt = now + 250;
            // the minimap's own figure (ViMinimap measures along GTA's route), so the strip and the minimap's corner agree
            float minimap = MinimapRemaining();
            if (minimap >= 0f) { _distMetres = minimap; return; }
            // without it, as ViMinimap does: GTA's route length, never less than the straight line to a waypoint
            float straight = new Vector2(_dest.X - pos.X, _dest.Y - pos.Y).Length();
            int route = Function.Call<bool>(Hash.GET_GPS_BLIP_ROUTE_FOUND) ? Function.Call<int>(Hash.GET_GPS_BLIP_ROUTE_LENGTH) : 0;
            _distMetres = route > 1 ? (_destKind == 1 ? Math.Max(route, straight) : route) : straight;
        }

        private static object _miniMap;
        private static FieldInfo _miniRemaining;
        private static long _miniLookAt;

        // ViMinimap's MiniMap script and its _remaining (metres to the waypoint or mission end along the route; -1
        // with none), found among SHVDN's running scripts the way HudBridge finds GTA6Hud.
        private static float MinimapRemaining()
        {
            if (_miniMap == null && RealTime.Ms >= _miniLookAt)
            {
                _miniLookAt = RealTime.Ms + 5000;
                try
                {
                    foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        Type domain = asm.GetType("SHVDN.ScriptDomain", false);
                        if (domain == null) continue;
                        object current = domain.GetProperty("CurrentDomain", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                        if (!(domain.GetProperty("RunningScripts")?.GetValue(current) is System.Collections.IEnumerable scripts)) continue;
                        foreach (object s in scripts)
                        {
                            object inst = s?.GetType().GetProperty("ScriptInstance")?.GetValue(s);
                            if (inst == null || inst.GetType().Name != "MiniMap") continue;
                            FieldInfo f = inst.GetType().GetField("_remaining", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                            if (f == null || f.FieldType != typeof(float)) continue;
                            _miniRemaining = f;
                            _miniMap = inst;
                        }
                    }
                }
                catch { }
            }
            if (_miniMap == null) return -1f;
            try { return (float)_miniRemaining.GetValue(_miniMap); }
            catch { return -1f; }
        }

        // "1.28 mi" (GTA VI keeps two places down to 0.14 mi), or "450 m" / "2.06 km" with the game set to metric.
        private string DistanceText()
        {
            bool metric = Function.Call<bool>(Hash.SHOULD_USE_METRIC_MEASUREMENTS);
            int key;
            if (metric) key = _distMetres < 1000f ? (int)(_distMetres / 10f) : 100000 + (int)(_distMetres / 10f);
            else
            {
                double mi = _distMetres / 1609.344;
                key = 200000 + (mi < 10.0 ? (int)Math.Round(mi * 100.0) : mi < 100.0 ? 10000 + (int)Math.Round(mi * 10.0) : 20000 + (int)Math.Round(mi));
            }
            if (key == _distKey && _distText != null) return _distText;
            _distKey = key;
            CultureInfo inv = CultureInfo.InvariantCulture;
            if (metric)
                _distText = _distMetres < 1000f ? ((int)(_distMetres / 10f) * 10).ToString(inv) + " m" : (_distMetres / 1000f).ToString("0.00", inv) + " km";
            else
            {
                double mi = _distMetres / 1609.344;
                _distText = (mi < 10.0 ? mi.ToString("0.00", inv) : mi < 100.0 ? mi.ToString("0.0", inv) : mi.ToString("0", inv)) + " mi";
            }
            return _distText;
        }

        // ================================================================== the police

        private Mode _mode;
        private bool _inside, _haveEscape;
        private float _escapeBearing;   // compass bearing of the way out: from the search's centre through you
        private float _escapeT;         // how far you've got: 0 at the search's centre, 1 at its edge, more beyond

        private Mode Now(Vector3 pos, out bool chasing)
        {
            int wanted = Game.Player.WantedLevel;
            string state = WantedStars.State;
            // WantedStars off: the game's own chase
            if (state == null && wanted > 0) state = Evading() ? "searching" : "contact";
            Bridge(out bool bridged, out bool active, out bool bridgeChasing, out float bx, out float by, out float br);
            // the minimap's ping (DrawWantedPing): wanted, and the search is still on you
            chasing = wanted > 0 && (bridged ? active && bridgeChasing : state == "contact" || state == "hollow");
            switch (state)
            {
                case "hollow": _haveEscape = false; return Mode.Told;
                case "heat": _haveEscape = false; return Mode.Heat;
                case "contact":
                case "searching":
                case "red":
                    float r = br;
                    Vector2 c = new Vector2(bx, by);
                    if (!bridged || !active || r <= 0f)
                    {
                        Vector3 w = Function.Call<Vector3>(Hash.GET_PLAYER_WANTED_CENTRE_POSITION, Game.Player);
                        c = new Vector2(w.X, w.Y);
                        r = _fallbackRadius;
                    }
                    Escape(pos, c, r);
                    return state == "contact" ? Mode.Seen : Mode.Search;
                default: _haveEscape = false; return Mode.Plain;
            }
        }

        /// <summary>
        /// GTA VI's escape: where the way out of the search area at `c` (radius `r`) lies, and how far toward it
        /// you are. While they can see you the minimap's search follows you, so you're at its centre (0: a gap of
        /// 20.5 px, all but red) and the way out keeps whatever it was last.
        /// </summary>
        private void Escape(Vector3 pos, Vector2 c, float r)
        {
            float dx = pos.X - c.X, dy = pos.Y - c.Y;
            float d = (float)Math.Sqrt(dx * dx + dy * dy);
            _inside = d < r;
            _escapeT = r > 0f ? d / r : 1f;
            if (d > 0.5f)
            {
                _escapeBearing = Deg((float)Math.Atan2(dx, dy));
                _haveEscape = true;
            }
        }

        private static FieldInfo _bActive, _bChasing, _bX, _bY, _bR;
        private static bool _bLooked;
        private long _bAt;
        private bool _bActiveNow, _bChasingNow;
        private float _bXNow, _bYNow, _bRNow;

        // ViMinimap's search area (ViMinimapBridge: what its minimap draws), read ten times a second.
        private void Bridge(out bool bridged, out bool active, out bool chasing, out float x, out float y, out float r)
        {
            if (!_bLooked)
            {
                _bLooked = true;
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type t;
                    try { t = asm.GetType("ViMinimapBridge", false); } catch { continue; }
                    if (t == null) continue;
                    const BindingFlags S = BindingFlags.Public | BindingFlags.Static;
                    _bActive = t.GetField("SearchActive", S);
                    _bChasing = t.GetField("Chasing", S);
                    _bX = t.GetField("CentreX", S);
                    _bY = t.GetField("CentreY", S);
                    _bR = t.GetField("Radius", S);
                    break;
                }
                if (_bActive == null || _bChasing == null || _bX == null || _bY == null || _bR == null)
                {
                    _bActive = null;
                    Log.Write("CompassStrip", "ViMinimap's search area wasn't found: the game's wanted centre with SearchRadius instead");
                }
            }
            bridged = _bActive != null;
            long now = RealTime.Ms;
            if (bridged && now >= _bAt)
            {
                _bAt = now + 100;
                try
                {
                    _bActiveNow = (bool)_bActive.GetValue(null);
                    _bChasingNow = (bool)_bChasing.GetValue(null);
                    _bXNow = (float)_bX.GetValue(null);
                    _bYNow = (float)_bY.GetValue(null);
                    _bRNow = (float)_bR.GetValue(null);
                }
                catch { _bActiveNow = false; }
            }
            active = bridged && _bActiveNow;
            chasing = _bChasingNow;
            x = _bXNow; y = _bYNow; r = _bRNow;
        }

        // WantedStars.Evading: the game's hidden evasion has run unbroken for a moment, or the stars are greyed.
        private static bool Evading()
        {
            try
            {
                int started = Game.Player.Wanted.TimeHiddenEvasionStarted;
                if (started > 0 && Game.GameTime - started >= 1500) return true;
            }
            catch { }
            return Function.Call<bool>(Hash.ARE_PLAYER_STARS_GREYED_OUT, Game.Player);
        }

        // ================================================================== drawing

        /// <summary>Where a bearing `a` degrees off the heading goes (px from the middle), and how big and bright.</summary>
        internal static float Place(float a, out float scale, out float alpha)
        {
            float m = Math.Abs(a), x;
            if (m <= EdgeDeg) x = Reach * (float)Math.Sin(SineK * m * Math.PI / 180.0);
            else if (m <= GoneDeg) x = Reach + (HalfLength - Reach) * (m - EdgeDeg) / (GoneDeg - EdgeDeg);
            else x = HalfLength;
            scale = m <= ShrinkDeg ? 1f : Math.Max(0.4f, 1f - ShrinkPerDeg * (m - ShrinkDeg));
            alpha = m <= ShrinkDeg ? 1f : Num.Clamp01(1f - (m - ShrinkDeg) / 65f);
            return a < 0f ? -x : x;
        }

        private static float Bar(float a) => Place(a, out _, out _);

        private void Draw(Vector3 pos, long now)
        {
            float cx = Canvas.W * 0.5f, y = _lineY, k = _shown;
            Vector3 rot = Function.Call<Vector3>(Hash.GET_FINAL_RENDERED_CAM_ROT, 2);
            float heading = Wrap360(-rot.Z);    // compass degrees, clockwise from north
            _mode = Now(pos, out bool chasing);

            // ---- the line / bar ----
            switch (_mode)
            {
                case Mode.Plain:   // INACTIVE: the whole view at 30 %
                    Canvas.Rect(cx - HalfLength, y - ThinOutline * 0.5f, HalfLength * 2f, ThinOutline, A(ThinEdge, k * IdleAlpha));
                    Canvas.Rect(cx - HalfLength, y - ThinCore * 0.5f, HalfLength * 2f, ThinCore, A(Grey, k * IdleAlpha));
                    break;
                case Mode.Told:    // REPORTED
                    Canvas.Rect(cx - HalfLength, y - ThinOutline * 0.5f, HalfLength * 2f, ThinOutline, A(BlueEdge, k));
                    Canvas.Rect(cx - HalfLength, y - ThinCore * 0.5f, HalfLength * 2f, ThinCore, A(Blue, k));
                    break;
                default:
                    Canvas.Rect(cx - HalfLength, y - ThickOutline * 0.5f, HalfLength * 2f, ThickOutline, A(BarBlack, k));
                    float top = y - ThickCore * 0.5f;
                    if (_mode == Mode.Heat) Canvas.Rect(cx - HalfLength, top, HalfLength * 2f, ThickCore, A(HeatRed, k));
                    else if (_mode == Mode.Seen) DrawFlash(cx, top, ThickCore, now, k);
                    else DrawEscape(cx, top, ThickCore, _haveEscape ? Wrap180(_escapeBearing - heading) : 180f, now, k);
                    break;
            }

            // ---- the ring, then the disc ----
            if (chasing)
            {
                float t = (now % 750) / 550f;
                if (t <= 1f) Marker("I:disc", cx, y, DiscD * (1.15f + 1.25f * t), Color.FromArgb((int)(130f * (1f - t) * k), 255, 255, 255));
            }
            bool white = _mode == Mode.Seen || (_mode == Mode.Search && _inside);
            Color full = Color.FromArgb((int)(255f * k), 255, 255, 255);
            if (white) Marker("I:navigation_light", cx, y, DiscD, full);
            else DarkDisc(cx, y, DiscD, full);

            // ---- N E S W ----
            float row = y + RowGap;
            float capMid = row - CapHeight('M', LetterSize) * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                float a = Wrap180(i * 90f - heading);
                if (Math.Abs(a) >= GoneDeg) continue;
                float x = Place(a, out float sc, out float al);
                float size = LetterSize * sc;
                string s = Cardinals[i];
                Text(s, 'M', size, cx + x - Measure(s, 'M', size) * 0.5f, capMid + CapHeight('M', size) * 0.5f,
                    A(LetterColour, al * k), 1f * sc, 120);
            }

            // ---- the map's icons, the ones near the middle on top ----
            if (_icons && _listCount > 0) DrawIcons(cx, row, pos, heading, k);

            // ---- the destination: its icon in the broken ring, how far under it; at an end when behind you ----
            if (_destKind != 0)
            {
                float a = Wrap180(Deg((float)Math.Atan2(_dest.X - pos.X, _dest.Y - pos.Y)) - heading);
                float x = Bar(a);
                Marker("I:target_ring", cx + x, row, DestRing, full);
                Marker(_destKind == 1 ? "I:waypoint" : "I:mission_c", cx + x, row, IconSize, full);
                if (_distance)
                {
                    string s = DistanceText();
                    Text(s, 'B', DistanceSize, cx + x - Measure(s, 'B', DistanceSize) * 0.5f, row + DistanceGap, A(LabelColour, k), 1.2f, 160);
                }
            }
        }

        private readonly float[] _iconA = new float[MaxScan];
        private readonly int[] _iconOrder = new int[MaxScan];

        private void DrawIcons(float cx, float row, Vector3 pos, float heading, float k)
        {
            int n = 0;
            for (int i = 0; i < _listCount; i++)
            {
                float a = Wrap180(Deg((float)Math.Atan2(_list[i].X - pos.X, _list[i].Y - pos.Y)) - heading);
                if (Math.Abs(a) >= GoneDeg) continue;
                // insertion by |a|, the furthest out first
                int j = n++;
                while (j > 0 && Math.Abs(_iconA[j - 1]) < Math.Abs(a)) { _iconA[j] = _iconA[j - 1]; _iconOrder[j] = _iconOrder[j - 1]; j--; }
                _iconA[j] = a;
                _iconOrder[j] = i;
            }
            for (int j = 0; j < n; j++)
            {
                float x = Place(_iconA[j], out float sc, out float al);
                Pic(_blipCells[_list[_iconOrder[j]].Sprite], cx + x, row, IconSize * sc, Color.FromArgb((int)(255f * al * k), 255, 255, 255));
            }
        }

        private static void DrawFlash(float cx, float top, float h, long now, float k)
        {
            double ph = (now % FlashMs) / (double)FlashMs * 2.0 * Math.PI;
            float m = Math.Max(0f, Math.Min(1f, 0.5f - (float)Math.Sin(ph) * 6f));
            Color c = Color.FromArgb(255, (int)(FlashBlue.R + (Red.R - FlashBlue.R) * m), (int)(FlashBlue.G + (Red.G - FlashBlue.G) * m), (int)(FlashBlue.B + (Red.B - FlashBlue.B) * m));
            // the glow: three soft bands above and below
            for (int i = 3; i >= 1; i--)
            {
                float g = i * 3.5f;
                Canvas.Rect(cx - HalfLength - g * 0.5f, top - g, HalfLength * 2f + g, h + g * 2f, Color.FromArgb((int)((22 - i * 5) * k), c.R, c.G, c.B));
            }
            Canvas.Rect(cx - HalfLength, top, HalfLength * 2f, h, A(c, k));
        }

        /// <summary>
        /// GTA VI's ESCAPING look on the black bar: red everywhere but a gap centred on the way out (`escape`, degrees
        /// off the heading; at an end when it's behind you). The gap is GapMin wide at the search's centre, half the
        /// bar at its edge and wider beyond (the lerp runs on past 1, so the red shrinks as you get away), with soft
        /// edges GapEdgeFrom -> GapEdgeTo wide; the red's edges by the gap glow (GlowPulse).
        /// </summary>
        private void DrawEscape(float cx, float top, float h, float escape, long now, float k)
        {
            float gx = Bar(escape);
            float t = Math.Max(0f, Math.Min(_escapeT, 3f));
            float gap = GapMin + (GapMax - GapMin) * t;
            float soft = GapEdgeFrom + (GapEdgeTo - GapEdgeFrom) * Math.Min(t, 1f);
            float g0 = gx - gap * 0.5f, g1 = gx + gap * 0.5f;
            // the red to the left of the gap, fading into it, its gap edge glowing
            if (g0 > -HalfLength)
            {
                float x1 = Math.Min(g0, HalfLength);
                Canvas.Rect(cx - HalfLength, top, x1 + HalfLength, h, A(Red, k));
                if (g0 < HalfLength)
                {
                    Soft(cx + g0, top, h, Math.Min(soft, HalfLength - g0), 1f, k);
                }
            }
            // and to its right
            if (g1 < HalfLength)
            {
                float x0 = Math.Max(g1, -HalfLength);
                Canvas.Rect(cx + x0, top, HalfLength - x0, h, A(Red, k));
                if (g1 > -HalfLength)
                {
                    Soft(cx + g1, top, h, Math.Min(soft, g1 + HalfLength), -1f, k);
                }
            }
            Sweep(cx, top, h, g0, g1, now, k);
        }

        private static void Sweep(float cx, float top, float h, float g0, float g1, long now, float k)
        {
            float t = (now % SweepMs) / SweepRunMs;
            if (t >= 1f) return;
            float d = SweepTravel * (1f - (1f - t) * (1f - t));          // ease out: fast from the end, slowing
            float fade = t < 0.12f ? t / 0.12f : 1f - (t - 0.12f) / 0.88f;
            for (int side = -1; side <= 1; side += 2)
            {
                float centre = side * (HalfLength - d);
                const int Steps = 12;
                for (int i = 0; i < Steps; i++)
                {
                    float u = (i + 0.5f) / Steps * 2f - 1f;                   // -1 .. 1 across the band
                    float x = centre + u * SweepWidth * 0.5f;
                    if (x < -HalfLength || x > HalfLength || (x > g0 && x < g1)) continue;
                    float a = (1f - u * u) * 0.55f * fade;   // measured about (220, 110, 135) over the red
                    Canvas.Rect(cx + x - SweepWidth / Steps * 0.5f, top, SweepWidth / Steps + 0.5f, h, Color.FromArgb((int)(255f * a * k), 255, 236, 242));
                }
            }
        }

        // The gap's soft edge: the red fading out over `w` px into the gap (dir +1: the gap is to the right). 6 steps.
        private static void Soft(float edge, float top, float h, float w, float dir, float k)
        {
            if (w <= 0.5f) return;
            const int Steps = 6;
            float step = w / Steps;
            for (int i = 0; i < Steps; i++)
            {
                float a = 1f - (i + 0.5f) / Steps;
                float x = dir > 0f ? edge + i * step : edge - (i + 1) * step;
                Canvas.Rect(x, top, step, h, A(Red, k * a));
            }
        }

        private static void Glow(float edge, float top, float h, float room, float dir, float glow)
        {
            float len = Math.Min(GlowLength, room);
            const int Steps = 20;
            float step = GlowLength / Steps;
            for (int i = 0; i < Steps; i++)
            {
                float from = i * step;
                if (from >= len) break;
                float w = Math.Min(step, len - from);
                float t = (from + w * 0.5f) / GlowLength;
                float a = t < 0.1f ? 0.2f + 3f * t : 0.5f * (1f - (t - 0.1f) / 0.9f);
                float x = dir > 0f ? edge + from : edge - from - w;
                Canvas.Rect(x, top, w, h, Color.FromArgb((int)(255f * a * glow), 255, 255, 255));
            }
        }

        internal static float GlowPulse(long now)
        {
            float t = now % 2000;
            if (t < 350f) return Smooth(t / 350f);
            if (t < 850f) return 1f;
            if (t < 1300f) return 1f - Smooth((t - 850f) / 450f);
            return 0f;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private static Color A(Color c, float a) => Color.FromArgb((int)Num.Clamp(c.A * a, 0f, 255f), c.R, c.G, c.B);

        private static float Deg(float rad) => rad * (180f / (float)Math.PI);

        private static float Wrap360(float a)
        {
            a %= 360f;
            return a < 0f ? a + 360f : a;
        }

        private static float Wrap180(float a)
        {
            a = Wrap360(a);
            return a > 180f ? a - 360f : a;
        }
    }
}
