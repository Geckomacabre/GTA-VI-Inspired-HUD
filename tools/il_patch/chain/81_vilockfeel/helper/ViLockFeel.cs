

using System;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViLockFeel
{
    public static bool _viLockFeelDone;

    // ---- settings (read when GTA6Hud's settings object changes) ----
    static ScriptSettings _lfFrom;
    static bool _lfRead, _lfReason, _lfStick;
    static float _lfGain, _lfKey, _lfKeyMax, _lfRamp, _lfEvery, _lfJumpMin, _lfJumpMax, _lfGlide;

    // ---- the cloner's state ----
    static float _lfVx, _lfVy;       // the mouse's virtual stick
    static float _lfKeyFor;          // how long A / D have been held
    static float _lfTarget;          // where the spot is gliding to
    static bool _lfGliding;
    static int _lfLastNow;           // the last frame the ring ran: a new attempt starts clean

    static float LfF(ScriptSettings s, string sec, string key, float def, float lo, float hi)
    {
        float v = def;
        try { if (s != null) v = s.GetValue(sec, key, def); } catch { }
        if (float.IsNaN(v) || v < lo || v > hi) v = def;
        return v;
    }

    static bool LfB(ScriptSettings s, string sec, string key, bool def)
    {
        bool v = def;
        try { if (s != null) v = s.GetValue(sec, key, def); } catch { }
        return v;
    }

    static void LfCfg()
    {
        ScriptSettings s = null;
        try { if (H._viTgHud != null) s = H._viTgHud.Settings; } catch { }
        if (_lfRead && s == _lfFrom) return;
        _lfRead = true;
        _lfFrom = s;
        _lfReason = LfB(s, "SlimJim", "GreyedReason", true);
        _lfStick = LfB(s, "KeyCloner", "MouseStick", true);
        _lfGain = LfF(s, "KeyCloner", "MouseGain", 3f, 0.1f, 50f);
        _lfKey = LfF(s, "KeyCloner", "KeySpeed", 90f, 10f, 1000f);
        _lfKeyMax = LfF(s, "KeyCloner", "KeySpeedMax", 240f, 10f, 1000f);
        if (_lfKeyMax < _lfKey) _lfKeyMax = _lfKey;
        _lfRamp = LfF(s, "KeyCloner", "KeyRampSeconds", 0.4f, 0f, 5f);
        _lfEvery = LfF(s, "KeyCloner", "SpotEverySeconds", 3.5f, 0.5f, 30f);
        _lfJumpMin = LfF(s, "KeyCloner", "SpotJumpMin", 40f, 0f, 180f);
        _lfJumpMax = LfF(s, "KeyCloner", "SpotJumpMax", 100f, 0f, 180f);
        if (_lfJumpMax < _lfJumpMin) _lfJumpMax = _lfJumpMin;
        _lfGlide = LfF(s, "KeyCloner", "SpotGlide", 120f, 10f, 5000f);
    }

    // ================================================================ P6: the greyed SLIM JIM says why

    public static void ViCore__DrawEntryChoiceCore(H hud, Vehicle car, float offset, string text, string iconFile, string glyph, string key, bool enabled) { }

    public static void GTA6Hud__DrawEntryChoiceCore(H hud, Vehicle car, float offset, string text, string iconFile, string glyph, string key, bool enabled)
    {
        _viLockFeelDone = true;
        if (!enabled && text == "SLIM JIM")
        {
            try
            {
                LfCfg();
                if (_lfReason)
                {
                    if (!hud.HasSlimJim) text = "NEEDS SLIM JIM";
                    else if (car != null && car.Exists() && H.ViCloneElectronic(hud, car)) text = "ELECTRONIC LOCK";
                }
            }
            catch { }
        }
        ViCore__DrawEntryChoiceCore(hud, car, offset, text, iconFile, glyph, key, enabled);
    }

    // ================================================================ B16: the key cloner ring (0..360 degrees, clockwise)

    public static bool GTA6Hud__RfCloneStep(int now)
    {
        _viLockFeelDone = true;
        float dt = Math.Min(Game.LastFrameTime, 0.1f);
        if (now - _lfLastNow > 500 || now < _lfLastNow)
        {
            _lfVx = 0f;
            _lfVy = 0f;
            _lfKeyFor = 0f;
            _lfGliding = false;
        }
        _lfLastNow = now;
        H.ViRingLock();
        H.ViKeysCfg();
        LfCfg();
        bool pad = H.UsingPad();
        bool moved = false;
        H._kfHeld = false;
        if (pad)
        {
            float x = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 220);
            float y = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 221);
            if (x * x + y * y > 0.12f)
            {
                H._kfHeld = true;
                H._kfDeg = H.RfWrap((float)(Math.Atan2(x, -y) * 180.0 / Math.PI));
                moved = Math.Abs(H.SdDiff(H._kfDeg, H._kfLast)) > 0.6f;
            }
            _lfVx = 0f;
            _lfVy = 0f;
        }
        else
        {
            float d = 0f;
            if (H._vkKcMouse)
            {
                float mx = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 1);
                if (_lfStick)
                {
                    float my = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 2);
                    if (mx != 0f || my != 0f)
                    {
                        // the stick starts where the ring point is, so taking the mouse up doesn't jump it
                        if (_lfVx * _lfVx + _lfVy * _lfVy < 0.0001f)
                        {
                            double a = H._kfDeg * Math.PI / 180.0;
                            _lfVx = (float)Math.Sin(a) * 0.5f;
                            _lfVy = -(float)Math.Cos(a) * 0.5f;
                        }
                        _lfVx += mx * _lfGain;
                        _lfVy += my * _lfGain;
                        float len = (float)Math.Sqrt(_lfVx * _lfVx + _lfVy * _lfVy);
                        if (len > 1f) { _lfVx /= len; _lfVy /= len; len = 1f; }
                        if (len > 0.3f)
                        {
                            float deg = H.RfWrap((float)(Math.Atan2(_lfVx, -_lfVy) * 180.0 / Math.PI));
                            d += H.SdDiff(deg, H._kfDeg);
                        }
                    }
                }
                else
                {
                    d += mx * 180f;
                }
            }
            bool l = Game.IsKeyPressed(H._vkKcL), r = Game.IsKeyPressed(H._vkKcR);
            if (l != r)
            {
                _lfKeyFor += dt;
                float k = _lfRamp <= 0f ? 1f : Math.Min(1f, Math.Max(0f, (_lfKeyFor - _lfRamp) / Math.Max(0.2f, _lfRamp)));
                float speed = _lfKey + (_lfKeyMax - _lfKey) * k;
                d += (r ? speed : -speed) * dt;
                _lfVx = 0f;   // keys moved it: the mouse stick picks up from the new point
                _lfVy = 0f;
            }
            else
            {
                _lfKeyFor = 0f;
            }
            H._kfDeg = H.RfWrap(H._kfDeg + d);
            moved = Math.Abs(d) > 0.0005f;
            H._kfHeld = l || r || Game.IsKeyPressed(H._vkKcOk) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 24);
        }
        H._kfLast = H._kfDeg;
        H._kfIdle = moved ? 0f : H._kfIdle + dt;

        // the spot: glides to its target
        if (_lfGliding)
        {
            float diff = H.SdDiff(_lfTarget, H._kfSpot);
            float step = _lfGlide * dt;
            if (Math.Abs(diff) <= step) { H._kfSpot = H.RfWrap(_lfTarget); _lfGliding = false; }
            else H._kfSpot = H.RfWrap(H._kfSpot + (diff > 0f ? step : -step));
        }
        H._kfOn = Math.Abs(H.SdDiff(H._kfDeg, H._kfSpot)) <= 20f;
        if (!H._kfOn && now >= H._kfMoveAt)
        {
            if (H._kcRng == null) H._kcRng = new Random();
            if (_lfJumpMin <= 0f)
            {
                // the old rule: anywhere at least 90 degrees from you and 60 from where it was, at once
                float spot = H._kfSpot;
                for (int i = 0; i < 20; i++)
                {
                    spot = (float)H._kcRng.NextDouble() * 360f;
                    if (Math.Abs(H.SdDiff(spot, H._kfDeg)) >= 90f && Math.Abs(H.SdDiff(spot, H._kfSpot)) >= 60f) break;
                }
                H._kfSpot = spot;
                _lfGliding = false;
                H._kfMoveAt = now + 2500 + H._kcRng.Next(1000);
            }
            else
            {
                float jump = _lfJumpMin + (float)H._kcRng.NextDouble() * (_lfJumpMax - _lfJumpMin);
                // away from the ring point when it's close, else either way
                float side = H._kcRng.Next(2) == 0 ? -1f : 1f;
                float away = H.SdDiff(H._kfSpot, H._kfDeg);
                if (Math.Abs(away) < 60f) side = away >= 0f ? 1f : -1f;
                _lfTarget = H.RfWrap(H._kfSpot + side * jump);
                _lfGliding = true;
                H._kfMoveAt = now + (int)(_lfEvery * 1000f) + H._kcRng.Next(1000);
            }
            H._kfDrain = H._kfProg > 0f;
        }
        if (H._kfDrain)
        {
            H._kfProg = Math.Max(0f, H._kfProg - dt / 0.25f);
            if (H._kfProg <= 0f) H._kfDrain = false;
            return false;
        }
        if (H._kfOn)
        {
            if (H._kfIdle < 0.12f || H._kfHeld) H._kfProg = Math.Min(1f, H._kfProg + dt * (2f / 3f));
            H._kfMoveAt = Math.Max(H._kfMoveAt, now + 600);
            if (pad) Function.Call(Hash.SET_CONTROL_SHAKE, 0, 40, 60);
        }
        else if (H._kfIdle < 0.12f)
        {
            H._kfProg = Math.Min(1f, H._kfProg + dt * 0.11f);
        }
        return H._kfProg >= 1f;
    }
}
