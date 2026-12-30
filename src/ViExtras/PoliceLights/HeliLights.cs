using System;
using System.Drawing;
using GTA;
using GTA.Math;
using GTA.Native;

namespace ViExtras
{

    public sealed class HeliLights : Script
    {
        // ---- the old screen-edge glow (EdgeGlow)
        private const int ScanMs = 400, FadeMs = 450;

        private readonly bool _on, _onlyWanted, _edgeGlow, _vi, _daytime;
        private readonly float _maxDistance, _fullDistance, _size, _opacity;

        // ---- the searchlight
        private readonly int _r, _g, _b;
        private readonly float _brightness, _poolRadius, _hardness, _falloff, _trackRate, _sweepRadius;
        private const int ShadowId = 0x5649;                 // our own shadow slot for the spot light
        private static readonly Vector3 NoseOffset = new Vector3(0f, 2.2f, -1.3f);

        private long _nextScan;
        private float _target, _shown, _rel, _relTarget;
        private bool _relSet, _broken;

        private Vehicle _heli;            // the helicopter the beam comes from (nearest police heli while wanted)
        private Vehicle _heldOff;         // the helicopter whose own searchlight we're holding off
        private Vector3 _aim;             // where the beam is pointing now
        private bool _aimSet;
        private float _beam;              // 0..1, the beam's fade in / out
        private float _sweepT;
        private bool _searching;

        public HeliLights()
        {
            Paths.Init(this);
            const string S = "HeliLights";
            _on = Config.Get(S, "Enabled", false);   // off until it is seen working at night (beta 6)
            _onlyWanted = Config.Get("PoliceLights", "OnlyWhenWanted", true);
            string style = (Config.Get(S, "Style", "VI") ?? "VI").Trim();
            _vi = !style.Equals("GTA", StringComparison.OrdinalIgnoreCase) && !style.Equals("GTAV", StringComparison.OrdinalIgnoreCase)
                && !style.Equals("GTA V", StringComparison.OrdinalIgnoreCase) && !style.Equals("V", StringComparison.OrdinalIgnoreCase);
            _edgeGlow = Config.Get(S, "EdgeGlow", true) && EdgeGlow.Have("heli_light_");
            _daytime = Config.Get(S, "Daytime", false);
            _maxDistance = Math.Max(20f, Config.Get(S, "MaxDistance", 220f));
            _fullDistance = Num.Clamp(Config.Get(S, "FullDistance", 60f), 1f, _maxDistance - 1f);
            _size = Num.Clamp(Config.Get(S, "Size", 520f), 40f, 1200f);
            _opacity = Num.Clamp01(Config.Get(S, "Opacity", 1f));
            // about 6500 K: a cool white, not GTA V's warm one
            _r = (int)Num.Clamp(Config.Get(S, "ColorR", 225f), 0f, 255f);
            _g = (int)Num.Clamp(Config.Get(S, "ColorG", 235f), 0f, 255f);
            _b = (int)Num.Clamp(Config.Get(S, "ColorB", 255f), 0f, 255f);
            _brightness = Num.Clamp(Config.Get(S, "Brightness", 14f), 0f, 100f);
            _poolRadius = Num.Clamp(Config.Get(S, "PoolRadius", 6f), 1f, 30f);
            _hardness = Num.Clamp(Config.Get(S, "Hardness", 1f), 0f, 10f);
            _falloff = Num.Clamp(Config.Get(S, "Falloff", 40f), 0.1f, 200f);
            _trackRate = Num.Clamp(Config.Get(S, "TrackRate", 2.2f), 0.2f, 20f);
            _sweepRadius = Num.Clamp(Config.Get(S, "SweepRadius", 18f), 0f, 80f);
            Tick += OnTick;
            Aborted += (s, e) => GiveBack();
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_broken || !GameReady.Now) return;
            bool beam = _on && _vi;   // the searchlight: [Switches] HeliLights, Style = VI
            if (!beam && !_edgeGlow) return;   // Style = GTA or off, no glow: GTA V's own helicopter light, nothing of ours
            try
            {
                long now = RealTime.Ms;
                if (now >= _nextScan)
                {
                    _nextScan = now + ScanMs;
                    Scan();
                }
                float dt = Math.Max(0f, Game.LastFrameTime);
                if (beam) Searchlight(dt);
                if (!_edgeGlow) return;
                _shown += Math.Sign(_target - _shown) * Math.Min(Math.Abs(_target - _shown), dt * 1000f / FadeMs);
                if (_shown <= 0.003f) return;
                if (HudBridge.Paused || ScreenCover.Covered || HudBridge.Busy || HudBridge.HudMenuOpen || CrashCam.IsPlaying || Binoculars.IsActive) return;
                if (Function.Call<bool>(Hash.IS_HUD_HIDDEN) || Function.Call<bool>(Hash.IS_CUTSCENE_ACTIVE)) return;
                _rel += Normalise(_relTarget - _rel) * Math.Min(1f, dt * 6f);
                Draw(now);
            }
            catch (Exception ex)
            {
                Log.Write("HeliLights", ex.ToString());
                GiveBack();
                _broken = true;
            }
        }

