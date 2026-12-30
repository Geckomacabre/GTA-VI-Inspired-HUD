using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using GTA.Native;
using GTA.UI;

namespace ViExtras
{
    /// <summary>
    /// Everything the extras draw goes through here.
    ///
    /// Units are "canvas pixels": the screen is 1080 tall and 1080 x aspect wide,
    /// so 1vh in vice_hud's CSS is 10.8 here.
    ///
    /// The art (scripts\ViExtras\Art) is packed into game texture dictionaries
    /// (vix_<group>.ytd, in the vihudfonts pack; tools/build_txd.py) and drawn
    /// with the game's own DRAW_SPRITE, the way GTA6Hud draws its main HUD.
    /// Script Hook V's file textures (CustomSprite) are only a fallback for
    /// pictures made at run time, and never on GTA V Enhanced: there Script
    /// Hook V stops the game once about 32 of them exist, and GTA6Hud uses
    /// those up by itself.
    /// </summary>
    internal static class Canvas
    {
        public const float H = 1080f;
        private const float ToSprite = 720f / 1080f;

        // The screen's shape (GET_ASPECT_RATIO) is asked about once a frame: every
        // picture and rect drawn reads W, a few hundred a frame. Not by frame
        // number: GET_FRAME_COUNT is a native call too, as dear as the one it would save.
        private const long AspectMs = 8;
        private static float _w;
        private static long _wAt = -AspectMs;

        /// <summary>
        /// The canvas width the HUD lays out in: the screen's (1080 x its shape), or 1920 when the HUD frame (HudFrame:
        /// GTA6Hud.ini [Ultrawide] HudFrame, Auto by default) keeps the HUD in a centred 16:9 frame on a wider screen.
        /// Everything drawn through Canvas is moved over by X0 then, so a right-anchored picture sits at the frame's edge.
        /// RealW is the whole screen's width (full-screen fills, and anything placed from the world, use it: FromScreen).
        /// </summary>
        public static float W
        {
            get
            {
                Refresh();
                return _framed ? HudFrame.FrameW : _w;
            }
        }

        public static float RealW
        {
            get
            {
                Refresh();
                return _w;
            }
        }

        /// <summary>True while the HUD lays out in the centred 16:9 frame (HudFrame).</summary>
        public static bool Framed
        {
            get
            {
                Refresh();
                return _framed;
            }
        }

        /// <summary>How far the 16:9 frame's left edge is in from the screen's (0 unframed).</summary>
        public static float X0
        {
            get
            {
                Refresh();
                return _framed ? (_w - HudFrame.FrameW) * 0.5f : 0f;
            }
        }

        /// <summary>A screen x (canvas px of the whole screen, e.g. WorldToScreen x 1.5) as a frame x.</summary>
        public static float FromScreen(float x) => x - X0;

        /// <summary>The whole screen's left edge in frame coordinates (for full-screen fills, with RealW).</summary>
        public static float FullLeft => -X0;

        private static int _frameMode = -1;
        private static bool _framed;

        private static void Refresh()
        {
            long now = RealTime.Ms;
            if (now - _wAt < AspectMs) return;
            _wAt = now;
            float aspect = Screen.AspectRatio;
            _w = HudFrame.ScreenW(aspect);
            if (_frameMode < 0 && Paths.Scripts != null)
            {
                // one switch for the whole HUD (GTA6Hud, ViExtras, ViCustoms, ViMinimap): GTA6Hud.ini [Ultrawide] HudFrame
                _frameMode = HudFrame.ReadMode(System.IO.Path.Combine(Paths.Scripts, "GTA6Hud.ini"));
            }
            _framed = HudFrame.Framed(aspect, _frameMode < 0 ? HudFrame.Auto : _frameMode);
        }

        private sealed class Tex
        {
            public CustomSprite Sprite;
            public int W, H;                       // the picture as asked for
            public int PadL, PadT, PadR, PadB;     // transparent margin added round it
        }

        private static readonly Dictionary<string, Tex> Sprites = new Dictionary<string, Tex>(StringComparer.OrdinalIgnoreCase);

