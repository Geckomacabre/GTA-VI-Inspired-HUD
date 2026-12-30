

using System;
using System.Collections.Generic;
using System.Drawing;
using GTA;
using GTA.Math;
using GTA.Native;
using ViExtras.NpcMemory;

namespace ViExtras
{
    public class ThreatRing : Script
    {
        private const string Tag = "ThreatRing";
        private const int MaxMarks = 16, ScanMs = 150;
        private static readonly Color Yellow = Color.FromArgb(255, 250, 200, 40);

        private readonly bool _on, _peds, _security, _police, _glow;
        private readonly float _range, _glowSize, _glowOpacity, _fillSeconds;
        // the glow: the person it comes from, its bearing (degrees, 0 ahead, + left), how lit, and whether you're
        // somewhere you shouldn't be
        private Ped _glowPed;
        private float _glowRel, _glowA;
        private bool _inZone;
        private readonly long _clock0 = RealTime.Ms;

        // GTA6Hud's restricted areas (x, y, radius in m)
        private static readonly float[,] Zones =
        {
            { -2200f, 3150f, 820f },   // Fort Zancudo
            { 1690f, 2590f, 230f },    // Bolingbroke Penitentiary
            { 3560f, 3700f, 170f },    // Humane Labs
            { -1250f, -2950f, 620f },  // Los Santos International
            { 1020f, -3070f, 230f },   // Port of Los Santos
            { 500f, -3130f, 170f },    // Merryweather dock
        };
        private readonly HashSet<int> _securityHashes = new HashSet<int>();
        private readonly Dictionary<int, Threat> _threats = new Dictionary<int, Threat>();
        private readonly HashSet<int> _seen = new HashSet<int>();
        private readonly List<int> _drop = new List<int>();
        private int _scanAt;

        private sealed class Threat
        {
            public Ped Ped;
            public int Since;        // Game.GameTime it appeared
            public float Fill;       // 0..1, how far they've noticed you (the arrow fills yellow)
            public float A;          // the arrow's fade in
        }

        public ThreatRing()
        {
            Paths.Init(this);
            _on = Config.Get(Config.Switches, "ThreatRing", true);
            _peds = Config.Get("ThreatRing", "Peds", true);
            _security = Config.Get("ThreatRing", "Security", true);
            _police = Config.Get("ThreatRing", "Police", true);
            _range = Config.Get("ThreatRing", "Range", 40f);
            _fillSeconds = Math.Max(0.1f, Config.Get("ThreatRing", "FillSeconds", 2.5f));
            _glow = Config.Get("ThreatRing", "Glow", true) && EdgeGlow.Have("fx_guard_");
            _glowSize = Num.Clamp(Config.Get("ThreatRing", "GlowSize", 340f), 40f, 1200f);
            _glowOpacity = Num.Clamp01(Config.Get("ThreatRing", "GlowOpacity", 0.8f));
            if (!_on) return;
            foreach (string m in OverheadMarkers.SecurityModels) _securityHashes.Add(Game.GenerateHash(m));
            Tick += OnTick;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!GameReady.Now) return;
            try
            {
                int now = Game.GameTime;
                Ped player = Game.Player.Character;
                // in a vehicle: no ring (as before), but the glow still shows (driving or flying into Zancudo)
                bool inCar = player != null && player.Exists() && player.IsInVehicle();
                if (player == null || !player.Exists() || player.IsDead || HudBridge.Paused || ScreenCover.Covered || HudBridge.UiInTheWay
                    || inCar && !_glow)
                {
                    _threats.Clear();
                    _glowPed = null;
                    _glowA = 0f;
                    return;
                }
                if (now >= _scanAt || now < _scanAt - ScanMs * 4)
                {
                    _scanAt = now + ScanMs;
                    Scan(player, now);
                }
                if (!inCar) Draw(player, now);
                if (_glow) DrawGlow(player);
            }
            catch (Exception ex)
            {
                Log.Write(Tag, "off for this session: " + ex.Message);
                Tick -= OnTick;
            }
        }

        private void Scan(Ped player, int now)
        {
            int wanted = Game.Player.WantedLevel;
            bool armed = Function.Call<bool>(Hash.IS_PED_ARMED, player, 4);
            _seen.Clear();
            _inZone = InZone(player.Position);
            Ped witness = _peds ? Witness.CurrentPed : null;
            if (witness != null && witness.Exists() && !witness.IsDead && witness.Position.DistanceTo(player.Position) <= _range)
                _seen.Add(witness.Handle);
            foreach (Ped p in World.GetNearbyPeds(player, _range))
            {
                if (_seen.Count >= MaxMarks) break;
                if (p == null || !p.Exists() || p.IsDead || _seen.Contains(p.Handle)) continue;
                if (Alerted(p, player, wanted, armed)) _seen.Add(p.Handle);
            }
            _drop.Clear();
            foreach (int h in _threats.Keys) if (!_seen.Contains(h)) _drop.Add(h);
            foreach (int h in _drop) _threats.Remove(h);
            foreach (int h in _seen)
                if (!_threats.ContainsKey(h)) _threats[h] = new Threat { Ped = (Ped)Entity.FromHandle(h), Since = now };
            if (_glow) PickGlow(player);
        }

