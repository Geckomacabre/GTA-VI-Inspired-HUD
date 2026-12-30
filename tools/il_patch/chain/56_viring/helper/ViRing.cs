

using System;
using System.Drawing;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViRing
{
    public static bool _viRingDone;
    public static float _vrX, _vrY, _vrLean;
    public static int _vrFrame;
    public static object _vrFor;

    // ---- where ----

    static Vector3 VrBone(Vehicle car, string bone, out bool ok)
    {
        int i = Function.Call<int>(Hash.GET_ENTITY_BONE_INDEX_BY_NAME, car, bone);
        ok = i >= 0;
        return ok ? Function.Call<Vector3>(Hash.GET_WORLD_POSITION_OF_ENTITY_BONE, car, i) : Vector3.Zero;
    }

    // the ring's centre on the canvas: on the door if it can be seen, else (fx, fy)
    static void VrPlace(Vehicle car, float fx, float fy)
    {
        float x = fx, y = fy;
        try
        {
            Ped me = Game.Player.Character;
            if (car != null && car.Exists() && me != null && me.Exists())
            {
                Vector3 at = me.Position;
                string[] sides = { "dside_f", "pside_f", "dside_r", "pside_r" };
                Vector3 best = Vector3.Zero, hinge = Vector3.Zero;
                bool found = false, hasHinge = false;
                float bd = float.MaxValue;
                for (int i = 0; i < sides.Length; i++)
                {
                    bool ok;
                    Vector3 h = VrBone(car, "handle_" + sides[i], out ok);
                    if (!ok) continue;
                    float d = Vector3.DistanceSquared(h, at);
                    if (d >= bd) continue;
                    bd = d;
                    best = h;
                    found = true;
                    bool ok2;
                    hinge = VrBone(car, "door_" + sides[i], out ok2);
                    hasHinge = ok2;
                }
                if (found)
                {
                    Vector3 p = hasHinge ? best + (hinge - best) * 0.33f : best;
                    p.Z = best.Z - 0.04f;
                    PointF s = H.ViW2S(p, true);
                    if (s.X > 0f || s.Y > 0f)
                    {
                        float cx = H.FromSprite(s.X), cy = H.FromSprite(s.Y);
                        float w = GTA6Hud.Lay.CanvasWidth;
                        if (cx > 70f && cx < w - 70f && cy > 70f && cy < 1010f) { x = cx; y = cy; }
                    }
                }
            }
        }
        catch { }
        // follow smoothly; jump on a new ring
        int f = Game.FrameCount;
        if (!ReferenceEquals(car, _vrFor) || f - _vrFrame > 2) { _vrX = x; _vrY = y; _vrLean = 0f; }
        else
        {
            float k = Math.Min(1f, Game.LastFrameTime * 14f);
            _vrX += (x - _vrX) * k;
            _vrY += (y - _vrY) * k;
        }
        _vrFor = car;
        _vrFrame = f;
    }

    static float VrEase(bool working)
    {
        float k = Math.Min(1f, Game.LastFrameTime * (working ? 10f : 5f));
        _vrLean += ((working ? 1f : 0f) - _vrLean) * k;
        return _vrLean;
    }

    static bool VrStick()
    {
        float x = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 220);
        float y = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 221);
        return x * x + y * y > 0.12f;
    }

    // ---- look ----

    // GTA VI's pink as recorded (the fill goes from white towards it: about 75 % at the start of a hold, all of it when
    // full); the safe dial keeps its own darker accent
    static Color VrPink() { return Color.FromArgb(255, 236, 138, 188); }
    static Color VrFill(float prog) { return H.SdLerp(Color.White, VrPink(), 0.75f + 0.25f * Math.Max(0f, Math.Min(1f, prog))); }

    static Color VrA(Color c, int a) { return Color.FromArgb(Math.Max(0, Math.Min(255, a)), c.R, c.G, c.B); }

    // the disc: angle (0 = right, clockwise) and lean 0..1 towards the ring's inner edge
    static void VrDisc(H hud, float cx, float cy, float angle, float lean, Color inner, string letter)
    {
        double r = angle * Math.PI / 180.0;
        float off = 16f * lean;
        float x = cx + (float)Math.Cos(r) * off;
        float y = cy + (float)Math.Sin(r) * off;
        hud.DrawDisc(x, y, 33f, Color.FromArgb(200, 22, 20, 24));
        hud.DrawDisc(x, y, 30.5f, inner);
        GTA.UI.CustomSprite m = H.UsingPad() ? null : hud.GetNamedIcon("Keys/key_LMB.png");
        if (m != null)
        {
            float hgt = 18f, wid = hgt * 179f / 256f;
            m.Position = new PointF(H.ToSprite(x - wid * 0.5f), H.ToSprite(y - hgt * 0.5f - 0.6f));
            m.Size = new SizeF(H.ToSprite(wid), H.ToSprite(hgt));
            m.Color = Color.White;
            GTA6Hud.UiFx.Draw(m);
        }
        else H.ViSlimBold(hud, letter, x, y - 0.6f, 14f, Color.FromArgb(17, 17, 17));
    }

    // the end glow: fades over 0.45 s (t 0..1); full = both halves
    static void VrGlow(float cx, float cy, float fade, bool full)
    {
        if (fade <= 0.02f) return;
        Color g = Color.FromArgb((int)(150f * fade), 255, 255, 255);
        H.SdSprite("mg_glow", cx, cy, 176f, 0f, g);
        if (full) H.SdSprite("mg_glow", cx, cy, 176f, 180f, g);
    }

    // ---- key hints ----

    static void VrHints(H hud, Keys l, Keys r, Keys ok, Keys no, bool mouse)
    {
        if (H.UsingPad()) return;
        try
        {
            float x = GTA6Hud.Lay.CanvasWidth - GTA6Hud.Lay.U(24f);
            float y = GTA6Hud.Lay.U(640f);
            x = hud.DrawHint(x, y, "CANCEL", H.ViBtn2("circle", H.ViLabel(no)));
            x = hud.DrawHint(x, y, "HOLD", H.ViBtn2("cross", H.ViLabel(ok)));
            string turn = H.ViLabel(l) + " / " + H.ViLabel(r);
            hud.DrawHint(x, y, mouse ? "TURN (OR MOUSE)" : "TURN", turn);
        }
        catch { }
    }

    // ---- the slim jim: live bottom half (0..180 degrees, 0 = right) ----

    public static void GTA6Hud__ViSlimRingCore(H hud)
    {
        H.Cfg(hud);
        VrPlace(H._sjCar, GTA6Hud.Lay.CanvasWidth * 0.5f + 49f, 589f);
        float cx = _vrX, cy = _vrY;
        int res = H._sjResult;
        bool tex = Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vix_microgame");
        if (!tex) Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, "vix_microgame", false);
        Color edge = H.get_SdEdge(), track = H.get_SdTrack(), pink = VrPink(), fill = res == 1 || H._rfOn ? VrFill(H._vmProg) : Color.White;
        float glow = 0f;
        if (res == 1)
        {
            float t = Math.Min(1f, (Game.GameTime - H._sjAt) / 450f);
            fill = pink;
            glow = 1f - t;
        }
        if (res == 2)
        {
            double ph = (double)((Game.GameTime - H._sjAt) % 350) / 350.0;
            float p = (float)(0.5 - 0.5 * Math.Cos(ph * 2.0 * Math.PI));
            fill = track = Color.FromArgb((int)(255f * (0.9f - 0.55f * p)), 217, 88, 92);
        }
        if (tex)
        {
            H.SdSprite("mg_edge", cx, cy, 128f, 180f, VrA(edge, 20));
            H.SdSprite("mg_half", cx, cy, 128f, 180f, Color.FromArgb(38, 133, 107, 121));
            H.SdSprite("mg_edge", cx, cy, 128f, 0f, VrA(edge, 90));
            H.SdSprite("mg_half", cx, cy, 128f, 0f, res == 1 ? pink : track);
            float prog = res == 1 ? 1f : H._vmProg;
            H.RfArc(cx, cy, 0f, 180f * prog, fill);
            if (res == 0 && !H._rfOn && H._rfSliver > 0.004f)
                H.RfArc(cx, cy, 180f * prog, 180f * Math.Min(1f, prog + H._rfSliver), Color.White);
            VrGlow(cx, cy, glow, false);
        }
        ViKeysLike(out Keys l, out Keys r, out Keys ok, out Keys no, out bool mouse, false);
        bool working = res == 0 && (H.UsingPad() ? VrStick() : (H._rfIdle < 0.25f || Game.IsKeyPressed(ok)
            || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 24)));
        float lean = VrEase(working);
        VrDisc(hud, cx, cy, H._vmTheta, lean, (H._rfOn && res == 0) || res == 1 ? pink : Color.White, "R");
        if (res == 2) H.ViSlimBold(hud, "ALARM TRIGGERED", cx, cy - 78f, 5.53f, Color.FromArgb(217, 88, 92));
        if (res == 0) VrHints(hud, l, r, ok, no, mouse);
    }

    // ---- the key cloner: full ring (0..360, 0 = 12 o'clock, clockwise) ----

    public static void GTA6Hud__ViCloneRingCore(H hud, int now)
    {
        VrPlace(H._kcCar, GTA6Hud.Lay.CanvasWidth * 0.5f, 540f);
        float cx = _vrX, cy = _vrY;
        int res = H._kcResult;
        bool tex = Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vix_microgame");
        if (!tex) Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, "vix_microgame", false);
        Color edge = H.get_SdEdge(), track = H.get_SdTrack(), pink = VrPink(), fill = res == 1 || H._kfOn ? VrFill(H._kfProg) : Color.White;
        float glow = 0f;
        if (res == 1)
        {
            float t = Math.Min(1f, (now - H._kcAt) / 450f);
            glow = 1f - t;
        }
        if (tex)
        {
            H.SdSprite("mg_ring_edge", cx, cy, 128f, 0f, VrA(edge, 90));
            H.SdSprite("mg_ring", cx, cy, 128f, 0f, res == 1 ? pink : track);
            float prog = res == 1 ? 1f : H._kfProg;
            if (res != 1) H.RfArc(cx, cy, 270f, 270f + 360f * prog, fill);
            VrGlow(cx, cy, glow, true);
        }
        ViKeysLike(out Keys l, out Keys r, out Keys ok, out Keys no, out bool mouse, true);
        bool working = res == 0 && (H.UsingPad() ? VrStick() : (H._kfHeld || H._kfIdle < 0.25f));
        float lean = VrEase(working);
        VrDisc(hud, cx, cy, H._kfDeg - 90f, lean, (H._kfOn && res == 0) || res == 1 ? pink : Color.White, "R");
        if (res == 0) VrHints(hud, l, r, ok, no, mouse);
    }

    // the bound keys (step 53b's, read again when the settings change)
    static void ViKeysLike(out Keys l, out Keys r, out Keys ok, out Keys no, out bool mouse, bool clone)
    {
        H.ViKeysCfg();
        if (clone) { l = H._vkKcL; r = H._vkKcR; ok = H._vkKcOk; no = H._vkKcNo; mouse = H._vkKcMouse; }
        else { l = H._vkSjL; r = H._vkSjR; ok = H._vkSjOk; no = H._vkSjNo; mouse = H._vkSjMouse; }
    }
}