        // Script Hook V on GTA V Enhanced (DirectX 12) cannot make a texture whose
        // width or height is not a multiple of 4, and stops the game when asked to
        // ("directx texture ... creation failed"). Legacy does not mind. Any such
        // picture is drawn from a copy with a transparent margin that brings both
        // sides up to a multiple of 4, placed so the picture itself lands exactly
        // where it would have.
        private static Tex Get(string path)
        {
            if (Sprites.TryGetValue(path, out Tex t)) return t;
            t = new Tex();
            string use = path;
            if (PngSize(path, out int w, out int h))
            {
                t.W = w;
                t.H = h;
                int w4 = (w + 3) & ~3, h4 = (h + 3) & ~3;
                if (w4 != w || h4 != h)
                {
                    t.PadL = (w4 - w) / 2; t.PadR = w4 - w - t.PadL;
                    t.PadT = (h4 - h) / 2; t.PadB = h4 - h - t.PadT;
                    try { use = Padded(path, t); }
                    catch (Exception ex)
                    {
                        Log.Write("Canvas", "could not pad " + path + ": " + ex.Message);
                        t.PadL = t.PadR = t.PadT = t.PadB = 0;
                    }
                }
            }
            t.Sprite = new CustomSprite(use, SizeF.Empty, PointF.Empty);
            Sprites[path] = t;
            return t;
        }

        // A PNG's size from its header, without decoding it.
        private static bool PngSize(string path, out int w, out int h)
        {
            w = h = 0;
            try
            {
                using (var f = File.OpenRead(path))
                {
                    var b = new byte[24];
                    if (f.Read(b, 0, 24) < 24 || b[0] != 0x89 || b[1] != (byte)'P') return false;
                    w = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
                    h = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
                    return w > 0 && h > 0;
                }
            }
            catch { return false; }
        }

        private static string Padded(string path, Tex t)
        {
            var info = new FileInfo(path);
            string key = path.ToLowerInvariant() + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
            string name = "pad_" + ((uint)key.GetHashCode()).ToString("x8") + "_" + Path.GetFileName(path);
            return Cache.MakeOnce(name, bmp =>
            {
                using (var src = new Bitmap(path))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(src, new Rectangle(t.PadL, t.PadT, t.W, t.H), 0, 0, t.W, t.H, GraphicsUnit.Pixel);
                }
            }, t.W + t.PadL + t.PadR, t.H + t.PadT + t.PadB);
        }

        public static bool Exists(string path) => Sprites.ContainsKey(path) || File.Exists(path);

        public static readonly bool Enhanced = IsEnhanced();

        private static bool IsEnhanced()
        {
            try { return System.Diagnostics.Process.GetCurrentProcess().ProcessName.IndexOf("Enhanced", StringComparison.OrdinalIgnoreCase) >= 0; }
            catch { return false; }
        }

