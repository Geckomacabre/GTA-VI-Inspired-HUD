using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using GTA;
using GTA.Native;

namespace ViExtras
{

    public sealed class Hotwire : Script
    {
        private const float Ring = 128f, Glow = 176f, Gap = 60f, StickTravel = 4f;   // GTA VI's style sheet: rings 240 (120) apart
        private const int LeftX = 218, LeftY = 219, RightX = 220, RightY = 221, LookUD = 2;
        private static readonly Color Track = Color.FromArgb(133, 107, 121), Edge = Color.FromArgb(30, 28, 30);
        private static readonly Color Fill0 = Color.FromArgb(255, 255, 255), Pink = Color.FromArgb(212, 97, 157);   // the theme accent, off GTA VI's own sliders
        private static readonly int[] Held = { 59, 60, 61, 62, 63, 64, 68, 69, 70, 71, 72, 73, 74, 76, 80, 81, 82, 85, 86, 99, 100, 1, 2, 24, 25, 32, 33, 34, 35,
            27, 172, 173, 174, 175 };   // the phone too: Up / Down are the right wire's keys

        private readonly bool _enabled;
        private readonly float _spotDeg, _seconds;
        private readonly HashSet<int> _broken = new HashSet<int>();   // to hotwire
        private readonly HashSet<int> _done = new HashSet<int>();     // hotwired, or a cloned key
        private readonly Random _rnd = new Random();

        private int _car;               // the car being hotwired (handle), 0 when none
        private float _progress, _spot, _left, _right, _goodL, _goodR;
        private long _doneAt = -1;
        private bool _both;               // both wires on their spots
        private bool _heldL, _heldR;      // each wire held by the player: a pad's stick pushed this frame; on a keyboard, moved since Begin
        private const float DrainSeconds = 0.12f, EndGlowMs = 300f;

        // GTA6Hud
        private bool _looked;
        private object _hud;
        private FieldInfo _entryVehicle, _smashVehicle, _slimCar, _kcCar, _kcResult;
        private readonly Dictionary<string, float[]> _cells = new Dictionary<string, float[]>();
        private readonly Dictionary<string, string> _cellTex = new Dictionary<string, string>();
        private bool _cellsLoaded;

        public Hotwire()
        {
            Paths.Init(this);
            _enabled = Config.Get(Config.Switches, "Hotwire", true);
            _spotDeg = Num.Clamp(Config.Get("Hotwire", "SpotDegrees", 34f), 10f, 90f);
            _seconds = Num.Clamp(Config.Get("Hotwire", "Seconds", 0.45f), 0.2f, 20f);
            if (_enabled) Tick += OnTick;
        }

        private void Look()
        {
            if (_looked) return;
            _hud = HudBridge.Gta6Hud();
            if (_hud == null) return;
            _looked = true;
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Type t = _hud.GetType();
            _entryVehicle = t.GetField("_entryVehicle", Any);
            _smashVehicle = t.GetField("_smashVehicle", Any);
            _slimCar = t.GetField("ViSlimCar", Any);
            _kcCar = t.GetField("_kcCar", Any);
            _kcResult = t.GetField("_kcResult", Any);
        }

        private Vehicle HudCar(FieldInfo f)
        {
            if (f == null) return null;
            try { return f.GetValue(f.IsStatic ? null : _hud) as Vehicle; } catch { return null; }
        }

        private void OnTick(object sender, EventArgs e)
        {
            Ped me = Game.Player.Character;
            if (me == null || !me.Exists() || me.IsDead) { Stop(); return; }
            Look();
            Notice(me);
            Vehicle v = me.CurrentVehicle;
            bool driving = v != null && v.Exists() && v.Driver == me;
            if (driving && _broken.Contains(v.Handle) && !_done.Contains(v.Handle))
            {
                if (_car != v.Handle) Begin(v);
                Run(v);
            }
            else if (_car != 0 && (_doneAt < 0 || RealTime.Ms - _doneAt > 450)) Stop();
            else if (_doneAt >= 0) Draw(1f);
        }

        // Which cars need hotwiring: GTA's flag as you go to get in (cleared, so its own animation doesn't play), and
        // the cars GTA6Hud's break-ins worked on. A cloned key needs none.
        private void Notice(Ped me)
        {
            Vehicle entering = me.VehicleTryingToEnter;
            if (entering != null && entering.Exists() && entering.NeedsToBeHotwired)
            {
                entering.NeedsToBeHotwired = false;
                if (!_done.Contains(entering.Handle)) _broken.Add(entering.Handle);
            }
            if (_hud == null) return;
            Vehicle a = HudCar(_entryVehicle), b = HudCar(_smashVehicle), c = HudCar(_slimCar);
            if (a != null && a.Exists() && !_done.Contains(a.Handle)) _broken.Add(a.Handle);
            if (b != null && b.Exists() && !_done.Contains(b.Handle)) _broken.Add(b.Handle);
            if (c != null && c.Exists() && !_done.Contains(c.Handle)) _broken.Add(c.Handle);
            Vehicle k = HudCar(_kcCar);
            if (k != null && k.Exists() && _kcResult != null)
            {
                object r = null;
                try { r = _kcResult.GetValue(_kcResult.IsStatic ? null : _hud); } catch { }
                if (r is int ri && ri == 1) { _done.Add(k.Handle); _broken.Remove(k.Handle); }
            }
            if (_broken.Count > 64) _broken.Clear();
        }

