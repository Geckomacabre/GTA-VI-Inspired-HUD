// The HUD frame's layout harness (3.0, offline). See hudframe.csproj for how to run it.
//
// What it is: a static model. Each HUD block below is a rect in the canvas px the mods lay out in (1080 high), with the
// anchor its drawing code uses (Lay.U / RU / CU / CanvasWidth in GTA6Hud, Canvas.W in ViExtras, ViMinimap's window
// maths) and the numbers from GTA6Hud.ini / MiniMap.settings / the ViExtras source (named per block). Where the block
// lands on a screen comes from the shipped frame math (HudFrame.cs, compiled in), the way the patched code applies it:
// laid out in LayoutW, drawn at x + X0; world markers and full-screen fills are not moved. GTA6Hud's and ViMinimap's IL
// copies of the formulas are checked against HudFrame by reflection first.
//
// It doesn't run the mods' drawing code (that needs the game): a block whose code places it differently from what's
// written here is not caught. Text widths are GDI estimates of the game's fonts (Chalet / the picture fonts), not the
// game's own measure.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using ViExtras;

static class Program
{
    const float U = 1.6023738f;   // GTA6Hud's Lay.U: its 1200-wide reference to canvas px
    enum A { Left, Right, Centre, Map, World, Fill }

    sealed class El
    {
        public string Mod, Name; public A Anchor;
        public float X, Y, W, H;          // Left: x from the layout's left; Right: x = distance from the right edge to the block's right; Centre: x = offset of the block's centre from the middle
        public string[] Text = new string[0]; public float Cap = 15f; public float TextW;   // TextW: room for one line (0: the block's width)
        public El(string mod, string name, A a, float x, float y, float w, float h) { Mod = mod; Name = name; Anchor = a; X = x; Y = y; W = w; H = h; }
    }

    static readonly Dictionary<string, Color> ModColour = new Dictionary<string, Color>
    {
        ["GTA6Hud"] = Color.FromArgb(230, 70, 160, 255), ["ViExtras"] = Color.FromArgb(230, 255, 150, 40),
        ["ViMinimap"] = Color.FromArgb(230, 60, 210, 120), ["world"] = Color.FromArgb(230, 255, 60, 200), ["fill"] = Color.FromArgb(60, 255, 255, 255),
    };

