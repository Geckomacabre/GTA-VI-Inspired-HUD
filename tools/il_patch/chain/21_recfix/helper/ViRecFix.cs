

using System;
using System.Drawing;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;

public static class ViRecFix
{
    static bool _viRecFixDone;      // the patcher's marker
    // the slim jim
    static float _rfIdle;           // seconds since the strip last moved
    static float _rfLast;           // the last frame's angle (pad)
    static float _rfSliver;         // the white sliver off the spot, 0..1 of the half
    static bool _rfOn;              // the stick is on the spot
    // the key cloner
    static float _kfDeg;            // the stick's angle, 0 at 12 o'clock, clockwise
    static float _kfSpot;           // the spot's middle, same measure
    static float _kfProg;           // 0..1 of the ring
    static float _kfIdle, _kfLast;
    static bool _kfOn, _kfDrain, _kfHeld;   // _kfHeld: the pad's stick pushed this frame
    static int _kfMoveAt;           // Game.GameTime the spot moves next

    const float SlimFill = 0.35f, SlimDrain = 0.30f, SliverMax = 0.10f, SliverUp = 0.8f, SliverFall = 0.15f;
    const float Grace = 0.12f, PadMoveDeg = 0.6f, MouseMove = 0.0005f;
    const float CloneSpotDeg = 40f, CloneOn = 1f / 1.5f, CloneOff = 0.11f, CloneDropTime = 0.25f;

    // ---- the slim jim -----------------------------------------------------------------------------------------------

