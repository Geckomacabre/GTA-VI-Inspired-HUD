

using System;
using System.Drawing;
using GTA;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;

public static class ViSlimMeter
{
    static bool _viSlimMeterDone;           // the patcher's "already patched" marker
    static float _vmTheta, _vmSpot, _vmProg, _vmGood, _vmOff;
    static int _vmCfgAt;
    static float _vmSpotDeg, _vmSeconds;
    static bool _vmAlarm, _vmCfgRead;
    static Random _vmRnd;

    const string Dict = "vix_microgame";

    // ---- the round: GTA6Hud's own begin, plus ours ----
    public static void GTA6Hud__ViSlimBegin(Vehicle car, bool waink)
    {
        H._sjCar = car;
        H.ViSlimCar = car;
        H._sjWaink = waink;
        H._sjDx = 0f;
        H._sjPct = 0f;
        H._sjDir = -1;
        H._sjResult = 0;
        if (_vmRnd == null) _vmRnd = new Random();
        _vmTheta = 90f;
        _vmSpot = 20f + (float)_vmRnd.NextDouble() * 140f;
        _vmProg = 0f;
        _vmGood = 0f;
        _vmOff = 0f;
    }

    // 0 while it fills, 1 when it's full (open), 2 the alarm (only with SlimJimAlarm).
    public static int GTA6Hud__ViSlimStep()
    {
        float dt = Math.Min(Game.LastFrameTime, 0.1f);
        if (!_vmCfgRead) { _vmSpotDeg = 30f; _vmSeconds = 3f; }
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 1, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 2, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 24, true);
        bool pad = H.UsingPad();
        bool pushing;
        if (pad)
        {
            float rx = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 220);
            float ry = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 221);
            pushing = rx * rx + ry * ry > 0.12f;
            if (pushing)
            {
                float a = (float)(Math.Atan2(ry, rx) * 180.0 / Math.PI);       // 0 right, 90 down, 180 left
                if (a < 0f) a = rx < 0f ? 180f : 0f;                            // pushed up: the nearer end
                _vmTheta = Math.Max(0f, Math.Min(180f, a));
            }
        }
        else
        {
            float dx = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 1);
            _vmTheta = Math.Max(0f, Math.Min(180f, _vmTheta - dx * 90f));     // mouse right: toward the right end
            pushing = true;
        }
        float half = _vmSpotDeg * 0.5f;
        float d = Math.Abs(_vmTheta - _vmSpot);
        bool on = d <= half;
        _vmGood = Math.Max(0f, Math.Min(1f, 1f - (d - half) / (half * 2.5f)));
        float rate = !pushing ? 0f : (on ? 1f : 0.07f) / _vmSeconds;
        _vmProg = Math.Min(1f, _vmProg + dt * rate);
        if (on && pad) Function.Call(Hash.SET_CONTROL_SHAKE, 0, 40, 60);
        H._sjDir = -1;
        H._sjPct = _vmProg * 100f;
        if (_vmProg >= 1f) return 1;
        if (_vmAlarm && pushing && !on)
        {
            _vmOff += dt;
            if (_vmOff > 10f) return 2;
        }
        return 0;
    }

    static void Cfg(H hud)
    {
        int now = Game.GameTime;
        if (_vmCfgRead && now < _vmCfgAt && now >= _vmCfgAt - 5000) return;
        _vmCfgAt = now + 2000;
        _vmCfgRead = true;
        try
        {
            _vmSpotDeg = Math.Max(10f, Math.Min(120f, hud.Settings.GetValue("BreakIn", "SlimJimSpotDegrees", 30f)));
            _vmSeconds = Math.Max(0.5f, Math.Min(30f, hud.Settings.GetValue("BreakIn", "SlimJimSeconds", 3f)));
            _vmAlarm = hud.Settings.GetValue("BreakIn", "SlimJimAlarm", false);
        }
        catch
        {
            _vmSpotDeg = 30f;
            _vmSeconds = 3f;
            _vmAlarm = false;
        }
    }

    // ---- drawing ----
    static void Sprite(string name, float cx, float cy, float size, float rot, Color c)
    {
        float W = GTA6Hud.Lay.CanvasWidth;
        Function.Call(Hash.DRAW_SPRITE, Dict, name, cx / W, cy / 1080f, size / W, size / 1080f, rot, (int)c.R, (int)c.G, (int)c.B, (int)c.A, false);
    }

    public static void GTA6Hud__ViSlimRing(H hud)
    {
        Cfg(hud);
        float cx = GTA6Hud.Lay.CanvasWidth * 0.5f + 49f, cy = 540f + 49f;
        int result = H._sjResult;
        bool ready = Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, Dict);
        if (!ready) Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, Dict, false);
        Color edge = Color.FromArgb(255, 12, 10, 18), track = Color.FromArgb(178, 40, 38, 52);
        Color pink = Color.FromArgb(255, 212, 97, 157);   // the theme accent, off GTA VI's own sliders
        float good = result == 1 ? 1f : _vmGood;
        Color fill = Color.FromArgb(255, (int)(255 + (212 - 255) * good), (int)(255 + (97 - 255) * good), (int)(255 + (157 - 255) * good));
        if (result == 2)
        {
            double ph = ((Game.GameTime - H._sjAt) % 350) / 350.0;
            float e = (float)(0.5 - 0.5 * Math.Cos(ph * 2.0 * Math.PI));
            fill = track = Color.FromArgb((int)(255f * (0.9f - 0.55f * e)), 217, 88, 92);
        }
        if (ready)
        {
            Sprite("mg_edge", cx, cy, 128f, 180f, Color.FromArgb(40, 12, 10, 18));      // the top half, faint
            Sprite("mg_half", cx, cy, 128f, 180f, Color.FromArgb(38, 40, 38, 52));
            Sprite("mg_edge", cx, cy, 128f, 0f, edge);                                   // the bottom half, live
            Sprite("mg_half", cx, cy, 128f, 0f, track);
            float f = 180f * (result == 1 ? 1f : _vmProg);
            if (f > 0.5f)
                for (float s = 176f; s > 180f - f - 2.99f; s -= 3f)                    // from the left round the bottom
                    Sprite("mg_seg", cx, cy, 128f, Math.Max(s, 180f - f), fill);
            if (good > 0.02f) Sprite("mg_glow", cx, cy, 176f, 0f, Color.FromArgb((int)(110f * good), 255, 255, 255));   // GTA VI's glows are white
        }
        // the stick in the middle, nudged the way it points: GTA6Hud's white disc with the R (the mouse on a keyboard)
        double r = _vmTheta * Math.PI / 180.0;
        float dx = cx + (float)Math.Cos(r) * 4f, dy = cy + (float)Math.Sin(r) * 4f;
        const float disc = 26f, border = 2f;
        hud.DrawDisc(dx, dy + 2.2f, disc + 3f, Color.FromArgb(55, 0, 0, 0));
        hud.DrawDisc(dx, dy, disc, Color.FromArgb(140, 0, 0, 0));
        hud.DrawDisc(dx, dy, disc - border * 2f, Color.White);
        CustomSprite mouse = H.UsingPad() ? null : hud.GetNamedIcon("Keys/key_LMB.png");
        if (mouse != null)
        {
            float mh = 15f, mw = mh * 179f / 256f;
            mouse.Position = new PointF(H.ToSprite(dx - mw * 0.5f), H.ToSprite(dy - mh * 0.5f - 0.6f));
            mouse.Size = new SizeF(H.ToSprite(mw), H.ToSprite(mh));
            mouse.Color = Color.White;
            GTA6Hud.UiFx.Draw(mouse);
        }
        else H.ViSlimBold(hud, "R", dx, dy - 0.6f, 10.5f, Color.FromArgb(17, 17, 17));
        if (result == 2) H.ViSlimBold(hud, "ALARM TRIGGERED", cx, cy - 78f, 5.53f, Color.FromArgb(217, 88, 92));
    }
}
