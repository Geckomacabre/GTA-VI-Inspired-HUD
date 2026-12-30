using System;
using System.Drawing;
using GTA;
using GTA.Native;

namespace ViExtras
{

    public sealed class WeaponFlash : Script
    {
        private const float NameCap = 20f, NameTop = 598f, KindCap = 12f, KindTop = 628f;
        private const int FadeInMs = 120, HoldMs = 800, FadeOutMs = 200;
        private static readonly Color Name = Color.FromArgb(255, 255, 255);
        private static readonly Color Kind = Color.FromArgb(204, 204, 209);

        private readonly bool _on;
        private bool _broken, _seen;
        private uint _last;
        private long _uiAt = -100000, _showAt;
        private string _name, _kind;

        public WeaponFlash()
        {
            Paths.Init(this);
            _on = Config.Get("Notes", "WeaponFlash", false);
            Tick += OnTick;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!_on || _broken || !GameReady.Now) return;
            try
            {
                long now = RealTime.Ms;
                Ped me = Game.Player.Character;
                if (me == null || !me.Exists() || me.IsDead) { _seen = false; _name = null; return; }
                if (HudBridge.Gta6HudUiOpen) _uiAt = now;
                Weapon w = me.Weapons.Current;
                uint hash = w == null ? 0u : (uint)w.Hash;
                if (!_seen) { _seen = true; _last = hash; }
                else if (hash != _last)
                {
                    _last = hash;
                    _name = null;
                    if (w != null && w.Hash != WeaponHash.Unarmed && !me.IsInVehicle() && now - _uiAt > 400)
                    {
                        string n = w.LocalizedName;
                        if (!string.IsNullOrEmpty(n) && n != "NULL")
                        {
                            _name = n.ToUpperInvariant();
                            _kind = Tr.T(KindOf(w));
                            _showAt = now;
                        }
                    }
                }
                if (_name == null) return;
                long t = now - _showAt;
                if (t > FadeInMs + HoldMs + FadeOutMs) { _name = null; return; }
                if (Hidden() || me.IsInVehicle()) return;
                float a = t < FadeInMs ? t / (float)FadeInMs : t > FadeInMs + HoldMs ? 1f - (t - FadeInMs - HoldMs) / (float)FadeOutMs : 1f;
                Draw(_name, _kind, Num.Clamp01(a));
            }
            catch (Exception ex)
            {
                Log.Write("WeaponFlash", ex.ToString());
                _broken = true;
            }
        }

        private static string KindOf(Weapon w)
        {
            switch (w.Group)
            {
                case WeaponGroup.Pistol:
                case WeaponGroup.Stungun:
                    return "SIDEARM";
                case WeaponGroup.Melee:
                    return "MELEE";
                case WeaponGroup.Thrown:
                    return "THROWABLE";
                case WeaponGroup.PetrolCan:
                case WeaponGroup.FireExtinguisher:
                case WeaponGroup.Parachute:
                case WeaponGroup.DigiScanner:
                case WeaponGroup.NightVision:
                    return "EQUIPMENT";
                default:
                    return "LONGARM";
            }
        }

        private static bool Hidden()
        {
            if (HudBridge.Paused || ScreenCover.Covered || HudBridge.Busy || HudBridge.HudMenuOpen || HudBridge.Gta6HudUiOpen || HudBridge.Gta6HudPanelsHeld) return true;
            if (CrashCam.IsPlaying || Binoculars.IsActive || RadioWheel.IsOpen) return true;
            if (Function.Call<bool>(Hash.IS_HUD_HIDDEN) || !Function.Call<bool>(Hash.IS_SCREEN_FADED_IN)) return true;
            if (Function.Call<bool>(Hash.IS_CUTSCENE_ACTIVE)) return true;
            return false;
        }

        private static void Draw(string name, string kind, float a)
        {
            float cx = Canvas.W * 0.5f;
            Line(name, TextFace.Display, NameCap, NameTop, cx, Name, a);
            if (!string.IsNullOrEmpty(kind)) Line(kind, TextFace.Body, KindCap, KindTop, cx, Kind, a);
        }

        private static void Line(string s, TextFace face, float cap, float capTop, float cx, Color c, float a)
        {
            float size = cap / Math.Max(0.1f, TextKit.CapHeight(face, 100f) / 100f);
            float top = capTop - (TextKit.Baseline(face, size) - TextKit.CapHeight(face, size));
            TextKit.Draw(s, face, size, cx + 1.5f, top + 1.5f, Color.FromArgb((int)(150 * a), 0, 0, 0), TextAlign.Center, false, 0f);
            TextKit.Draw(s, face, size, cx, top, Color.FromArgb((int)(255 * a), c), TextAlign.Center, false, 0f);
        }
    }
}
