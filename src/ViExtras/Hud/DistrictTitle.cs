using System;
using System.Collections.Generic;
using System.Drawing;
using GTA;
using GTA.Math;
using GTA.Native;

namespace ViExtras
{

    public sealed class DistrictTitle : Script
    {
        private const float CapPx = 21f, CapTop = 134f, Spacing = 0.25f;
        private static readonly Color Text = Color.FromArgb(236, 210, 224);
        private static readonly Color Shadow = Color.FromArgb(200, 96, 170);

        private const int DelayMs = 200, FadeInMs = 200, FadeOutMs = 200;

        private bool _on;
        private long _onAt;   // [Switches] DistrictTitle read again each second (HUD OPTIONS takes at once)
        private readonly int _holdMs, _repeatMs;
        private bool _broken;
        private string _zone, _pending, _showing;
        private long _pendingAt, _showAt, _nextLook;
        private readonly Dictionary<string, long> _shownAt = new Dictionary<string, long>();

        public DistrictTitle()
        {
            Paths.Init(this);
            _on = Config.Get("DistrictTitle", "Enabled", true);
            _holdMs = (int)(1000f * Math.Max(1f, Config.Get("DistrictTitle", "ShowSeconds", 3.5f)));
            _repeatMs = (int)(60000f * Math.Max(0f, Config.Get("DistrictTitle", "RepeatMinutes", 5f)));
            Tick += OnTick;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_broken || !GameReady.Now) return;
            if (RealTime.Ms >= _onAt) { _onAt = RealTime.Ms + 1000; _on = Config.Get("DistrictTitle", "Enabled", true); }
            if (!_on) { _showing = null; return; }
            try
            {
                long now = RealTime.Ms;
                Ped me = Game.Player.Character;
                if (me == null || !me.Exists() || me.IsDead) { _showing = null; return; }
                if (now >= _nextLook)
                {
                    _nextLook = now + 500;
                    Vector3 p = me.Position;
                    string label = Function.Call<string>(Hash.GET_NAME_OF_ZONE, p.X, p.Y, p.Z);
                    string name = string.IsNullOrEmpty(label) ? null : Game.GetLocalizedString(label);
                    if (string.IsNullOrEmpty(name) || name == "NULL") name = null;
                    if (name != _zone)
                    {
                        // a change after the first read: it shows once you've stayed 2 s
                        if (_zone != null && name != null) { _pending = name; _pendingAt = now + 2000; }
                        else _pending = null;
                        _zone = name;
                    }
                    if (_pending != null && now >= _pendingAt)
                    {
                        if (_pending == _zone && !Recently(_pending, now)) { _showing = _pending.ToUpperInvariant(); _showAt = now; _shownAt[_pending] = now; }
                        _pending = null;
                    }
                }
                if (_showing == null) return;
                long t = now - _showAt - DelayMs;
                if (t < 0) return;
                if (t > FadeInMs + _holdMs + FadeOutMs) { _showing = null; return; }
                if (Hidden()) return;
                float a = t < FadeInMs ? t / (float)FadeInMs : t > FadeInMs + _holdMs ? 1f - (t - FadeInMs - _holdMs) / (float)FadeOutMs : 1f;
                Draw(_showing, Num.Clamp01(a), t);
            }
            catch (Exception ex)
            {
                Log.Write("DistrictTitle", ex.ToString());
                _broken = true;
            }
        }

        private bool Recently(string name, long now) =>
            _shownAt.TryGetValue(name, out long at) && now - at < _repeatMs;

        private static bool Hidden()
        {
            if (HudBridge.Paused || ScreenCover.Covered || HudBridge.Busy || HudBridge.HudMenuOpen || HudBridge.Gta6HudUiOpen || HudBridge.Gta6HudPanelsHeld) return true;
            if (CrashCam.IsPlaying || Binoculars.IsActive || RadioWheel.IsOpen) return true;
            if (Function.Call<bool>(Hash.IS_HUD_HIDDEN) || !Function.Call<bool>(Hash.IS_SCREEN_FADED_IN)) return true;
            if (Function.Call<bool>(Hash.IS_CUTSCENE_ACTIVE)) return true;
            return false;
        }

        private static void Draw(string name, float a, long t)
        {
            float size = CapPx / Math.Max(0.1f, TextKit.CapHeight(TextFace.Body, 100f) / 100f);
            float top = CapTop - (TextKit.Baseline(TextFace.Body, size) - TextKit.CapHeight(TextFace.Body, size));
            float cx = Canvas.W * 0.5f;
            // the glow: strongest as it comes in, then down to a soft shadow (GTA VI's fades out after the fade-in)
            float glow = t < FadeInMs + 700 ? 1f - 0.5f * Num.Clamp01((t - FadeInMs) / 700f) : 0.5f;
            Color sh = Color.FromArgb((int)(150 * a * glow), Shadow);
            TextKit.Draw(name, TextFace.Body, size, cx + 2f, top + 2f, sh, TextAlign.Center, false, Spacing);
            TextKit.Draw(name, TextFace.Body, size, cx - 1f, top + 1f, Color.FromArgb((int)(90 * a * glow), Shadow), TextAlign.Center, false, Spacing);
            TextKit.Draw(name, TextFace.Body, size, cx, top, Color.FromArgb((int)(255 * a), Text), TextAlign.Center, false, Spacing);
        }
    }
}
