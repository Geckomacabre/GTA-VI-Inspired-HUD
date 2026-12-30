

using System;
using System.Drawing;
using System.IO;
using System.Text;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA6Hud;
using H = GTA6Hud.GTA6Hud;

public static class ViHudFrame
{
    static bool _viHudFrameDone;   // the patcher's marker
    static int _viFrameMode;       // 0 Auto, 1 On, 2 Off
    static bool _viFrameRead;
    static int _viFrameReal;       // > 0: drawing unframed (full-screen effects)
    static float _viAspect;
    static int _viAspectAt;
    static bool _viInHelp;
    public static float _viHelpBottom;   // ViExtras reads these (HudBridge.HelpBottom): the wanted box goes under the help box
    public static int _viHelpAt;

    // ---- the frame (HudFrame.cs's formulas) ----

    public static int ViFrameMode()
    {
        if (_viFrameRead) return _viFrameMode;
        _viFrameRead = true;
        _viHudFrameDone = true;
        int mode = 0;
        try
        {
            string dir = null;
            try { dir = Path.GetDirectoryName(new Uri(typeof(H).Assembly.CodeBase).LocalPath); } catch { }
            if (dir == null || !File.Exists(Path.Combine(dir, "GTA6Hud.ini"))) dir = AppDomain.CurrentDomain.BaseDirectory;
            mode = ViFrameParseIni(Path.Combine(dir, "GTA6Hud.ini"));
        }
        catch
        {
        }
        _viFrameMode = mode;
        return mode;
    }