        private void Begin(Vehicle v)
        {
            _car = v.Handle;
            _progress = 0f;
            _doneAt = -1;
            _spot = -55f + (float)_rnd.NextDouble() * 110f;     // the left half's spot; the right one's mirrors it
            _left = -70f;
            _right = 250f;
            _goodL = _goodR = 0f;
            _heldL = _heldR = false;
        }

        private void Stop()
        {
            _car = 0;
            _doneAt = -1;
        }

        private void Run(Vehicle v)
        {
            float dt = Math.Min(Game.LastFrameTime, 0.1f);
            if (_doneAt < 0)
            {
                Function.Call(Hash.SET_VEHICLE_ENGINE_ON, v, false, true, true);
                foreach (int c in Held) Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, c, true);
                if (HudBridge.Paused) return;
                Read(dt);
                float half = _spotDeg * 0.5f;
                bool inL = Math.Abs(Diff(_left, _spot)) <= half, inR = Math.Abs(Diff(_right, 180f - _spot)) <= half;
                float near = half * 2.5f;
                _goodL = Num.Clamp(1f - (Math.Abs(Diff(_left, _spot)) - half) / near, 0f, 1f);
                _goodR = Num.Clamp(1f - (Math.Abs(Diff(_right, 180f - _spot)) - half) / near, 0f, 1f);
                // both on: fill (Seconds, 0.45 s as GTA VI); anything less: drain at once (~0.12 s from full)
                // only with both sticks held there: untouched (or let go) nothing fills, even when a start spot
                // happens to sit under the resting wire
                _both = inL && inR && _heldL && _heldR;
                _progress = _both ? Math.Min(1f, _progress + dt / _seconds) : Math.Max(0f, _progress - dt / DrainSeconds);
                if (_both && Glyphs.UsingPad) Function.Call(Hash.SET_CONTROL_SHAKE, 0, 40, 70);
                if (_progress >= 1f)
                {
                    _doneAt = RealTime.Ms;
                    _done.Add(v.Handle);
                    _broken.Remove(v.Handle);
                    v.NeedsToBeHotwired = false;
                    Function.Call(Hash.SET_VEHICLE_ENGINE_ON, v, true, false, false);
                    Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
                }
            }
            Draw(_doneAt >= 0 ? 1f : 0f);
        }