        private void Scan()
        {
            _target = 0f;
            Vehicle nearest = null;
            Ped me = Game.Player.Character;
            if (me == null || !me.Exists() || me.IsDead) { _heli = null; return; }
            bool wanted = Game.Player.WantedLevel > 0;
            // the beam only while wanted; the edge glow keeps the siren lights' own gate ([PoliceLights] OnlyWhenWanted)
            if (!wanted && (_onlyWanted || !_edgeGlow)) { _heli = null; return; }
            Vector3 p = me.Position;
            float camHeading = Function.Call<Vector3>(Hash.GET_GAMEPLAY_CAM_ROT, 2).Z;
            float best = 0f, bestRel = 0f, nearestD = float.MaxValue;
            foreach (Vehicle v in World.GetNearbyVehicles(p, _maxDistance))
            {
                if (v == null || !v.Exists() || !v.Model.IsHelicopter || v.IsDead) continue;
                if (me.IsInVehicle(v)) continue;   // the one you're flying isn't after you
                if (!PoliceHeli(v)) continue;
                float d = v.Position.DistanceTo(p);
                if (d < nearestD) { nearestD = d; nearest = v; }
                float s = d <= _fullDistance ? 1f : Num.Clamp01((_maxDistance - d) / (_maxDistance - _fullDistance));
                if (s <= best) continue;
                best = s;
                float dx = v.Position.X - p.X, dy = v.Position.Y - p.Y;
                bestRel = Normalise((float)(Math.Atan2(-dx, dy) * 180.0 / Math.PI) - camHeading);
            }
            _heli = wanted ? nearest : null;
            _target = best;
            // GTA's AI turns the helicopter's own searchlight back on: held off again every scan, or two beams show
            if (_heldOff != null && _heldOff.Exists()) Function.Call(Hash.SET_VEHICLE_SEARCHLIGHT, _heldOff, false, false);
            if (best > 0f)
            {
                _relTarget = bestRel;
                if (!_relSet || _shown < 0.01f) _rel = bestRel;
                _relSet = true;
            }
        }

        // ---------------------------------------------------------------- the searchlight

        // 1 at night, 0 by day, ramps over dusk (19-21 h) and dawn (5-7 h); Daytime keeps a floor so it shows by day
        private float NightShare()
        {
            int h = Function.Call<int>(Hash.GET_CLOCK_HOURS);
            int m = Function.Call<int>(Hash.GET_CLOCK_MINUTES);
            float t = h + m / 60f;
            float n;
            if (t >= 21f || t < 5f) n = 1f;
            else if (t >= 19f) n = (t - 19f) / 2f;
            else if (t < 7f) n = 1f - (t - 5f) / 2f;
            else n = 0f;
            return _daytime ? Math.Max(n, 0.45f) : n;
        }

        private void Searchlight(float dt)
        {
            Ped me = Game.Player.Character;
            Vehicle heli = _heli;
            bool live = heli != null && heli.Exists() && !heli.IsDead && me != null && me.Exists() && !me.IsDead
                && Game.Player.WantedLevel > 0 && !Function.Call<bool>(Hash.IS_CUTSCENE_ACTIVE);
            float night = live ? NightShare() : 0f;
            if (night <= 0.001f) live = false;
            float want = live ? 1f : 0f;
            _beam += Math.Sign(want - _beam) * Math.Min(Math.Abs(want - _beam), dt * 2.5f);

            if (!live)
            {
                if (_beam <= 0.001f) { GiveBack(); _aimSet = false; }
                // still fading out: keep drawing from the last helicopter while it exists
                if (_beam <= 0.001f || heli == null || !heli.Exists()) return;
            }

            // only one helicopter's own searchlight held off at a time: ours replaces it
            if (_heldOff != null && _heldOff != heli) GiveBack();
            if (_heldOff == null && heli != null && heli.Exists())
            {
                Function.Call(Hash.SET_VEHICLE_SEARCHLIGHT, heli, false, false);
                _heldOff = heli;
            }
            if (HudBridge.Paused) return;

            Vector3 target = AimTarget(me, heli, dt);
            if (!_aimSet) { _aim = target; _aimSet = true; }
            else _aim += (target - _aim) * Math.Min(1f, dt * _trackRate);   // trails a moving target a little

            Vector3 from = heli.GetOffsetPosition(NoseOffset);
            Vector3 dir = _aim - from;
            float len = dir.Length();
            if (len < 1f) return;
            dir = dir / len;
            // a cone whose pool on the ground is PoolRadius across, at any height
            float angle = (float)(Math.Atan(_poolRadius / len) * 180.0 / Math.PI);
            angle = Num.Clamp(angle, 1.5f, 25f);
            float brightness = _brightness * night * _beam;
            if (brightness <= 0.01f) return;
            Function.Call(Hash.DRAW_SHADOWED_SPOT_LIGHT, from.X, from.Y, from.Z, dir.X, dir.Y, dir.Z,
                _r, _g, _b, len + 15f, brightness, _hardness, angle, _falloff, ShadowId);
        }