        private static readonly Dictionary<string, bool> Dicts = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, int> DictChecked = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        internal static bool DictReady(string txd)
        {
            int now = RealTime.Tick;
            if (Dicts.TryGetValue(txd, out bool ready) && ready)
            {
                if (DictChecked.TryGetValue(txd, out int at) && now - at < 1000) return true;
                DictChecked[txd] = now;
                if (Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, txd)) return true;
                Log.Write("Canvas", txd + " was dropped by the game (Alt-Tab?); asking for it again");
            }
            Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, txd, false);
            ready = Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, txd);
            Dicts[txd] = ready;
            return ready;
        }

        private static bool _warnedFallback;

        /// <summary>Draws an image file. x/y is the top-left corner unless centred.</summary>
        public static void Image(string path, float x, float y, float w, float h, Color color, bool centered = false, float rotation = 0f)
        {
            if (w <= 0f || h <= 0f || color.A == 0) return;
            if (Art.Native(path, out string txd, out string tex))
            {
                if (!DictReady(txd)) return;
                float cx = (centered ? x : x + w * 0.5f) + X0, cy = centered ? y : y + h * 0.5f, sw = RealW;
                Function.Call(Hash.DRAW_SPRITE, txd, tex, cx / sw, cy / H, w / sw, h / H, rotation,
                    (int)color.R, (int)color.G, (int)color.B, (int)color.A, false);
                return;
            }
            if (Enhanced)
            {
                if (!_warnedFallback) { _warnedFallback = true; Log.Write("Canvas", "not drawn on Enhanced (no texture dictionary): " + path); }
                return;
            }
            Tex t = Get(path);
            if (t.PadL + t.PadR + t.PadT + t.PadB > 0)
            {
                // The margin is drawn at the picture's own scale, round it.
                float sx = w / t.W, sy = h / t.H;
                if (centered)
                {
                    x += (t.PadR - t.PadL) * 0.5f * sx;
                    y += (t.PadB - t.PadT) * 0.5f * sy;
                }
                else
                {
                    x -= t.PadL * sx;
                    y -= t.PadT * sy;
                }
                w += (t.PadL + t.PadR) * sx;
                h += (t.PadT + t.PadB) * sy;
            }
            CustomSprite s = t.Sprite;
            s.Centered = centered;
            s.Position = new PointF((x + X0) * ToSprite, y * ToSprite);
            s.Size = new SizeF(w * ToSprite, h * ToSprite);
            s.Color = color;
            s.Rotation = rotation;
            s.ScaledDraw();
        }

        public static void Rect(float x, float y, float w, float h, Color color)
        {
            if (w <= 0f || h <= 0f || color.A == 0) return;
            float sw = RealW;
            x += X0;
            Function.Call(Hash.DRAW_RECT, (x + w * 0.5f) / sw, (y + h * 0.5f) / H, w / sw, h / H,
                (int)color.R, (int)color.G, (int)color.B, (int)color.A, false);
        }

        /// <summary>
        /// Draws part of a packed picture: the rectangle u0..u1, v0..v1 of it (0..1)
        /// into x, y, w, h. How a picture is clipped at a list's edge.
        /// </summary>
        public static void ImagePart(string path, float x, float y, float w, float h, float u0, float v0, float u1, float v1, Color color)
        {
            if (w <= 0f || h <= 0f || color.A == 0 || u1 <= u0 || v1 <= v0) return;
            if (!Art.Native(path, out string txd, out string tex) || !DictReady(txd)) return;
            float sw = RealW;
            x += X0;
            Function.Call(Hash.DRAW_SPRITE_ARX_WITH_UV, txd, tex, (x + w * 0.5f) / sw, (y + h * 0.5f) / H, w / sw, h / H,
                u0, v0, u1, v1, 0f, (int)color.R, (int)color.G, (int)color.B, (int)color.A, false);
        }

        /// <summary>
        /// Draws part of one of the game's own textures, by dictionary and name: the rectangle u0..u1, v0..v1 of it
        /// (0..1) into x, y, w, h. Nothing of the game's is copied: it is drawn from where the game keeps it.
        /// </summary>
        public static void GamePart(string txd, string tex, float x, float y, float w, float h, float u0, float v0, float u1, float v1, Color color, float rotation = 0f)
        {
            if (w <= 0f || h <= 0f || color.A == 0 || u1 <= u0 || v1 <= v0 || !DictReady(txd)) return;
            float sw = RealW;
            x += X0;
            Function.Call(Hash.DRAW_SPRITE_ARX_WITH_UV, txd, tex, (x + w * 0.5f) / sw, (y + h * 0.5f) / H, w / sw, h / H,
                u0, v0, u1, v1, rotation, (int)color.R, (int)color.G, (int)color.B, (int)color.A, false);
        }

        /// <summary>Asks for one of the game's texture dictionaries; true once it can be drawn from.</summary>
        public static bool GameDictReady(string txd) => DictReady(txd);

        public static Color Alpha(Color c, float a) => Color.FromArgb((int)Num.Clamp(c.A * a, 0f, 255f), c.R, c.G, c.B);
    }

    /// <summary>Files the extras make at run time, kept in %TEMP%\ViExtras.</summary>
    internal static class Cache
    {
        public static readonly string Dir = Path.Combine(Path.GetTempPath(), "ViExtras");

        public static string MakeOnce(string name, Action<Bitmap> paint, int w, int h)
        {
            Directory.CreateDirectory(Dir);
            string path = Path.Combine(Dir, name);
            if (!File.Exists(path))
            {
                using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    paint(bmp);
                    bmp.Save(path, ImageFormat.Png);
                }
            }
            return path;
        }
    }

    internal enum Face { Regular, Medium, Bold }
    internal enum Align { Left, Center, Right }

    /// <summary>
    /// Text in GTA Art Deco, the face vice_hud uses. Each string is drawn once
    /// with GDI+ into a white PNG, then tinted and scaled like any other image.
    /// </summary>
    internal static class Text
    {
        private const float Em = 96f;      // raster size of the cached strings
        private const int Pad = 6;

        private sealed class Img
        {
            public string Path;
            public float W, H;         // bitmap size, raster pixels
            public float Advance;      // pen advance of the whole string, raster pixels
            public float Ascent, Descent;
        }

        private static readonly Dictionary<string, Img> Strings = new Dictionary<string, Img>();
        private static PrivateFontCollection _fonts;
        private static readonly FontFamily[] Families = new FontFamily[3];

        private static FontFamily Family(Face face)
        {
            if (_fonts == null)
            {
                _fonts = new PrivateFontCollection();
                // 3.0.2: GTA VI's own GTA Art Deco (its gfxfontlib, exported from the dump): its regular for Regular,
                // its bold for Medium and Bold (GTA VI has no medium; its bold weighs what our Medium did). Without
                // them, the earlier GTA Art Deco files.
                string[] vi = { "GTAVI-ArtDeco-Regular.ttf", "GTAVI-ArtDeco-Bold.ttf", "GTAVI-ArtDeco-Bold.ttf" };
                string[] old = { "GTAArtDecoRegular.ttf", "GTAArtDecoMedium.ttf", "GTAArtDecoBold.ttf" };
                var loaded = new Dictionary<string, FontFamily>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < 3; i++)
                {
                    string path = System.IO.Path.Combine(Paths.Root, "Fonts", vi[i]);
                    if (!File.Exists(path)) path = System.IO.Path.Combine(Paths.Root, "Fonts", old[i]);
                    if (loaded.TryGetValue(path, out FontFamily same)) { Families[i] = same; continue; }
                    // the collection lists its families by name, not in the order added: the new one is the one
                    // whose name wasn't there before
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (FontFamily f in _fonts.Families) seen.Add(f.Name);
                    if (File.Exists(path)) _fonts.AddFontFile(path);
                    Families[i] = null;
                    foreach (FontFamily f in _fonts.Families) if (!seen.Contains(f.Name)) Families[i] = f;
                    if (Families[i] != null) loaded[path] = Families[i];
                }
                // All three files can share one family name; then match by style below.
                for (int i = 0; i < 3; i++)
                    if (Families[i] == null) Families[i] = _fonts.Families.Length > 0 ? _fonts.Families[0] : FontFamily.GenericSansSerif;
            }
            return Families[(int)face];
        }

        private static FontStyle Style(Face face, FontFamily fam)
        {
            // When the three files register as separate families, Regular is right
            // for each; when they share one, ask for Bold the GDI+ way.
            if (face == Face.Bold && fam.IsStyleAvailable(FontStyle.Bold) && Families[0] == Families[2]) return FontStyle.Bold;
            return fam.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold;
        }

        private static readonly Dictionary<string, FontFamily> SystemFamilies = new Dictionary<string, FontFamily>(StringComparer.OrdinalIgnoreCase);

        // An installed font by name ("Bahnschrift", "Arial"), or GTA Art Deco when it is missing.
        private static FontFamily SystemFamily(string name)
        {
            if (!SystemFamilies.TryGetValue(name, out FontFamily fam))
            {
                try { fam = new FontFamily(name); } catch { fam = null; }
                SystemFamilies[name] = fam;
            }
            return fam;
        }

        private static Img Get(string s, Face face, float spacingEm, string system = null, bool bold = false)
        {
            string key = "v2|" + (int)face + "|" + (system ?? "") + "|" + (bold ? "b" : "") + "|" + spacingEm.ToString("0.###") + "|" + s;
            if (Strings.TryGetValue(key, out Img img)) return img;

            FontFamily fam = system != null ? SystemFamily(system) : null;
            FontStyle style;
            if (fam != null) style = bold && fam.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular;
            else
            {
                fam = Family(face);
                style = Style(face, fam);
            }
            float emH = fam.GetEmHeight(style);
            float ascent = fam.GetCellAscent(style) * Em / emH;
            float descent = fam.GetCellDescent(style) * Em / emH;

            var fmt = (StringFormat)StringFormat.GenericTypographic.Clone();
            fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoClip;
            var pens = new float[s.Length];
            float pen = 0f;
            using (var probe = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(probe))
            using (var font = new System.Drawing.Font(fam, Em, style, GraphicsUnit.Pixel))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                for (int i = 0; i < s.Length; i++)
                {
                    pens[i] = pen;
                    pen += g.MeasureString(s[i].ToString(), font, PointF.Empty, fmt).Width + spacingEm * Em;
                }
            }

            img = new Img { Advance = pen, Ascent = ascent, Descent = descent };
            // Both sides a multiple of 4: Enhanced cannot make a texture otherwise
            // (see Canvas.Get). The extra is transparent, right and bottom.
            int w = (Math.Max(1, (int)Math.Ceiling(pen) + Pad * 2) + 3) & ~3;
            int h = ((int)Math.Ceiling(ascent + descent) + Pad * 2 + 3) & ~3;
            img.W = w;
            img.H = h;
            string name = "t_" + ((uint)key.GetHashCode()).ToString("x8") + "_" + key.Length + ".png";
            img.Path = Cache.MakeOnce(name, bmp =>
            {
                using (Graphics g = Graphics.FromImage(bmp))
                using (var path = new GraphicsPath())
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    for (int i = 0; i < s.Length; i++)
                        if (s[i] != ' ') path.AddString(s[i].ToString(), fam, (int)style, Em, new PointF(Pad + pens[i], Pad), fmt);
                    g.FillPath(Brushes.White, path);
                }
            }, w, h);
            Strings[key] = img;
            return img;
        }

        /// <summary>Width of the string at CSS font-size `size` (canvas pixels).</summary>
        public static float Measure(string s, float size, Face face = Face.Regular, float spacingEm = 0f, string system = null, bool bold = false)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            return Get(s, face, spacingEm, system, bold).Advance * size / Em;
        }

        /// <summary>Height of a CSS line box at line-height: normal.</summary>
        public static float LineHeight(float size, Face face = Face.Regular, string system = null, bool bold = false)
        {
            Img img = Get("A", face, 0f, system, bold);
            return (img.Ascent + img.Descent) * size / Em;
        }

        /// <summary>
        /// Draws `s` with its line box's top at y, like a CSS inline box at
        /// line-height: normal. x is the left edge, centre or right edge.
        /// `system` draws in an installed font instead of GTA Art Deco.
        /// </summary>
        public static void Draw(string s, float x, float y, float size, Color color, Align align = Align.Left, Face face = Face.Regular, float spacingEm = 0f, string system = null, bool bold = false)
        {
            if (string.IsNullOrEmpty(s) || color.A == 0) return;
            Img img = Get(s, face, spacingEm, system, bold);
            float k = size / Em;
            // CSS letter-spacing adds space after every letter, the last one included,
            // so a centred string sits half a spacing to the left; this matches it.
            float width = img.Advance * k;
            float left = align == Align.Center ? x - width * 0.5f : align == Align.Right ? x - width : x;
            Canvas.Image(img.Path, left - Pad * k, y - Pad * k, img.W * k, img.H * k, color);
        }

        /// <summary>Like Draw, with a soft drop shadow underneath.</summary>
        public static void DrawShadowed(string s, float x, float y, float size, Color color, Color shadow, float dx, float dy,
            Align align = Align.Left, Face face = Face.Regular, float spacingEm = 0f, string system = null, bool bold = false)
        {
            Draw(s, x + dx, y + dy, size, shadow, align, face, spacingEm, system, bold);
            Draw(s, x, y, size, color, align, face, spacingEm, system, bold);
        }
    }
}
