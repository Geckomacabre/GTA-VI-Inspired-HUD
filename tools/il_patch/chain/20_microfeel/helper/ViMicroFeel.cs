

using System;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViMicroFeel
{
    static bool _viMicroFeelDone;   // the patcher's marker
    static float _vfIdle;           // seconds since the strip last moved
    static float _vfLast;           // the last frame's angle (pad)

    const float OffSpotRate = 0.25f, Grace = 0.12f, PadMoveDeg = 0.6f, MouseMove = 0.0005f;

    // 0 while it fills, 1 when it's full (open), 2 the alarm (only with SlimJimAlarm).
    public static int GTA6Hud__ViSlimStep()
    {
        _viMicroFeelDone = true;
        float dt = Math.Min(Game.LastFrameTime, 0.1f);
        if (!H._vmCfgRead) { H._vmSpotDeg = 30f; H._vmSeconds = 3f; }
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 1, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 2, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 24, true);
        bool pad = H.UsingPad();
        bool moved = false;
        if (pad)
        {
            float rx = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 220);
            float ry = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 221);
            if (rx * rx + ry * ry > 0.12f)
            {
                float a = (float)(Math.Atan2(ry, rx) * 180.0 / Math.PI);       // 0 right, 90 down, 180 left
                if (a < 0f) a = rx < 0f ? 180f : 0f;                            // pushed up: the nearer end
                H._vmTheta = Math.Max(0f, Math.Min(180f, a));
                moved = Math.Abs(H._vmTheta - _vfLast) > PadMoveDeg;
            }
            _vfLast = H._vmTheta;
        }
        else
        {
            float dx = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 1);
            float before = H._vmTheta;
            H._vmTheta = Math.Max(0f, Math.Min(180f, H._vmTheta - dx * 90f));   // mouse right: toward the right end
            moved = Math.Abs(dx) > MouseMove && H._vmTheta != before;
            _vfLast = H._vmTheta;
        }
        _vfIdle = moved ? 0f : _vfIdle + dt;
        bool working = _vfIdle < Grace;

        float half = H._vmSpotDeg * 0.5f;
        float d = Math.Abs(H._vmTheta - H._vmSpot);
        bool on = d <= half;
        H._vmGood = Math.Max(0f, Math.Min(1f, 1f - (d - half) / (half * 2.5f)));
        float rate = !working ? 0f : (on ? 1f : OffSpotRate) / H._vmSeconds;
        H._vmProg = Math.Min(1f, H._vmProg + dt * rate);
        if (on && working && pad) Function.Call(Hash.SET_CONTROL_SHAKE, 0, 40, 60);
        H._sjDir = -1;
        H._sjPct = H._vmProg * 100f;
        if (H._vmProg >= 1f) return 1;
        if (H._vmAlarm && working && !on)
        {
            H._vmOff += dt;
            if (H._vmOff > 10f) return 2;
        }
        return 0;
    }
}