    static List<El> Layout()
    {
        var l = new List<El>();
        // GTA6Hud [TopLeft]: badge at BadgeX 19.9 (size 16.2), bars from BarInnerX 39, 85.5 long, rows 13.7 .. 70.1 (+ bar height)
        l.Add(new El("GTA6Hud", "status bars", A.Left, U * (19.9f - 8.1f), U * 5.6f, U * (39f + 85.5f - 11.8f), U * (70.1f + 16.2f - 5.6f)));
        // [TopRight]: RightEdge 1188 (RU: 12 ref px in from the right), StackTop 22, stars 6 x 22.6, then the cash / ammo / gun rows
        var tr = new El("GTA6Hud", "stars + money", A.Right, U * 12f, U * 22f, U * 150f, U * (16.5f + 7f + 25f + 7f + 17f + 7f + 20f));
        tr.Text = new[] { "$1,250,000" }; tr.Cap = 13.7f * U; l.Add(tr);
        // [HelpText] X 14, Top 96; GTA6Hud redraws the game's help box there (Notifications' width)
        var help = new El("GTA6Hud", "help box", A.Left, U * 14f, U * 96f, U * 227f, U * 62f);
        help.Text = new[] { "Press ~INPUT_CONTEXT~ to buy a SNACK.", "Vehicles you steal can be sold at a fence." }; help.Cap = 11f * U; help.TextW = U * (227f - 24f); l.Add(help);
        // [Notifications] X 14, Top 180, W 227, 4 visible
        var note = new El("GTA6Hud", "notifications", A.Left, U * 14f, U * 180f, U * 227f, U * 3f * 31f);
        note.Text = new[] { "You picked up a SNACK", "Not enough cash", "Vehicle registered" }; note.Cap = 11f * U; note.TextW = U * (227f - 24f); l.Add(note);
        // right-hand prompts: DrawHint(CanvasWidth - U(24), U(595 / 625 / 654))
        var pr = new El("GTA6Hud", "prompts", A.Right, U * 24f, U * 588f, U * 160f, U * 76f);
        pr.Text = new[] { "WEAPONS 1 / 2", "USE", "BACK" }; pr.Cap = 15f; pr.TextW = U * 130f; l.Add(pr);
        // "Crime reported": CanvasWidth - U(20), U(260), right-aligned
        var cr = new El("GTA6Hud", "crime reported", A.Right, U * 20f, U * 256f, U * 120f, U * 14f);
        cr.Text = new[] { "Crime reported" }; cr.Cap = 15f; l.Add(cr);
        // the weapon wheel: centred
        l.Add(new El("GTA6Hud", "weapon wheel", A.Centre, 0f, 540f - 300f, 600f, 600f));
        // the minimap column: ViMinimap's map (302 x 168.5 at 1080p, Gta6Size=1) and GTA6Hud's vehicle card over it
        l.Add(new El("ViMinimap", "minimap", A.Map, 0f, 0f, 302f, 168.5f));
        var card = new El("GTA6Hud", "vehicle card", A.Map, 0f, U * 8f, 302f, U * (9f + 15f + 5f + 15f + 28f + 9f));
        card.Text = new[] { "INFERNUS", "PEGASSI" }; card.Cap = 15f * U * 0.66f; card.TextW = 302f - 24f; l.Add(card);
        // ViExtras: WantedBox (Left 32, Top 26.7 vh, the star at 377), the compass strip (Y 30.8, 290 px either side of
        // the middle, letters 26.5 under it, the distance 36.5 under them), the district title (cap 21 at 134, centred)
        var wb = new El("ViExtras", "wanted box", A.Left, 32f, 26.7f * 10.8f, 405f, 120f);
        wb.Text = new[] { "WANTED", "Witness reported a vehicle theft" }; wb.Cap = 16f; wb.TextW = 405f - 33f; l.Add(wb);
        l.Add(new El("ViExtras", "compass strip", A.Centre, 0f, 30.8f - 12f, 580.6f, 12f + 26.5f + 36.5f + 16f));
        var dt = new El("ViExtras", "district title", A.Centre, 0f, 134f - 4f, 600f, 29f);
        dt.Text = new[] { "PACIFIC BLUFFS" }; dt.Cap = 21f; l.Add(dt);
        // the nitrous hint: left at GTA6Hud's map's left (Nitrous.DrawHint), 10.5 cqh down
        l.Add(new El("ViExtras", "nitrous hint", A.Map, 0f, -1f, 220f, 30f));
        // things placed from the world (screen fractions), and a full-screen fill (the vignette / cinema bars)
        l.Add(new El("world", "marker over a ped", A.World, 0.06f, 0.48f, 40f, 40f));
        l.Add(new El("world", "door prompt", A.World, 0.52f, 0.58f, 40f, 40f));
        l.Add(new El("world", "pickup", A.World, 0.95f, 0.44f, 40f, 40f));
        l.Add(new El("fill", "vignette", A.Fill, 0f, 0f, 0f, 0f));
        return l;
    }

    // where a block lands on a W x H screen (in canvas px of the whole screen, 1080 high), with the frame mode
    static RectangleF Place(El e, float aspect, int mode, float safe)
    {
        float lw = HudFrame.LayoutW(aspect, mode), x0 = HudFrame.X0(aspect, mode), sw = HudFrame.ScreenW(aspect);
        switch (e.Anchor)
        {
            case A.Left: return new RectangleF(e.X + x0, e.Y, e.W, e.H);
            case A.Right: return new RectangleF(lw - e.X - e.W + x0, e.Y, e.W, e.H);
            case A.Centre: return new RectangleF(lw * 0.5f + e.X - e.W * 0.5f + x0, e.Y, e.W, e.H);
            case A.World: return new RectangleF(e.X * sw - e.W * 0.5f, e.Y * 1080f - e.H * 0.5f, e.W, e.H);
            case A.Fill: return new RectangleF(0f, 0f, sw, 1080f);
            case A.Map:
            {
                // ViMinimap (window px -> canvas px): x = W(1-safe)/2 + 4u - m, then + MinimapShift; the map inside m
                float u = 1.5f;   // window px per unit at 1080 high, in canvas px
                RectangleF map = MinimapRect(aspect, mode, safe);
                if (e.Name == "minimap") return map;
                if (e.Name == "nitrous hint") return new RectangleF(GtaColumnLeft(aspect, mode, safe), 10.5f * 10.8f, e.W, e.H);
                // GTA6Hud's column: its own left (CanvasWidth (1-safe)/2 + 6, + X0), over the map's top
                float left = GtaColumnLeft(aspect, mode, safe);
                return new RectangleF(left, map.Top - e.Y - e.H, e.W, e.H);
            }
        }
        return RectangleF.Empty;
    }

