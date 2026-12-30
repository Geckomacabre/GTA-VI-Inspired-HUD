

using System;
using System.Drawing;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;

public static class ViSafeDial
{
    static bool _viSafeDialDone;            // the patcher's "already patched" marker
    static int[] _sdFor;                    // the combo the dial was set up for (a new crack gets a new array)
    static float _sdAngle, _sdSpot, _sdProg, _sdGood, _sdOff, _sdHalf, _sdSeconds;
    static int _sdDoneAt, _sdTickAt, _sdLastTick;
    static bool _sdWasOn, _sdJam, _sdJamRead;
    static int _sdJamAt;
    static Random _sdRnd;

    const string Dict = "vix_microgame";

    static Color SdTrack { get { return Color.FromArgb(178, 133, 107, 121); } }
    static Color SdEdge { get { return Color.FromArgb(255, 30, 28, 30); } }
    static Color SdPink { get { return Color.FromArgb(255, 212, 97, 157); } }

    static void SdBegin(H hud)
    {
        _sdFor = hud._crackCombo;
        if (_sdRnd == null) _sdRnd = new Random();
        int n = hud._crackCombo != null ? hud._crackCombo.Length : 2;
        _sdHalf = (n >= 3 ? 26f : 34f) * 0.5f;
        _sdSeconds = n >= 3 ? 3.5f : 2.8f;
        _sdSpot = (float)(_sdRnd.NextDouble() * 360.0);
        _sdAngle = 120f;
        _sdProg = 0f;
        _sdGood = 0f;
        _sdOff = 0f;
        _sdDoneAt = 0;
        _sdWasOn = false;
        _sdLastTick = int.MinValue;
        int now = Game.GameTime;
        if (!_sdJamRead || now >= _sdJamAt || now < _sdJamAt - 5000)
        {
            _sdJamAt = now + 2000;
            _sdJamRead = true;
            try { _sdJam = hud.Settings.GetValue("BreakIn", "SafeJam", false); } catch { _sdJam = false; }
        }
    }

    static float SdDiff(float a, float b)
    {
        float d = (a - b) % 360f;
        if (d > 180f) d -= 360f;
        if (d < -180f) d += 360f;
        return d;
    }