        // The left wire: the left stick (W / S on a keyboard, ViExtras.ini [Keys]) round the right half, -90 (top) .. 90 (bottom).
        // The right wire: the right stick (the mouse, up and down, or Up / Down) round the left half, 90 (bottom) .. 270 (top).
        private void Read(float dt)
        {
            if (Glyphs.UsingPad)
            {
                _heldL = _heldR = false;
                float lx = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, LeftX), ly = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, LeftY);
                if (lx * lx + ly * ly > 0.12f) _heldL = true;
                if (lx * lx + ly * ly > 0.12f) _left = lx >= 0f ? Num.Clamp(Deg(ly, lx), -90f, 90f) : (ly < 0f ? -90f : 90f);   // pushed left: the nearer end
                float rx = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, RightX), ry = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, RightY);
                if (rx * rx + ry * ry > 0.12f)
                {
                    _heldR = true;
                    float a = Deg(ry, rx);
                    if (a < 0f) a += 360f;
                    if (a < 90f) a = rx > 0f && ry < 0f ? 270f : 90f;      // pushed to the right: the nearer end
                    else if (a > 270f) a = 270f;
                    _right = a;
                }
                return;
            }

            float w = KeyBinds.Down("HotwireUp") ? 1f : 0f, s = KeyBinds.Down("HotwireDown") ? 1f : 0f;
            _left = Num.Clamp(_left + (s - w) * 120f * dt, -90f, 90f);
            if (s + w > 0f) _heldL = true;
            float ru = KeyBinds.Down("HotwireRightUp") ? 1f : 0f, rd = KeyBinds.Down("HotwireRightDown") ? 1f : 0f;
            if (ru + rd > 0f) { _heldR = true; _right = Num.Clamp(_right + (ru - rd) * 120f * dt, 90f, 270f); }   // 270 is the top
            if (!KeyBinds.HotwireMouse) return;
            float dy = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, LookUD);
            if (Math.Abs(dy) > 0.0005f) _heldR = true;
            _right = Num.Clamp(_right - dy * 60f, 90f, 270f);
        }

        private static float Deg(float y, float x) => (float)(Math.Atan2(y, x) * 180.0 / Math.PI);

        private static float Diff(float a, float b)
        {
            float d = (a - b) % 360f;
            if (d > 180f) d -= 360f;
            if (d < -180f) d += 360f;
            return d;
        }

        // ---- drawing (GTA VI's meter microgame) ----
        private void Draw(float finished)
        {
            if (HudBridge.Paused) return;
            float cx = Canvas.W * 0.5f + 49f, cy = 540f + 49f;
            float good = finished > 0f ? 1f : 0f;
            // the end: the fill flashes white and goes back to pink, with a white glow (12-02 2:00.70-2:00.97)
            _endT = finished > 0f && _doneAt >= 0 ? Num.Clamp((RealTime.Ms - _doneAt) / EndGlowMs, 0f, 1f) : -1f;
            Meter(cx - Gap, cy, -90f, true, Math.Max(good, _goodL), _left, 0);
            Meter(cx + Gap, cy, 90f, false, Math.Max(good, _goodR), _right, 1);
        }

        // live: the half from `start` clockwise 180 deg; downFromTop: fill from its top end (the left meter clockwise,
        // the right one the other way).
        private float _endT = -1f;

        private void Meter(float cx, float cy, float start, bool clockwise, float good, float pointer, int side)
        {
            string half = Paths.Art("mg_half.png"), edge = Paths.Art("mg_edge.png"), seg = Paths.Art("mg_seg.png");
            string zone = Paths.Art("mg_zone.png"), glow = Paths.Art("mg_glow.png");
            float other = start + 180f;
            Canvas.Image(edge, cx, cy, Ring, Ring, Color.FromArgb(40, Edge), true, other);
            Canvas.Image(half, cx, cy, Ring, Ring, Color.FromArgb(38, Track), true, other);
            Canvas.Image(edge, cx, cy, Ring, Ring, Color.FromArgb(255, Edge), true, start);
            Canvas.Image(half, cx, cy, Ring, Ring, Color.FromArgb(178, Track), true, start);
            float f = 180f * (_endT >= 0f ? 1f : _progress);
            // pink while both are on (and at the end, after its white flash); white while it drains
            Color fc = _endT >= 0f ? Lerp(Fill0, Pink, _endT) : _both ? Pink : Fill0;
            if (f > 0.5f)
            {
                // from the bottom end (90) up: the left meter (live half -90..90) anticlockwise, the right one
                // (90..270) clockwise. mg_seg at r covers r..r+4 clockwise.
                if (clockwise)
                    for (float s = 90f - 4f; s > 90f - f - 3.99f; s -= 3f) Canvas.Image(seg, cx, cy, Ring, Ring, fc, true, Math.Max(s, 90f - f));
                else
                    for (float s = 90f; s < 90f + f - 0.01f; s += 3f) Canvas.Image(seg, cx, cy, Ring, Ring, fc, true, Math.Min(s, 90f + f - 4f));
            }
            if (_endT >= 0f && _endT < 1f) Canvas.Image(glow, cx, cy, Glow, Glow, Color.FromArgb((int)(220f * (1f - _endT)), 255, 255, 255), true, start);
            float zc = side == 0 ? _spot : 180f - _spot;
            Canvas.Image(zone, cx, cy, Ring, Ring, Pink, true, zc - 17f);
            if (good > 0.02f) Canvas.Image(glow, cx, cy, Glow, Glow, Color.FromArgb((int)(110f * good), 255, 255, 255), true, start);   // GTA VI's glows are white
            // the stick in the middle, nudged the way it points
            double r = pointer * Math.PI / 180.0;
            float gx = cx + (float)Math.Cos(r) * StickTravel, gy = cy + (float)Math.Sin(r) * StickTravel;
            string key = Glyphs.UsingPad ? (side == 0 ? "I:glyph_lstick" : "I:glyph_rstick") : (side == 0 ? "I:key_vi_W" : "I:key_vi_MMB");
            Cell(key, gx, gy, 32f * 128f / 80f);
        }

        private static Color Lerp(Color a, Color b, float t)
        {
            t = Num.Clamp(t, 0f, 1f);
            return Color.FromArgb(255, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // GTA6Hud's pause atlas cells (vipause): the stick and key glyphs
        private void Cell(string key, float cx, float cy, float size)
        {
            if (!_cellsLoaded)
            {
                _cellsLoaded = true;
                try
                {
                    string atlas = Path.Combine(Paths.Scripts, "Hud", "PauseMenu", "atlas.txt");
                    foreach (string line in File.ReadAllLines(atlas))
                    {
                        if (!line.StartsWith("I:", StringComparison.Ordinal)) continue;
                        string[] p = line.Split('\t');
                        if (p.Length < 6) continue;
                        _cellTex[p[0]] = p[1];
                        _cells[p[0]] = new[] { F(p[2]), F(p[3]), F(p[4]), F(p[5]) };
                    }
                }
                catch (Exception ex) { Log.Write("Hotwire", "GTA6Hud's atlas: " + ex.Message); }
            }
            if (!_cells.TryGetValue(key, out float[] uv)) return;
            float h = size * 0.5f;
            Canvas.GamePart("vipause", _cellTex[key], cx - h, cy - h, size, size, uv[0], uv[1], uv[2], uv[3], Color.White);
        }

        private static float F(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