    // GTA6Hud's column left (its map-stack left: Lay.CanvasWidth (1 - safe) / 2 + 6, drawn + X0)
    static float GtaColumnLeft(float aspect, int mode, float safe) => HudFrame.LayoutW(aspect, mode) * (1f - safe) * 0.5f + 6f + HudFrame.X0(aspect, mode);

    // ViMinimap's map rect in canvas px, from its window maths at a 1080-high window of this shape
    static RectangleF MinimapRect(float aspect, int mode, float safe)
    {
        int clientH = 1080, clientW = (int)Math.Round(1080 * aspect);
        float unit = clientH / 720f;
        int pw = (int)Math.Round(201.33333f * unit), ph = (int)Math.Round(112.33333f * unit), m = (int)Math.Ceiling(11f * unit);
        int x = (int)Math.Round(clientW * (1f - safe) * 0.5f + 4f * unit) - m;
        int y = clientH - (int)Math.Round(clientH * (1f - safe) * 0.5f + 8.5f * unit) - ph - m;
        x += HudFrame.MinimapShift(clientW, clientH, safe, mode);
        return new RectangleF(x + m, y + m, pw, ph);
    }

    static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : "renders";
        Directory.CreateDirectory(outDir);
        int bad = CheckCopies(args.Length > 1 ? args[1] : null, args.Length > 2 ? args[2] : null);