        private static bool InZone(Vector3 p)
        {
            for (int i = 0; i < Zones.GetLength(0); i++)
            {
                float dx = p.X - Zones[i, 0], dy = p.Y - Zones[i, 1];
                if (dx * dx + dy * dy <= Zones[i, 2] * Zones[i, 2]) return true;
            }
            return false;
        }

        // the glow comes from the nearest alerted guard, or anyone alerted while you're somewhere you shouldn't be
        private void PickGlow(Ped player)
        {
            Ped best = null;
            float bestD = float.MaxValue;
            Ped witness = Witness.CurrentPed;   // the police call is AlertGlow's
            foreach (Threat t in _threats.Values)
            {
                Ped p = t.Ped;
                if (p == null || !p.Exists() || p.IsDead || p == witness) continue;
                if (!_inZone && !_securityHashes.Contains(p.Model.Hash)) continue;
                float d = p.Position.DistanceTo(player.Position);
                if (d < bestD) { bestD = d; best = p; }
            }
            if (best != null && (_glowPed == null || _glowA < 0.01f)) _glowRel = EdgeGlow.Bearing(player.Position, best.Position);
            _glowPed = best;
        }

        private void DrawGlow(Ped player)
        {
            bool on = _glowPed != null && _glowPed.Exists() && !_glowPed.IsDead;
            float dt = Math.Max(0f, Game.LastFrameTime);
            _glowA = Num.Clamp01(_glowA + (on ? dt : -dt) / 0.45f);
            if (_glowA <= 0.003f) return;
            if (on) _glowRel = EdgeGlow.Bearing(player.Position, _glowPed.Position);
            if (!EdgeGlow.ScreenFree()) return;
            Function.Call(Hash.SET_SCRIPT_GFX_DRAW_ORDER, 3);
            try { EdgeGlow.Draw("fx_guard_", RealTime.Ms - _clock0, _glowRel, _glowSize, _glowA * _glowOpacity); }
            finally { Function.Call(Hash.SET_SCRIPT_GFX_DRAW_ORDER, 4); }
        }

        private bool Alerted(Ped p, Ped player, int wanted, bool armed)
        {
            int type = Function.Call<int>(Hash.GET_PED_TYPE, p);
            bool cop = type == 6 || type == 27 || type == 29;      // cop, SWAT, army
            if (type == 29 && _inZone) return Sees(p, player) || Function.Call<bool>(Hash.IS_PED_IN_COMBAT, p, player);
            if (cop) return _police && wanted == 0 && armed && Sees(p, player);
            // guards, like cops: only once they've cause (a gun out where they can see it, or wanted),
            // or they're already after you; an unarmed customer at the counter alerts nobody
            if (_security && _securityHashes.Contains(p.Model.Hash))
                return (armed || wanted > 0 || _inZone) && Sees(p, player) || Function.Call<bool>(Hash.IS_PED_IN_COMBAT, p, player);

            return _peds && Function.Call<bool>(Hash.IS_PED_IN_COMBAT, p, player);
        }

        // facing the player, with a clear line of sight
        private static bool Sees(Ped p, Ped player)
        {
            Vector3 to = player.Position - p.Position;
            to.Z = 0f;
            float d = to.Length();
            bool facing = d < 0.5f || Vector3.Dot(Vector3.Normalize(to), p.ForwardVector) > 0.3f;
            return facing && Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY_IN_FRONT, p, player);
        }

        private void Draw(Ped player, int now)
        {
            if (_threats.Count == 0) return;
            float dt = Math.Max(0f, Game.LastFrameTime);
            foreach (Threat t in _threats.Values)
            {
                if (t.Ped == null || !t.Ped.Exists()) continue;
                float d = t.Ped.Position.DistanceTo(player.Position);
                float close = Num.Clamp01((_range - d) / Math.Max(1f, _range));
                bool onto = Function.Call<bool>(Hash.IS_PED_IN_COMBAT, t.Ped, player);
                t.Fill = onto ? Math.Min(1f, t.Fill + dt * 4f) : Math.Min(1f, t.Fill + dt * (1f + 2f * close) / _fillSeconds);
                t.A = Math.Min(1f, t.A + dt * 1000f / 420f);
                float rel = EdgeGlow.Bearing(player.Position, t.Ped.Position);
                PoliceLights.Arrow(rel, t.Fill, Num.Ease(t.A), Yellow);
            }
        }
    }
}