    public static bool GTA6Hud__UpdateSafeCrack(H hud, Ped player)
    {
        Game.DisableControlThisFrame(GTA.Control.MoveLeftRight);
        Game.DisableControlThisFrame(GTA.Control.MoveUpDown);
        Game.DisableControlThisFrame(GTA.Control.LookLeftRight);
        Game.DisableControlThisFrame(GTA.Control.LookUpDown);
        if (hud.InteractionPressed(GTA.Control.FrontendCancel, Keys.F) || player.IsRagdoll)
        {
            hud._crackOpen = false;
            player.Task.ClearAll();
            return false;
        }
        if (_sdFor != hud._crackCombo) SdBegin(hud);
        float dt = Math.Min(Game.LastFrameTime, 0.1f);
        int now = Game.GameTime;

        // the door's already popping: hold the full glow a moment, then GTA6Hud's own success
        if (_sdDoneAt != 0)
        {
            if (now - _sdDoneAt >= 350)
            {
                hud._crackOpen = false;
                H.PlayerAnim("mini@safe_cracking", "door_open_succeed_stand", 2500);
                if (hud._crackDone != null) hud._crackDone(true);
                return true;
            }
            hud.DrawSafeDial(0, true);
            return true;
        }

        // point the disc: the right stick's direction on a controller; A / D (and the mouse) on a keyboard
        float before = _sdAngle;
        if (H.UsingPad())
        {
            float rx = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 220);
            float ry = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 221);
            if (rx * rx + ry * ry > 0.12f) _sdAngle = (float)(Math.Atan2(ry, rx) * 180.0 / Math.PI);
        }
        else
        {
            float turn = 0f;
            if (Game.IsKeyPressed(Keys.A) || Game.IsKeyPressed(Keys.Left)) turn -= 1f;
            if (Game.IsKeyPressed(Keys.D) || Game.IsKeyPressed(Keys.Right)) turn += 1f;
            _sdAngle += turn * 150f * dt + Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 1) * 120f;
        }
        _sdAngle = (_sdAngle % 360f + 360f) % 360f;
        float moved = SdDiff(_sdAngle, before);
        if (Math.Abs(moved) > 0.05f)
        {
            string clip = moved > 0f ? "dial_turn_clock_slow" : "dial_turn_anti_slow";
            if (!Function.Call<bool>(Hash.IS_ENTITY_PLAYING_ANIM, player, "mini@safe_cracking", clip, 3))
                H.PlayerAnim("mini@safe_cracking", clip, -1, 1);
        }
        int tick = (int)(_sdAngle / 9f);
        if (tick != _sdLastTick)
        {
            if (_sdLastTick != int.MinValue) Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "TUMBLER_TURN", "SAFE_CRACK_SOUNDSET", true);
            _sdLastTick = tick;
        }

        float d = Math.Abs(SdDiff(_sdAngle, _sdSpot));
        bool on = d <= _sdHalf;
        _sdGood = Math.Max(0f, Math.Min(1f, 1f - (d - _sdHalf) / (_sdHalf * 2.5f)));
        if (on && !_sdWasOn) Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "TUMBLER_PIN_FALL", "SAFE_CRACK_SOUNDSET", true);
        _sdWasOn = on;
        if (on)
        {
            _sdProg = Math.Min(1f, _sdProg + dt / _sdSeconds);
            if (H.UsingPad()) Function.Call(Hash.SET_CONTROL_SHAKE, 0, 40, 90);
        }
        else
        {
            _sdProg = Math.Max(0f, _sdProg - dt * 0.6f);      // off the spot it drains (the clip: gone within a second)
            _sdOff += dt;
        }
        if (_sdProg >= 1f)
        {
            _sdDoneAt = now;
            Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "TUMBLER_PIN_FALL_FINAL", "SAFE_CRACK_SOUNDSET", true);
        }
        else if (_sdJam && _sdOff > 15f)
        {
            hud._crackOpen = false;
            player.Task.ClearAll();
            hud.ItemPopup("The safe jammed");
            if (hud._crackDone != null) hud._crackDone(false);
            return true;
        }
        hud.DrawSafeDial(0, on);
        return true;
    }

    static void SdSprite(string name, float cx, float cy, float size, float rot, Color c)
    {
        float W = GTA6Hud.Lay.CanvasWidth;
        Function.Call(Hash.DRAW_SPRITE, Dict, name, cx / W, cy / 1080f, size / W, size / 1080f, rot, (int)c.R, (int)c.G, (int)c.B, (int)c.A, false);
    }

    static Color SdLerp(Color a, Color b, float t)
    {
        t = Math.Max(0f, Math.Min(1f, t));
        return Color.FromArgb(255, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    // On the safe: where its dial sits on screen (the safe's spot raised a little), or the meter's usual place.
    public static void GTA6Hud__DrawSafeDial(H hud, int num, bool onIt)
    {
        float W = GTA6Hud.Lay.CanvasWidth;
        float cx = W * 0.5f + 49f, cy = 540f + 49f;
        Vector3 at = hud._crackAt + new Vector3(0f, 0f, 0.35f);
        OutputArgument sx = new OutputArgument(), sy = new OutputArgument();
        if (Function.Call<bool>(Hash.GET_SCREEN_COORD_FROM_WORLD_COORD, at.X, at.Y, at.Z, sx, sy))
        {
            float x = sx.GetResult<float>() * W, y = sy.GetResult<float>() * 1080f;
            if (x > 120f && x < W - 120f && y > 120f && y < 960f) { cx = x; cy = y; }
        }
        bool ready = Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, Dict);
        if (!ready) Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, Dict, false);
        const float size = 121f;                      // the 128 px art drawn at about 85 px across, as the clip
        float k = size / 128f;
        bool full = _sdDoneAt != 0;
        float good = full ? 1f : _sdGood;
        if (ready)
        {
            SdSprite("mg_ring_edge", cx, cy, size, 0f, SdEdge);
            SdSprite("mg_ring", cx, cy, size, 0f, SdTrack);
            float f = 360f * (full ? 1f : _sdProg);
            if (f > 0.5f)
            {
                Color fc = SdLerp(Color.White, SdPink, good);
                for (float s = -90f; s < -90f + f - 0.01f; s += 3f)
                    SdSprite("mg_seg", cx, cy, size, Math.Min(s, -90f + f - 4f), fc);
            }
            if (good > 0.02f)
            {
                Color g = Color.FromArgb((int)(110f * good), 255, 255, 255);
                SdSprite("mg_glow", cx, cy, 176f * k, 0f, g);
                SdSprite("mg_glow", cx, cy, 176f * k, 180f, g);
            }
        }
        // the white tick at 12 o'clock, across the band
        float r0 = 32f * k, r1 = 45f * k;
        hud.PmStretch("I:white", cx - 1f, cy - r1, 2f, r1 - r0, Color.FromArgb(235, 255, 255, 255));
        // the R disc riding inside the ring, white turning pink on the spot
        double a = _sdAngle * Math.PI / 180.0;
        float rr = 26f * k;
        float dx = cx + (float)Math.Cos(a) * rr, dy = cy + (float)Math.Sin(a) * rr;
        const float disc = 26f, border = 2f;
        Color face = full ? Color.FromArgb(255, 240, 190, 220) : SdLerp(Color.White, SdPink, good * 0.9f);
        hud.DrawDisc(dx, dy + 2f, disc + 3f, Color.FromArgb(55, 0, 0, 0));
        hud.DrawDisc(dx, dy, disc, Color.FromArgb(140, 0, 0, 0));
        hud.DrawDisc(dx, dy, disc - border * 2f, face);
        H.ViSlimBold(hud, H.UsingPad() ? "R" : "A D", dx, dy - 0.6f, H.UsingPad() ? 10.5f : 6.5f, Color.FromArgb(17, 17, 17));
        float rightX = W - GTA6Hud.Lay.U(24f);
        rightX = hud.DrawHint(rightX, 1010f, "LEAVE", H.Btn("circle", "F"));
        hud.DrawHint(rightX, 1010f, "TURN", H.Btn("rstick", "A / D"));
    }

    // ---- the slim jim's meter (microgame_patch's ViSlimRing), with GTA VI's mauve track ----
    public static void GTA6Hud__ViSlimRing(H hud)
    {
        H.Cfg(hud);
        float cx = GTA6Hud.Lay.CanvasWidth * 0.5f + 49f, cy = 540f + 49f;
        int result = H._sjResult;
        bool ready = Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, Dict);
        if (!ready) Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, Dict, false);
        Color edge = SdEdge, track = SdTrack, pink = SdPink;
        float good = result == 1 ? 1f : H._vmGood;
        Color fill = SdLerp(Color.White, pink, good);
        if (result == 2)
        {
            double ph = ((Game.GameTime - H._sjAt) % 350) / 350.0;
            float e = (float)(0.5 - 0.5 * Math.Cos(ph * 2.0 * Math.PI));
            fill = track = Color.FromArgb((int)(255f * (0.9f - 0.55f * e)), 217, 88, 92);
        }
        if (ready)
        {
            SdSprite("mg_edge", cx, cy, 128f, 180f, Color.FromArgb(40, edge.R, edge.G, edge.B));
            SdSprite("mg_half", cx, cy, 128f, 180f, Color.FromArgb(38, 133, 107, 121));
            SdSprite("mg_edge", cx, cy, 128f, 0f, edge);
            SdSprite("mg_half", cx, cy, 128f, 0f, track);
            float f = 180f * (result == 1 ? 1f : H._vmProg);
            if (f > 0.5f)
                for (float s = 176f; s > 180f - f - 2.99f; s -= 3f)
                    SdSprite("mg_seg", cx, cy, 128f, Math.Max(s, 180f - f), fill);
            if (good > 0.02f) SdSprite("mg_glow", cx, cy, 176f, 0f, Color.FromArgb((int)(110f * good), 255, 255, 255));
        }
        double r = H._vmTheta * Math.PI / 180.0;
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