    public static int ViFrameParseIni(string ini)
    {
        if (ini == null || !File.Exists(ini)) return 0;
        bool inSection = false;
        string[] lines = File.ReadAllLines(ini);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.StartsWith("[")) { inSection = string.Equals(line, "[Ultrawide]", StringComparison.OrdinalIgnoreCase); continue; }
            if (!inSection) continue;
            int eq = line.IndexOf('=');
            if (eq <= 0 || !string.Equals(line.Substring(0, eq).Trim(), "HudFrame", StringComparison.OrdinalIgnoreCase)) continue;
            string v = line.Substring(eq + 1).Trim();
            if (string.Equals(v, "On", StringComparison.OrdinalIgnoreCase) || string.Equals(v, "True", StringComparison.OrdinalIgnoreCase) || v == "1") return 1;
            if (string.Equals(v, "Off", StringComparison.OrdinalIgnoreCase) || string.Equals(v, "False", StringComparison.OrdinalIgnoreCase) || v == "0") return 2;
            return 0;
        }
        return 0;
    }

    // pure: framed on a screen of this shape?
    public static bool ViFramedFor(float aspect, int mode)
    {
        if (mode == 2) return false;
        float wide = 16f / 9f;
        return mode == 1 ? aspect > wide * 1.0005f : aspect > wide * 1.01f;
    }

    // the screen's shape, asked of the game at most every 8 ms (hundreds of reads a frame)
    public static float ViAspect()
    {
        int now = Environment.TickCount;
        if (_viAspect <= 0f || (uint)(now - _viAspectAt) > 8u)
        {
            _viAspect = LemonUI.Screen.AspectRatio;
            _viAspectAt = now;
        }
        return _viAspect;
    }

    public static float ViRealW() { return 1080f * ViAspect(); }

    public static bool ViFramed() { return _viFrameReal <= 0 && ViFramedFor(ViAspect(), ViFrameMode()); }

    public static float ViLayW() { return ViFramed() ? 1920f : ViRealW(); }

    public static float ViX0() { return ViFramed() ? (ViRealW() - 1920f) * 0.5f : 0f; }

    // a screen x (canvas px of the whole screen) as a frame x
    public static float ViFromScreen(float x) { return x - ViX0(); }

    // a 0..1 screen x already multiplied by the layout width (a local copy of CanvasWidth) as a frame x
    public static float ViLayToFrame(float v)
    {
        if (!ViFramed()) return v;
        return v / 1920f * ViRealW() - ViX0();
    }

    public static float ViScaledW() { return ViLayW() * (2f / 3f); }

    // ---- Lay ----

    public static float Lay__get_CanvasWidth() { return ViLayW(); }

    // ---- out: the scaleform's writers (canvas px) ----

    // a box in frame px to screen px: across the whole frame -> across the whole screen
    public static void ViBox(ref float x, ref float w)
    {
        float x0 = ViX0();
        if (x0 == 0f) return;
        if (x <= 0.5f && x + w >= 1919.5f) { x = 0f; w = ViRealW(); return; }
        x += x0;
    }

    public static void Scene__Rect(float x, float y, float w, float h, Color c)
    {
        if (c.A == 0 || w <= 0f || h <= 0f) return;
        ViBox(ref x, ref w);
        StringBuilder sb = Scene.Begin(false, 'R');
        Scene.N(sb, x);
        Scene.N(sb, y);
        Scene.N(sb, w);
        Scene.N(sb, h);
        Scene.C(sb, c);
    }

    public static void Scene__Tex(string txd, string tex, float x, float y, float w, float h, Color c, float rot, bool sprite)
    {
        if (c.A == 0 || w <= 0f || h <= 0f) return;
        ViBox(ref x, ref w);
        StringBuilder sb = Scene.Begin(sprite, 'T');
        Scene.S(sb, txd.ToLowerInvariant());
        Scene.S(sb, tex.ToLowerInvariant());
        Scene.N(sb, x);
        Scene.N(sb, y);
        Scene.N(sb, w);
        Scene.N(sb, h);
        Scene.C(sb, c);
        Scene.N(sb, rot);
    }

    public static void Scene__Uv(string txd, string tex, float x, float y, float w, float h, Color c, float rot, float u0, float v0, float u1, float v1, bool sprite)
    {
        if (c.A == 0 || w <= 0f || h <= 0f) return;
        if (u0 == 0f && v0 == 0f && u1 == 1f && v1 == 1f)
        {
            Scene.Tex(txd, tex, x, y, w, h, c, rot, sprite);   // Tex moves it
            return;
        }
        ViBox(ref x, ref w);
        StringBuilder sb = Scene.Begin(sprite, 'U');
        Scene.S(sb, txd.ToLowerInvariant());
        Scene.S(sb, tex.ToLowerInvariant());
        Scene.N(sb, x);
        Scene.N(sb, y);
        Scene.N(sb, w);
        Scene.N(sb, h);
        Scene.C(sb, c);
        Scene.N(sb, rot);
        sb.Append(Scene.FS).Append(u0.ToString("0.#####", Scene.Inv)).Append(Scene.FS)
            .Append(v0.ToString("0.#####", Scene.Inv))
            .Append(Scene.FS)
            .Append(u1.ToString("0.#####", Scene.Inv))
            .Append(Scene.FS)
            .Append(v1.ToString("0.#####", Scene.Inv));
    }

    public static void Scene__Text(char face, float em, float pen, float baseline, Color c, string s, float outline, float track)
    {
        if (string.IsNullOrEmpty(s) || c.A < 4 || em <= 0.5f) return;
        pen += ViX0();
        StringBuilder sb = Scene.Begin(false, 'X');
        Scene.S(sb, face.ToString());
        Scene.N(sb, em);
        Scene.N(sb, pen);
        Scene.N(sb, baseline);
        Scene.C(sb, c);
        sb.Append(Scene.FS).Append(outline > 0f ? '1' : '0');
        Scene.N(sb, outline);
        Scene.N(sb, track);
        Scene.S(sb, Scene.Clean(s));
    }

    public static void Scene__GameText(int font, float cap, float x, float capTop, int align, Color c, string s, float outline)
    {
        if (string.IsNullOrEmpty(s) || c.A < 4 || cap <= 0.5f) return;
        x += ViX0();
        StringBuilder sb = Scene.Begin(false, 'G');
        Scene.S(sb, font.ToString(Scene.Inv));
        Scene.N(sb, cap);
        Scene.N(sb, x);
        Scene.N(sb, capTop);
        Scene.S(sb, align.ToString(Scene.Inv));
        Scene.C(sb, c);
        sb.Append(Scene.FS).Append(outline > 0f ? '1' : '0');
        Scene.N(sb, outline);
        Scene.S(sb, Scene.Clean(s));
    }

    // ---- out: LemonUI and Script Hook V's own drawing (canvas px / sprite px) ----

    public static void ViLemonRect(LemonUI.Elements.BaseElement e)
    {
        float x0 = ViX0();
        if (x0 == 0f) { e.Draw(); return; }
        PointF p = e.Position;
        SizeF z = e.Size;
        float x = p.X, w = z.Width;
        ViBox(ref x, ref w);
        e.Position = new PointF(x, p.Y);
        e.Size = new SizeF(w, z.Height);
        e.Draw();
        e.Position = p;
        e.Size = z;
    }

    public static void ViLemonText(LemonUI.Elements.ScaledText t)
    {
        float x0 = ViX0();
        if (x0 == 0f) { t.Draw(); return; }
        PointF p = t.Position;
        t.Position = new PointF(p.X + x0, p.Y);
        t.Draw();
        t.Position = p;
    }

    public static void ViSpriteDraw(GTA.UI.CustomSprite s)
    {
        float x0 = ViX0();
        if (x0 == 0f) { s.ScaledDraw(); return; }
        PointF p = s.Position;
        s.Position = new PointF(p.X + x0 * (2f / 3f), p.Y);
        s.ScaledDraw();
        s.Position = p;
    }

    // ---- out: the draw natives GTA6Hud calls itself (0..1 of the screen) ----

    public static void ViNative(Hash h, InputArgument[] a)
    {
        if (a != null && (h == Hash.DRAW_RECT || h == Hash.DRAW_SPRITE || h == Hash.DRAW_SPRITE_ARX_WITH_UV || h == Hash.SET_CURSOR_POSITION))
        {
            float x0 = ViX0();
            if (x0 != 0f)
            {
                int xi = h == Hash.DRAW_RECT || h == Hash.SET_CURSOR_POSITION ? 0 : 2;
                int wi = h == Hash.SET_CURSOR_POSITION ? -1 : xi + 2;
                if (a.Length > xi && (wi < 0 || a.Length > wi))
                {
                    float rw = ViRealW();
                    float x = ViArgFloat(a[xi]);
                    if (wi < 0)
                    {
                        a[xi] = (x * 1920f + x0) / rw;
                    }
                    else
                    {
                        float w = ViArgFloat(a[wi]);
                        // a centred fill across the whole frame stays across the whole screen
                        if (!(Math.Abs(x - 0.5f) < 0.0005f && w >= 0.9995f))
                        {
                            a[xi] = (x * 1920f + x0) / rw;
                            a[wi] = w * 1920f / rw;
                        }
                    }
                }
            }
        }
        Function.Call(h, a);
    }

    // a float argument back out of its InputArgument (the float's bits are its low 32: InputArgument(float))
    // SHVDN's fixed-arity Function.Call(Hash, a1 .. aN): the patcher points a draw native's call to the overload of the same
    // arity, which hands ViNative the array (2026-12-02 fix: they used to land on ViNative itself, a lone InputArgument
    // taken for an array).
    public static void ViNative1(Hash h, InputArgument a1) { ViNative(h, new InputArgument[] { a1 }); }
    public static void ViNative2(Hash h, InputArgument a1, InputArgument a2) { ViNative(h, new InputArgument[] { a1, a2 }); }
    public static void ViNative3(Hash h, InputArgument a1, InputArgument a2, InputArgument a3) { ViNative(h, new InputArgument[] { a1, a2, a3 }); }
    public static void ViNative4(Hash h, InputArgument a1, InputArgument a2, InputArgument a3, InputArgument a4) { ViNative(h, new InputArgument[] { a1, a2, a3, a4 }); }
    public static void ViNative5(Hash h, InputArgument a1, InputArgument a2, InputArgument a3, InputArgument a4, InputArgument a5) { ViNative(h, new InputArgument[] { a1, a2, a3, a4, a5 }); }
    public static void ViNative6(Hash h, InputArgument a1, InputArgument a2, InputArgument a3, InputArgument a4, InputArgument a5, InputArgument a6) { ViNative(h, new InputArgument[] { a1, a2, a3, a4, a5, a6 }); }
    public static void ViNative7(Hash h, InputArgument a1, InputArgument a2, InputArgument a3, InputArgument a4, InputArgument a5, InputArgument a6, InputArgument a7) { ViNative(h, new InputArgument[] { a1, a2, a3, a4, a5, a6, a7 }); }
    public static void ViNative8(Hash h, InputArgument a1, InputArgument a2, InputArgument a3, InputArgument a4, InputArgument a5, InputArgument a6, InputArgument a7, InputArgument a8) { ViNative(h, new InputArgument[] { a1, a2, a3, a4, a5, a6, a7, a8 }); }
    public static void ViNative9(Hash h, InputArgument a1, InputArgument a2, InputArgument a3, InputArgument a4, InputArgument a5, InputArgument a6, InputArgument a7, InputArgument a8, InputArgument a9) { ViNative(h, new InputArgument[] { a1, a2, a3, a4, a5, a6, a7, a8, a9 }); }
    public static void ViNative10(Hash h, InputArgument a1, InputArgument a2, InputArgument a3, InputArgument a4, InputArgument a5, InputArgument a6, InputArgument a7, InputArgument a8, InputArgument a9, InputArgument a10) { ViNative(h, new InputArgument[] { a1, a2, a3, a4, a5, a6, a7, a8, a9, a10 }); }
    public static void ViNative11(Hash h, InputArgument a1, InputArgument a2, InputArgument a3, InputArgument a4, InputArgument a5, InputArgument a6, InputArgument a7, InputArgument a8, InputArgument a9, InputArgument a10, InputArgument a11) { ViNative(h, new InputArgument[] { a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, a11 }); }
    public static void ViNative12(Hash h, InputArgument a1, InputArgument a2, InputArgument a3, InputArgument a4, InputArgument a5, InputArgument a6, InputArgument a7, InputArgument a8, InputArgument a9, InputArgument a10, InputArgument a11, InputArgument a12) { ViNative(h, new InputArgument[] { a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, a11, a12 }); }
    public static void ViNative13(Hash h, InputArgument a1, InputArgument a2, InputArgument a3, InputArgument a4, InputArgument a5, InputArgument a6, InputArgument a7, InputArgument a8, InputArgument a9, InputArgument a10, InputArgument a11, InputArgument a12, InputArgument a13) { ViNative(h, new InputArgument[] { a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, a11, a12, a13 }); }
    public static void ViNative14(Hash h, InputArgument a1, InputArgument a2, InputArgument a3, InputArgument a4, InputArgument a5, InputArgument a6, InputArgument a7, InputArgument a8, InputArgument a9, InputArgument a10, InputArgument a11, InputArgument a12, InputArgument a13, InputArgument a14) { ViNative(h, new InputArgument[] { a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, a11, a12, a13, a14 }); }
    public static void ViNative15(Hash h, InputArgument a1, InputArgument a2, InputArgument a3, InputArgument a4, InputArgument a5, InputArgument a6, InputArgument a7, InputArgument a8, InputArgument a9, InputArgument a10, InputArgument a11, InputArgument a12, InputArgument a13, InputArgument a14, InputArgument a15) { ViNative(h, new InputArgument[] { a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, a11, a12, a13, a14, a15 }); }
    public static void ViNative16(Hash h, InputArgument a1, InputArgument a2, InputArgument a3, InputArgument a4, InputArgument a5, InputArgument a6, InputArgument a7, InputArgument a8, InputArgument a9, InputArgument a10, InputArgument a11, InputArgument a12, InputArgument a13, InputArgument a14, InputArgument a15, InputArgument a16) { ViNative(h, new InputArgument[] { a1, a2, a3, a4, a5, a6, a7, a8, a9, a10, a11, a12, a13, a14, a15, a16 }); }

    public static float ViArgFloat(InputArgument arg)
    {
        ulong bits = ulong.Parse(arg.ToString());
        return BitConverter.ToSingle(BitConverter.GetBytes((uint)(bits & 0xFFFFFFFFUL)), 0);
    }

    // ---- in: from the world and the screen ----

    public static PointF ViW2S(Vector3 position, bool scaleWidth)
    {
        PointF r = GTA.UI.Screen.WorldToScreen(position, scaleWidth);
        if (r.X == 0f && r.Y == 0f) return r;   // off screen
        float x0 = ViX0();
        if (x0 == 0f) return r;
        if (scaleWidth) return new PointF(r.X - x0 * (2f / 3f), r.Y);
        return new PointF(r.X - x0 * 1280f / ViRealW(), r.Y);
    }

    // ---- full-screen effects, unframed ----

    public static void GTA6Hud__DrawEdgeGlow(H hud, Color colour, float refDepth, int bandCount, int peakAlpha)
    {
        _viFrameReal++;
        try { ViCore__DrawEdgeGlow(hud, colour, refDepth, bandCount, peakAlpha); }
        finally { _viFrameReal--; }
    }

    public static void ViCore__DrawEdgeGlow(H hud, Color colour, float refDepth, int bandCount, int peakAlpha) { }

    public static void GTA6Hud__DrawWheelVignette(H hud)
    {
        _viFrameReal++;
        try { ViCore__DrawWheelVignette(hud); }
        finally { _viFrameReal--; }
    }

    public static void ViCore__DrawWheelVignette(H hud) { }

    // ---- the side bars: world markers stay drawable across the whole screen ----

    // the screen's left edge in frame sprite units (the "x > 0" test RunOpenTrunk and DrawFootWaypointCore make)
    public static float ViSideLeft() { return -ViX0() * (2f / 3f); }

    // the screen's right edge in frame canvas px (DrawFootWaypointCore's "x > CanvasWidth - 30")
    public static float ViScreenRight() { return ViLayW() + ViX0(); }

    // ---- the help box's bottom, for ViExtras' wanted box ----

    public static void GTA6Hud__UpdateAndDrawHelpText(H hud)
    {
        _viInHelp = true;
        try { ViCore__UpdateAndDrawHelpText(hud); }
        finally { _viInHelp = false; }
    }

    public static void ViCore__UpdateAndDrawHelpText(H hud) { }

    public static void GTA6Hud__RoundPanel(H hud, float x, float y, float w, float h, float r, Color color)
    {
        if (_viInHelp)
        {
            int now = Game.GameTime;
            _viHelpBottom = now == _viHelpAt ? Math.Max(_viHelpBottom, y + h) : y + h;
            _viHelpAt = now;
        }
        ViCore__RoundPanel(hud, x, y, w, h, r, color);
    }

    public static void ViCore__RoundPanel(H hud, float x, float y, float w, float h, float r, Color color) { }
}
