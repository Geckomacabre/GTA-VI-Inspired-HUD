

using System;
using System.Collections.Generic;
using System.Drawing;
using GTA;
using GTA.Math;
using GTA.Native;
using ViExtras.NpcMemory;

namespace ViExtras
{
    public class OverheadMarkers : Script
    {
        private const string Tag = "OverheadMarkers";
        private const float Lift = 0.45f, Size = 22f;
        private const int ScanMs = 400, MaxMarks = 12;
        private static readonly Color PoliceBlue = Color.FromArgb(255, 64, 118, 255);   // PoliceLights' blue
        private static readonly Color Yellow = Color.FromArgb(255, 237, 229, 65);      // the HUD's yellow (VehicleControls)
        internal static readonly string[] SecurityModels =
        {
            "s_m_m_security_01", "s_m_m_armoured_01", "s_m_m_armoured_02", "mp_s_m_armoured_01",
            "s_m_m_highsec_01", "s_m_m_highsec_02", "s_m_m_highsec_03", "s_m_m_highsec_04", "s_m_y_doorman_01",
        };

        private readonly bool _on, _police, _security, _callers;
        private readonly float _range;
        private readonly HashSet<int> _securityHashes = new HashSet<int>();
        private readonly List<Mark> _marks = new List<Mark>();
        private int _scanAt;

        private struct Mark
        {
            public Ped Ped;
            public string Art;
            public Color Color;
        }

        public OverheadMarkers()
        {
            Paths.Init(this);
            _on = Config.Get(Config.Switches, "OverheadMarkers", true);

            _police = Config.Get("OverheadMarkers", "Police", false);
            _security = Config.Get("OverheadMarkers", "Security", false);
            _callers = Config.Get("OverheadMarkers", "Callers", false);
            _range = Config.Get("OverheadMarkers", "Range", 45f);
            if (!_on) return;
            foreach (string m in SecurityModels) _securityHashes.Add(Game.GenerateHash(m));
            Tick += OnTick;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!GameReady.Now) return;
            try
            {
                if (HudBridge.Paused || ScreenCover.Covered || HudBridge.UiInTheWay) return;
                Ped player = Game.Player.Character;
                if (player == null || !player.Exists() || player.IsDead) { _marks.Clear(); return; }
                int now = Game.GameTime;
                if (now >= _scanAt || now < _scanAt - ScanMs * 4)
                {
                    _scanAt = now + ScanMs;
                    Scan(player);
                }
                Draw(player);
            }
            catch (Exception ex)
            {
                Log.Write(Tag, "off for this session: " + ex.Message);
                Tick -= OnTick;
            }
        }

        private void Scan(Ped player)
        {
            _marks.Clear();
            int wanted = Game.Player.WantedLevel;
            bool armed = Function.Call<bool>(Hash.IS_PED_ARMED, player, 4);
            Ped witness = _callers ? Witness.CurrentPed : null;
            if (witness != null && witness.Exists() && !witness.IsDead)
                _marks.Add(new Mark { Ped = witness, Art = "ovh_attention", Color = Yellow });
            Vector3 me = player.Position;
            foreach (Ped p in World.GetNearbyPeds(player, _range))
            {
                if (_marks.Count >= MaxMarks) break;
                if (p == null || !p.Exists() || p.IsDead || p == witness || p.IsInVehicle()) continue;
                int type = Function.Call<int>(Hash.GET_PED_TYPE, p);
                bool cop = type == 6 || type == 27 || type == 29;     // cop, SWAT, army
                if (cop)
                {
                    if (_police && wanted > 0) _marks.Add(new Mark { Ped = p, Art = "ovh_law", Color = PoliceBlue });
                    continue;
                }
                if (_security && (armed || wanted > 0) && _securityHashes.Contains(p.Model.Hash))
                {
                    _marks.Add(new Mark { Ped = p, Art = "ovh_enemy", Color = Yellow });
                    continue;
                }
                if (_callers && p.Position.DistanceTo(me) < 30f && Function.Call<bool>(Hash.IS_PED_RUNNING_MOBILE_PHONE_TASK, p)
                    && (Function.Call<bool>(Hash.IS_PED_FLEEING, p) || Function.Call<bool>(Hash.IS_PED_IN_COMBAT, p, player)
                        || Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY, p, player, 17) && (armed || wanted > 0)))
                    _marks.Add(new Mark { Ped = p, Art = "ovh_attention", Color = Yellow });
            }
        }

        private void Draw(Ped player)
        {
            Vector3 cam = GameplayCamera.Position;
            foreach (Mark m in _marks)
            {
                if (!m.Ped.Exists() || m.Ped.IsDead) continue;
                Art.Entry art = Art.Get(m.Art);
                if (art == null) return;
                Vector3 head = m.Ped.Bones[Bone.SkelHead].Position + new Vector3(0f, 0f, Lift);
                float d = head.DistanceTo(cam);
                if (d > _range + 5f) continue;
                if (!Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY, player, m.Ped, 17)) continue;
                var p = GTA.UI.Screen.WorldToScreen(head, true);
                if (p.X <= 0f && p.Y <= 0f) continue;
                float fade = Num.Clamp((_range + 5f - d) / 10f, 0f, 1f);
                Canvas.Image(art.Path, Canvas.FromScreen(p.X * 1.5f), p.Y * 1.5f, Size, Size, Canvas.Alpha(m.Color, fade), centered: true);
            }
        }
    }
}