    // 0 while it fills, 1 when it's full (open), 2 the alarm (only with SlimJimAlarm).
    public static int GTA6Hud__ViSlimStep()
    {
        _viRecFixDone = true;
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
                moved = Math.Abs(H._vmTheta - _rfLast) > PadMoveDeg;
            }
            _rfLast = H._vmTheta;
        }
        else
        {
            float dx = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 1);
            float before = H._vmTheta;
            H._vmTheta = Math.Max(0f, Math.Min(180f, H._vmTheta - dx * 90f));   // mouse right: toward the right end
            moved = Math.Abs(dx) > MouseMove && H._vmTheta != before;
            _rfLast = H._vmTheta;
        }
        _rfIdle = moved ? 0f : _rfIdle + dt;
        bool working = _rfIdle < Grace;

        float half = H._vmSpotDeg * 0.5f;
        float d = Math.Abs(H._vmTheta - H._vmSpot);
        _rfOn = d <= half;
        H._vmGood = _rfOn ? 1f : 0f;
        if (_rfOn)
        {
            // on the spot it fills only while you're working the stick; held still there it neither fills nor
            // drains (the round starts with the stick at 90, which can be on the spot: nothing happens untouched)
            if (working) H._vmProg = Math.Min(1f, H._vmProg + dt / SlimFill);
            _rfSliver = 0f;
            if (pad) Function.Call(Hash.SET_CONTROL_SHAKE, 0, 40, 60);
        }
        else
        {
            H._vmProg = Math.Max(0f, H._vmProg - dt / SlimDrain);
            float near = Math.Max(0f, Math.Min(1f, 1f - (d - half) / (half * 2.5f)));
            if (working) _rfSliver = Math.Min(SliverMax * (0.4f + 0.6f * near), _rfSliver + dt * SliverUp);
            else _rfSliver = Math.Max(0f, _rfSliver - dt * SliverMax / SliverFall);
        }
        H._sjDir = -1;
        H._sjPct = H._vmProg * 100f;
        if (H._vmProg >= 1f) return 1;
        if (H._vmAlarm && working && !_rfOn)
        {
            H._vmOff += dt;
            if (H._vmOff > 10f) return 2;
        }
        return 0;
    }

    public static void GTA6Hud__ViSlimRing(H hud)
    {
        H.Cfg(hud);
        float cx = GTA6Hud.Lay.CanvasWidth * 0.5f + 49f, cy = 589f;
        int result = H._sjResult;
        bool ready = Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vix_microgame");
        if (!ready) Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, "vix_microgame", false);
        Color edge = H.get_SdEdge(), track = H.get_SdTrack(), pink = H.get_SdPink();   // step 06's colours (getters without a property)
        Color fill = result == 1 || _rfOn ? pink : Color.White;
        float glow = 0f;
        if (result == 1)
        {
            // the end: white, fading back to pink over 0.45 s (12-02 1:55.27 on)
            float t = Math.Min(1f, (Game.GameTime - H._sjAt) / 450f);
            fill = H.SdLerp(Color.White, pink, t);
            glow = 1f - t;
        }
        if (result == 2)
        {
            double ph = ((Game.GameTime - H._sjAt) % 350) / 350.0;
            float e = (float)(0.5 - 0.5 * Math.Cos(ph * 2.0 * Math.PI));
            fill = track = Color.FromArgb((int)(255f * (0.9f - 0.55f * e)), 217, 88, 92);
        }
        if (ready)
        {
            H.SdSprite("mg_edge", cx, cy, 128f, 180f, Color.FromArgb(40, edge.R, edge.G, edge.B));   // the top half, faint
            H.SdSprite("mg_half", cx, cy, 128f, 180f, Color.FromArgb(38, 133, 107, 121));
            H.SdSprite("mg_edge", cx, cy, 128f, 0f, edge);                                           // the bottom half, live
            H.SdSprite("mg_half", cx, cy, 128f, 0f, track);
            float prog = result == 1 ? 1f : H._vmProg;
            // from the right end round the bottom: mg_seg at r covers r..r+3 degrees clockwise from 3 o'clock
            RfArc(cx, cy, 0f, 180f * prog, fill);
            if (result == 0 && !_rfOn && _rfSliver > 0.004f)
                RfArc(cx, cy, 180f * prog, 180f * Math.Min(1f, prog + _rfSliver), Color.White);
            if (_rfOn && result == 0) H.SdSprite("mg_glow", cx, cy, 176f, 0f, Color.FromArgb(90, 255, 255, 255));
            if (glow > 0.02f) H.SdSprite("mg_glow", cx, cy, 176f, 0f, Color.FromArgb((int)(200f * glow), 255, 255, 255));
        }
        RfDisc(hud, cx, cy, H._vmTheta, (_rfOn && result == 0) || result == 1 ? pink : Color.White, "R");
        if (result == 2) H.ViSlimBold(hud, "ALARM TRIGGERED", cx, cy - 78f, 5.53f, Color.FromArgb(217, 88, 92));
    }

    // mg_seg (4 degrees wide) from `from` to `to` degrees (clockwise from 3 o'clock), in 3-degree steps, the last laid
    // flush with `to`
    static void RfArc(float cx, float cy, float from, float to, Color c)
    {
        if (to - from < 0.5f) return;
        for (float s = from; s < to - 0.01f; s += 3f)
            H.SdSprite("mg_seg", cx, cy, 128f, RfWrap(Math.Min(s, to - 4f < from ? from : to - 4f)), c);   // mg_seg is 4 degrees wide
    }

    static float RfWrap(float a)
    {
        a %= 360f;
        return a < 0f ? a + 360f : a;
    }

    // the stick in the middle, nudged 4 px the way it points (angle clockwise from 3 o'clock): GTA6Hud's disc with the
    // R (the mouse on a keyboard); pink on the spot
    static void RfDisc(H hud, float cx, float cy, float angle, Color inner, string letter)
    {
        double r = angle * Math.PI / 180.0;
        float dx = cx + (float)Math.Cos(r) * 4f, dy = cy + (float)Math.Sin(r) * 4f;
        hud.DrawDisc(dx, dy + 2.2f, 29f, Color.FromArgb(55, 0, 0, 0));
        hud.DrawDisc(dx, dy, 26f, Color.FromArgb(140, 0, 0, 0));
        hud.DrawDisc(dx, dy, 22f, inner);
        CustomSprite mouse = H.UsingPad() ? null : hud.GetNamedIcon("Keys/key_LMB.png");
        if (mouse != null)
        {
            float mh = 15f, mw = mh * 179f / 256f;
            mouse.Position = new PointF(H.ToSprite(dx - mw * 0.5f), H.ToSprite(dy - mh * 0.5f - 0.6f));
            mouse.Size = new SizeF(H.ToSprite(mw), H.ToSprite(mh));
            mouse.Color = Color.White;
            GTA6Hud.UiFx.Draw(mouse);
        }
        else H.ViSlimBold(hud, letter, dx, dy - 0.6f, 10.5f, Color.FromArgb(17, 17, 17));
    }

    // ---- the key cloner ---------------------------------------------------------------------------------------------

    public static void GTA6Hud__ViCloneTick(H hud, Ped player)
    {
        H._viCloneFix = true;
        _viRecFixDone = true;
        if (H._kcCar == null) return;
        Vehicle car = H._kcCar;
        int now = Game.GameTime;
        if (player == null || !player.Exists() || player.IsDead || player.IsInVehicle() || !car.Exists()
            || Vector3.Distance(player.Position, car.Position) > 6f)
        {
            H.ViCloneClose(player);
            return;
        }
        if (H._kcWaink) H.ViSlimHold();
        else
        {
            Function.Call((Hash)0x5E6CC07646BBEAB8L, 0);   // as the original ViCloneTick calls it
            hud.GuardLockedCarEntry(player);
        }
        if (H._kcHits == 0 && H._kcResult == 0) RfCloneStart(now);   // ViCloneBegin zeroes _kcHits for each round
        if (H._kcResult == 0)
        {
            H.ViClonePhone(player);
            if (!H._kcWaink) car.LockStatus = (VehicleLockStatus)2;
            if (H.ViSlimBackOut(hud))
            {
                _kfMoveAt = 0;
                H.ViCloneClose(player);
                return;
            }
            if (RfCloneStep(now))
            {
                H._kcResult = 1;
                H._kcAt = now;
                _kfMoveAt = 0;
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "Hack_Success", "DLC_HEIST_BIOLAB_PREP_HACKING_SOUNDS", true);
                H.ViClonePhoneOff(player);
                if (H._kcWaink) hud.OpenQuietly(car, H._kcProfile);
            }
        }
        GTA6Hud__ViCloneRing(hud, now);
        if (H._kcResult == 1 && now - H._kcAt >= 700)
        {
            if (!H._kcWaink) car.LockStatus = (VehicleLockStatus)1;
            H.ViCloneClose(player);
        }
        else if (H._kcResult == 2 && now - H._kcAt >= 900)
        {
            H.ViCloneClose(player);
        }
    }

    // a new round: the fill empty, the stick at 12, the spot somewhere else
    static void RfCloneStart(int now)
    {
        if (H._kcRng == null) H._kcRng = new Random();
        H._kcHits = 1;           // marks the round as begun (the old game's hit count isn't used any more)
        _kfProg = 0f;
        _kfDeg = 0f;
        _kfLast = 0f;
        _kfIdle = 1f;
        _kfDrain = false;
        _kfSpot = 60f + (float)H._kcRng.NextDouble() * 240f;
        _kfMoveAt = now + 2500 + H._kcRng.Next(1000);
    }

    // true once the ring is full
    static bool RfCloneStep(int now)
    {
        float dt = Math.Min(Game.LastFrameTime, 0.1f);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 1, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 2, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 24, true);
        bool pad = H.UsingPad();
        bool moved = false;
        _kfHeld = false;
        if (pad)
        {
            float rx = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 220);
            float ry = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 221);
            if (rx * rx + ry * ry > 0.12f)
            {
                _kfHeld = true;
                float a = (float)(Math.Atan2(rx, -ry) * 180.0 / Math.PI);      // 0 up, 90 right, 180 down
                _kfDeg = RfWrap(a);
                moved = Math.Abs(H.SdDiff(_kfDeg, _kfLast)) > PadMoveDeg;
            }
        }
        else
        {
            float dx = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 1);
            _kfDeg = RfWrap(_kfDeg + dx * 180f);                                 // mouse right: clockwise
            moved = Math.Abs(dx) > MouseMove;
        }
        _kfLast = _kfDeg;
        _kfIdle = moved ? 0f : _kfIdle + dt;
        _kfOn = Math.Abs(H.SdDiff(_kfDeg, _kfSpot)) <= CloneSpotDeg * 0.5f;

        // the spot moves on while you're off it, and what was filled drops back (12-02 0:11.0, 0:12.5)
        if (!_kfOn && now >= _kfMoveAt)
        {
            float to = _kfSpot;
            for (int i = 0; i < 20; i++)
            {
                to = (float)H._kcRng.NextDouble() * 360f;
                if (Math.Abs(H.SdDiff(to, _kfDeg)) >= 90f && Math.Abs(H.SdDiff(to, _kfSpot)) >= 60f) break;
            }
            _kfSpot = to;
            _kfMoveAt = now + 2500 + H._kcRng.Next(1000);
            _kfDrain = _kfProg > 0f;
        }
        if (_kfDrain)
        {
            _kfProg = Math.Max(0f, _kfProg - dt / CloneDropTime);
            if (_kfProg <= 0f) _kfDrain = false;
            return false;
        }
        if (_kfOn)
        {
            // moving, or a pad's stick held there (12-02 0:12.75-0:14.25); let go or untouched, nothing
            if (_kfIdle < Grace || _kfHeld) _kfProg = Math.Min(1f, _kfProg + dt * CloneOn);
            _kfMoveAt = Math.Max(_kfMoveAt, now + 600);   // it stays while you hold it
            if (pad) Function.Call(Hash.SET_CONTROL_SHAKE, 0, 40, 60);
        }
        else if (_kfIdle < Grace) _kfProg = Math.Min(1f, _kfProg + dt * CloneOff);
        return _kfProg >= 1f;
    }

    public static void GTA6Hud__ViCloneRing(H hud, int now)
    {
        float cx = GTA6Hud.Lay.CanvasWidth * 0.5f, cy = 540f;
        int result = H._kcResult;
        bool ready = Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vix_microgame");
        if (!ready) Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, "vix_microgame", false);
        Color edge = H.get_SdEdge(), track = H.get_SdTrack(), pink = H.get_SdPink();   // step 06's colours (getters without a property)
        Color fill = result == 1 || _kfOn ? pink : Color.White;
        float glow = 0f;
        if (result == 1)
        {
            float t = Math.Min(1f, (now - H._kcAt) / 450f);
            fill = H.SdLerp(Color.White, pink, t);
            glow = 1f - t;
        }
        if (ready)
        {
            // the whole ring live: both halves
            H.SdSprite("mg_edge", cx, cy, 128f, 0f, edge);
            H.SdSprite("mg_edge", cx, cy, 128f, 180f, edge);
            H.SdSprite("mg_half", cx, cy, 128f, 0f, track);
            H.SdSprite("mg_half", cx, cy, 128f, 180f, track);
            float prog = result == 1 ? 1f : _kfProg;
            // from 12 o'clock (270 clockwise from 3 o'clock) round clockwise
            RfArc(cx, cy, 270f, 270f + 360f * prog, fill);
            if (_kfOn && result == 0) H.SdSprite("mg_glow", cx, cy, 176f, 0f, Color.FromArgb(90, 255, 255, 255));
            if (glow > 0.02f) H.SdSprite("mg_glow", cx, cy, 176f, 0f, Color.FromArgb((int)(200f * glow), 255, 255, 255));
        }
        RfDisc(hud, cx, cy, _kfDeg - 90f, (_kfOn && result == 0) || result == 1 ? pink : Color.White, "R");
        if (result == 1) H.ViSlimBold(hud, "KEY CLONED", cx, cy - 69.8f, 5.53f, Color.FromArgb(110, 192, 110));
    }
}