        var sizes = new[] { (1920, 1080), (2560, 1080), (3440, 1440), (5120, 1440), (1920, 1200), (1600, 1200) };
        var report = new List<string>();
        foreach (var (w, h) in sizes)
            foreach (float safe in new[] { 1f, 0.9f })
            {
                foreach (int mode in new[] { HudFrame.Off, HudFrame.Auto })
                {
                    string tag = $"{w}x{h}_{(mode == HudFrame.Off ? "before" : "after")}" + (safe < 1f ? "_safe90" : "");
                    var issues = Render(Path.Combine(outDir, tag + ".png"), w, h, mode, safe);
                    report.Add(tag + ": " + (issues.Count == 0 ? "ok" : string.Join("; ", issues)));
                }
            }
        File.WriteAllLines(Path.Combine(outDir, "report.txt"), report);
        foreach (string r in report) Console.WriteLine(r);
        return bad;
    }

    static List<string> Render(string path, int w, int h, int mode, float safe)
    {
        float aspect = (float)w / h, k = h / 1080f, sw = HudFrame.ScreenW(aspect);
        var issues = new List<string>();
        var els = Layout();
        var placed = els.Select(e => (e, r: Place(e, aspect, mode, safe))).ToList();
        int scale = w > 2600 ? 2 : 1;   // the wide ones at half size, to keep the files small
        using (var bmp = new Bitmap(w / scale, h / scale))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.FromArgb(255, 34, 38, 46));
            float px = k / scale;
            Func<RectangleF, RectangleF> toPx = r => new RectangleF(r.X * px, r.Y * px, r.Width * px, r.Height * px);
            // the 16:9 frame, and GTA's safe zone inside it (or the screen)
            float x0 = HudFrame.X0(aspect, mode), lw = HudFrame.LayoutW(aspect, mode);
            using (var pen = new Pen(Color.FromArgb(160, 255, 255, 255), 2f) { DashStyle = DashStyle.Dash })
                g.DrawRectangle(pen, x0 * px, 1, lw * px - 2, h / scale - 2);
            float m = (1f - safe) * 0.5f;
            using (var pen = new Pen(Color.FromArgb(90, 255, 255, 0), 1f) { DashStyle = DashStyle.Dot })
                g.DrawRectangle(pen, (x0 + lw * m) * px, 1080f * m * px, lw * (1 - 2 * m) * px, 1080f * (1 - 2 * m) * px);
            using (var f = new Font("Segoe UI", Math.Max(9f, 12f * px), FontStyle.Bold, GraphicsUnit.Pixel))
            {
                foreach (var (e, r) in placed)
                {
                    var c = ModColour[e.Mod];
                    var pr = toPx(r);
                    if (e.Anchor == A.Fill)
                    {
                        using (var b = new LinearGradientBrush(new RectangleF(pr.X, pr.Y, pr.Width + 1, pr.Height + 1), Color.FromArgb(70, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 0f))
                            g.FillRectangle(b, pr.X, pr.Y, pr.Width * 0.08f, pr.Height);
                        using (var b = new LinearGradientBrush(new RectangleF(pr.Right - pr.Width * 0.08f - 1, pr.Y, pr.Width * 0.08f + 2, pr.Height), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(70, 0, 0, 0), 0f))
                            g.FillRectangle(b, pr.Right - pr.Width * 0.08f, pr.Y, pr.Width * 0.08f, pr.Height);
                        continue;
                    }
                    using (var b = new SolidBrush(Color.FromArgb(70, c)))
                        if (e.Anchor == A.World) g.FillEllipse(b, pr); else g.FillRectangle(b, pr);
                    using (var pen = new Pen(c, 1.5f))
                        if (e.Anchor == A.World) g.DrawEllipse(pen, pr); else g.DrawRectangle(pen, pr.X, pr.Y, pr.Width, pr.Height);
                    using (var b = new SolidBrush(Color.White))
                        g.DrawString(e.Name, f, b, pr.X + 2, pr.Bottom + 1);
                    // in bounds: on the screen and, for the HUD, inside the frame
                    if (e.Anchor != A.World && (r.Left < -0.5f || r.Right > sw + 0.5f || r.Top < -0.5f || r.Bottom > 1080.5f))
                        issues.Add(e.Name + " off the screen");
                    if (mode != HudFrame.Off && e.Anchor != A.World && (r.Left < x0 - 0.5f || r.Right > x0 + lw + 0.5f))
                        issues.Add(e.Name + " outside the frame");
                }
            }
            // the map and GTA6Hud's column must agree (the card over the map)
            var map = placed.First(p => p.e.Name == "minimap").r;
            var crd = placed.First(p => p.e.Name == "vehicle card").r;
            if (Math.Abs(map.Left - crd.Left) > 1.5f) issues.Add($"card {crd.Left - map.Left:0.#} px off the map's left");
            // block overlaps (the help box and notifications are meant to stack, not overlap)
            var hud = placed.Where(p => p.e.Anchor != A.World && p.e.Anchor != A.Fill && p.e.Name != "weapon wheel").ToList();
            for (int i = 0; i < hud.Count; i++)
                for (int j = i + 1; j < hud.Count; j++)
                {
                    var a = hud[i].r; a.Intersect(hud[j].r);
                    if (a.Width > 1f && a.Height > 1f) issues.Add("overlap: " + hud[i].e.Name + " / " + hud[j].e.Name);
                }
            using (var f = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var b = new SolidBrush(Color.White))
                g.DrawString($"{w}x{h}  {(mode == HudFrame.Off ? "before (frame off)" : "after (HudFrame = Auto)")}  safe {safe:0.00}  X0 {x0:0.#} canvas px", f, b, 8, h / scale - 24);
            bmp.Save(path, ImageFormat.Png);
        }
        return issues;
    }

    // GTA6Hud's chain step 28 helper and ViMinimap's stub carry their own copies of the formulas: same answers?
    static int CheckCopies(string helper, string stub)
    {
        int bad = 0;
        var aspects = new List<float>();
        for (float a = 1.2f; a < 4.0f; a += 0.003f) aspects.Add(a);
        aspects.AddRange(new[] { 16f / 9f, 16f / 9f * 1.01f, 16f / 9f * 1.0101f, 16f / 9f * 1.0099f, 21f / 9f, 32f / 9f, 16f / 10f, 4f / 3f, 2560f / 1080f, 3440f / 1440f, 5120f / 1440f });
        if (helper != null && File.Exists(helper))
        {
            Type t = Assembly.LoadFrom(helper).GetType("ViHudFrame", true);
            var framed = t.GetMethod("ViFramedFor", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            int n = 0;
            foreach (float a in aspects)
                foreach (int mode in new[] { 0, 1, 2 })
                {
                    bool mine = (bool)framed.Invoke(null, new object[] { a, mode });
                    if (mine != HudFrame.Framed(a, mode)) { bad++; Console.WriteLine($"GTA6Hud step 28: framed({a}, {mode}) = {mine}, HudFrame says {!mine}"); }
                    n++;
                }
            // the ini parse too
            var parse = t.GetMethod("ViFrameParseIni", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            string tmp = Path.GetTempFileName();
            foreach (var (text, want) in new[] { ("[Ultrawide]\nHudFrame = Off\n", 2), ("[Ultrawide]\nHudFrame=On\n", 1), ("[Ultrawide]\nHudFrame = Auto\n", 0), ("[Other]\nHudFrame = Off\n", 0), ("", 0) })
            {
                File.WriteAllText(tmp, text);
                int got = (int)parse.Invoke(null, new object[] { tmp }), ref_ = HudFrame.ReadMode(tmp);
                if (got != want || ref_ != want) { bad++; Console.WriteLine($"ini parse: {text.Replace("\n", " | ")} -> step 28 {got}, HudFrame {ref_}, want {want}"); }
            }
            File.Delete(tmp);
            Console.WriteLine($"GTA6Hud step 28's frame test agrees with HudFrame: {n} cases, {bad} different");
        }
        if (stub != null && File.Exists(stub))
        {
            Type t = Assembly.LoadFrom(stub).GetType("MiniMap", true);
            var shift = t.GetMethod("ViMinimapShift", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            int n = 0, before = bad;
            foreach (var (w, h) in new[] { (1920, 1080), (2560, 1080), (3440, 1440), (5120, 1440), (1920, 1200), (1600, 1200), (3840, 1080), (1940, 1080), (1939, 1080), (2580, 1080) })
                foreach (float safe in new[] { 1f, 0.95f, 0.9f, 0.4f })
                    foreach (int mode in new[] { 0, 1, 2 })
                    {
                        int mine = (int)shift.Invoke(null, new object[] { w, h, safe, mode });
                        if (mine != HudFrame.MinimapShift(w, h, safe, mode)) { bad++; Console.WriteLine($"ViMinimap: shift({w}x{h}, {safe}, {mode}) = {mine}, HudFrame {HudFrame.MinimapShift(w, h, safe, mode)}"); }
                        n++;
                    }
            Console.WriteLine($"ViMinimap's shift agrees with HudFrame: {n} cases, {bad - before} different");
            // and ViSubmit's safe-zone read-back: x = round(W(1-s)/2 + 4u) - m  ->  s
            int rb = 0;
            foreach (var (w, h) in new[] { (2560, 1080), (3440, 1440), (5120, 1440) })
                foreach (float s in new[] { 1f, 0.95f, 0.9f })
                {
                    float unit = h / 720f; int m = (int)Math.Ceiling(11f * unit);
                    int x = (int)Math.Round(w * (1f - s) * 0.5f + 4f * unit) - m;
                    float back = 1f - 2f * (x + m - 4f * unit) / w;
                    int d = Math.Abs(HudFrame.MinimapShift(w, h, back, 0) - HudFrame.MinimapShift(w, h, s, 0));
                    if (d > 1) { bad++; rb++; Console.WriteLine($"safe read-back {w}x{h} {s}: {back} ({d} px)"); }
                }
            Console.WriteLine("ViMinimap's safe-zone read-back: " + (rb == 0 ? "within 1 px" : rb + " cases off"));
        }
        return bad;
    }
}
