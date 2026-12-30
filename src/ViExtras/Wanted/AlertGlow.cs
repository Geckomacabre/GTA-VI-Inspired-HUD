using System;
using GTA;
using GTA.Math;
using GTA.Native;
using ViExtras.NpcMemory;

namespace ViExtras
{

    public sealed class AlertGlow : Script
    {
        private const int ScanMs = 300;
        private const float FadeSeconds = 0.45f;

        private readonly bool _on;
        private readonly float _far, _near, _alertRange, _size, _opacity;
        private long _nextScan;
        private bool _broken;
        // what each glow is fading to, how far it has got, and where it comes from (degrees, 0 ahead, + left)
        private float _alertT, _farT, _nearT, _alertA, _farA, _nearA;
        private float _alertRel, _copRel;
        private Entity _alertFrom, _copFrom;
        private readonly long _clock0 = RealTime.Ms;

        public AlertGlow()
        {
            Paths.Init(this);
            const string S = "AlertGlow";
            _on = Config.Get(S, "Enabled", true) && EdgeGlow.Have("fx_alert_");
            _far = Math.Max(20f, Config.Get(S, "FarDistance", 220f));
            _near = Num.Clamp(Config.Get(S, "NearDistance", 50f), 1f, _far - 1f);
            _alertRange = Math.Max(_far, Config.Get(S, "AlertRange", 450f));
            _size = Num.Clamp(Config.Get(S, "Size", 380f), 40f, 1200f);
            _opacity = Num.Clamp01(Config.Get(S, "Opacity", 0.8f));
            if (!_on) return;
            Tick += OnTick;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_broken || !GameReady.Now) return;
            try
            {
                long now = RealTime.Ms;
                if (now >= _nextScan)
                {
                    _nextScan = now + ScanMs;
                    Scan();
                }
                float dt = Math.Max(0f, Game.LastFrameTime);
                // the police lights take over once a siren's close enough for them
                float hand = PoliceLights.Showing ? 0f : 1f;
                float step = dt / FadeSeconds;
                _alertA = Toward(_alertA, _alertT * hand, step);
                _farA = Toward(_farA, _farT * hand, step);
                _nearA = Toward(_nearA, _nearT * hand, step);
                if (_alertA + _farA + _nearA <= 0.003f) return;
                if (!EdgeGlow.ScreenFree()) return;
                Ped me = Game.Player.Character;
                if (me == null || !me.Exists()) return;
                Vector3 p = me.Position;
                // the bearing follows the camera every frame; the source is picked every scan
                if (_alertFrom != null && _alertFrom.Exists()) _alertRel = EdgeGlow.Bearing(p, _alertFrom.Position);
                if (_copFrom != null && _copFrom.Exists()) _copRel = EdgeGlow.Bearing(p, _copFrom.Position);
                long ms = now - _clock0;
                Function.Call(Hash.SET_SCRIPT_GFX_DRAW_ORDER, 3);   // under the HUD, as the police lights
                try
                {
                    EdgeGlow.Draw("fx_alert_", ms, _alertRel, _size, _alertA * _opacity);
                    EdgeGlow.Draw("fx_far_", ms, _copRel, _size, _farA * _opacity);
                    EdgeGlow.Draw("fx_near_", ms, _copRel, _size * 1.15f, _nearA * _opacity);
                }
                finally { Function.Call(Hash.SET_SCRIPT_GFX_DRAW_ORDER, 4); }
            }
            catch (Exception ex)
            {
                Log.Write("AlertGlow", "off for this session: " + ex.Message);
                _broken = true;
            }
        }

        private static float Toward(float a, float b, float step) => a + Math.Sign(b - a) * Math.Min(Math.Abs(b - a), step);

        private void Scan()
        {
            _alertT = _farT = _nearT = 0f;
            Ped me = Game.Player.Character;
            if (me == null || !me.Exists() || me.IsDead) return;
            Vector3 p = me.Position;
            int wanted = Game.Player.WantedLevel;

            // a witness on the phone to the police
            Ped witness = Witness.CurrentPed;
            if (witness != null && witness.Exists() && !witness.IsDead && witness.Position.DistanceTo(p) <= _alertRange)
            {
                _alertFrom = witness;
                _alertT = 1f;
            }
            if (wanted <= 0) return;

            // the nearest cop: on foot, or at the wheel
            Ped cop = null;
            float best = float.MaxValue;
            foreach (Ped c in World.GetNearbyPeds(me, _alertRange))
            {
                if (c == null || !c.Exists() || c.IsDead) continue;
                int type = Function.Call<int>(Hash.GET_PED_TYPE, c);
                if (type != 6 && type != 27) continue;
                // a helicopter's crew is the helicopter's glow (HeliLights), not this one
                Vehicle v = c.CurrentVehicle;
                if (v != null && v.Exists() && v.Model.IsHelicopter) continue;
                float d = c.Position.DistanceTo(p);
                if (d < best) { best = d; cop = c; }
            }
            if (cop == null) return;
            if (best <= _far)
            {
                if (_copFrom == null || _farA + _nearA < 0.01f) _copRel = EdgeGlow.Bearing(p, cop.Position);   // appears where they are
                _copFrom = cop;
                float close = Num.Clamp01((_far - best) / (_far - _near));
                _nearT = Num.Clamp01((close - 0.5f) * 2f);
                _farT = Math.Min(1f, close * 2f) * (1f - _nearT);
                if (_farT < 0.15f && _nearT <= 0f) _farT = 0.15f;   // on their way: a faint glow from FarDistance in
                return;
            }
            // the cops responding, not on you yet (stars hollow): the call going out, toward the nearest
            if (_alertT <= 0f && WantedStars.State == "hollow")
            {
                if (_alertA < 0.01f) _alertRel = EdgeGlow.Bearing(p, cop.Position);
                _alertFrom = cop;
                _alertT = 1f;
            }
        }
    }
}