        // where the beam should be: on you while they can see you, else sweeping around where they think you are
        private Vector3 AimTarget(Ped me, Vehicle heli, float dt)
        {
            Vector3 centre = Function.Call<Vector3>(Hash.GET_PLAYER_WANTED_CENTRE_POSITION, Game.Player);
            bool greyed = Function.Call<bool>(Hash.ARE_PLAYER_STARS_GREYED_OUT, Game.Player);
            bool sees = !greyed && Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY, heli, me, 17);
            if (sees || (!greyed && centre == Vector3.Zero))
            {
                _searching = false;
                return me.Position;
            }
            if (centre == Vector3.Zero) centre = me.Position;
            if (!_searching) { _searching = true; _sweepT = 0f; }
            _sweepT += dt;
            // a slow figure eight around the centre
            float x = (float)Math.Sin(_sweepT * 0.35f) * _sweepRadius;
            float y = (float)Math.Sin(_sweepT * 0.70f) * _sweepRadius * 0.5f;
            Vector3 p = centre + new Vector3(x, y, 0f);
            float z;
            OutputArgument ground = new OutputArgument();
            if (Function.Call<bool>(Hash.GET_GROUND_Z_FOR_3D_COORD, p.X, p.Y, p.Z + 50f, ground, false, false))
            {
                z = ground.GetResult<float>();
                p.Z = z;
            }
            return p;
        }

        // the helicopter's own searchlight back to GTA V's AI
        private void GiveBack()
        {
            try
            {
                if (_heldOff != null && _heldOff.Exists()) Function.Call(Hash.SET_VEHICLE_SEARCHLIGHT, _heldOff, false, true);
            }
            catch { }
            _heldOff = null;
        }

        // ---------------------------------------------------------------- the helicopters

        // the game's police and FIB helicopters, or any helicopter with a cop at the controls
        private static readonly int[] Models = { Game.GenerateHash("polmav"), Game.GenerateHash("annihilator"), Game.GenerateHash("annihilator2") };

        private static bool PoliceHeli(Vehicle v)
        {
            int h = v.Model.Hash;
            for (int i = 0; i < Models.Length; i++) if (Models[i] == h) return v.ClassType == VehicleClass.Emergency || h == Models[0] || PilotIsCop(v);
            return PilotIsCop(v);
        }

        private static bool PilotIsCop(Vehicle v)
        {
            Ped pilot = v.Driver;
            if (pilot == null || !pilot.Exists()) return false;
            int type = Function.Call<int>(Hash.GET_PED_TYPE, pilot);
            return type == 6 || type == 27;
        }

        // ---------------------------------------------------------------- the old screen-edge glow (EdgeGlow = True)

        private void Draw(long now)
        {

            EdgeGlow.DrawTop("heli_light_", now, _rel, _size, _shown * _opacity);
        }

        private static void Perimeter(float relDeg, out float x, out float y, out float nx, out float ny)
        {
            double rad = relDeg * Math.PI / 180.0;
            double dx = -Math.Sin(rad), dy = -Math.Cos(rad);
            double t = 1.0 / Math.Max(Math.Max(Math.Abs(dx), Math.Abs(dy)), 0.0001);
            x = Canvas.FromScreen((float)(50.0 + dx * t * 50.0) / 100f * Canvas.RealW);
            y = (float)(50.0 + dy * t * 50.0) / 100f * Canvas.H;
            if (Math.Abs(dx) >= Math.Abs(dy)) { nx = dx < 0 ? 1f : -1f; ny = 0f; }
            else { nx = 0f; ny = dy < 0 ? 1f : -1f; }
        }

        private static float Normalise(float a)
        {
            a = (a + 180f) % 360f;
            if (a < 0f) a += 360f;
            return a - 180f;
        }
    }
}
