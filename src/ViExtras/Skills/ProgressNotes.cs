using System;
using System.Collections.Generic;
using System.Drawing;
using GTA;

namespace ViExtras
{

    internal static class ProgressNotes
    {
        private const float BoxW = 390f, BoxH = 88f, Right = 48f, Bottom = 28f;
        private const float Gauge = 72f, GaugeX = 8.5f, TextX = 90f, NameCap = 14f, Line = 30f;

        private const int SlideMs = 200, HoldMs = 3200, FadeMs = 200;
        private static readonly Color BoxColour = Color.FromArgb(120, 36, 30, 34);   // measured over sand: about (112, 100, 102)
        private static readonly Color DiscColour = Color.FromArgb(130, 62, 54, 70);

        private sealed class Note
        {
            public string Id, Name;
            public int Gain;
            public float Frac;
            public long At;
        }

        private static readonly List<Note> _queue = new List<Note>();
        internal static bool On = true;

        private static string NameOf(string id)
        {
            switch (id)
            {
                case "stamina": return "Stamina";
                case "strength": return "Strength";
                case "health": return "Health";
                case "lung": return "Lung capacity";
                case "shooting": return "Shooting";
                case "stealth": return "Stealth";
                case "driving": return "Driving";
                case "flying": return "Flying";
                case "wheelie": return "Wheelie";
                default: return id;
            }
        }

        // the status bars' colours (GTA6Hud.ini [Colors], measured on GTA VI) for the three it has; the rest white
        private static Color ColourOf(string id)
        {
            switch (id)
            {
                case "health": return Color.FromArgb(218, 152, 174);
                case "stamina": return Color.FromArgb(132, 224, 206);
                case "lung": return Color.FromArgb(120, 190, 230);
                default: return Color.FromArgb(226, 222, 232);
            }
        }

        private static string IconOf(string id)
        {
            switch (id)
            {
                case "health": return "hud_bar_health";
                case "stamina": return "hud_bar_stamina";
                case "lung": return "hud_bar_oxygen";
                default: return null;
            }
        }

        /// <summary>A skill went up by gain levels, to frac of the way to the top.</summary>
        public static void Add(string id, int gain, float frac)
        {
            if (!On || gain <= 0 || string.IsNullOrEmpty(id)) return;
            long now = RealTime.Ms;
            for (int i = 0; i < _queue.Count; i++)
            {
                Note n = _queue[i];
                if (n.Id == id && (n.At == 0 || now - n.At < SlideMs + HoldMs))
                {
                    n.Gain += gain;
                    n.Frac = frac;
                    return;
                }
            }
            if (_queue.Count >= 6) _queue.RemoveAt(_queue.Count - 1);
            _queue.Add(new Note { Id = id, Name = NameOf(id), Gain = gain, Frac = Num.Clamp01(frac), At = _queue.Count == 0 ? now : 0 });
        }

        /// <summary>From Skills' tick: the note at the front of the queue.</summary>
        public static void Draw(bool hidden)
        {
            if (_queue.Count == 0) return;
            long now = RealTime.Ms;
            Note n = _queue[0];
            if (n.At == 0) n.At = now;
            long t = now - n.At;
            if (t > SlideMs + HoldMs + FadeMs)
            {
                _queue.RemoveAt(0);
                if (_queue.Count > 0) _queue[0].At = now;
                return;
            }
            if (hidden) return;
            float a = t < SlideMs ? t / (float)SlideMs : t > SlideMs + HoldMs ? 1f - (t - SlideMs - HoldMs) / (float)FadeMs : 1f;
            float u = 1f - Num.Clamp01(t / (float)SlideMs);
            float x = Canvas.W - Right - BoxW + 40f * u * u * u;     // in from 40 px to the right, as GTA VI's bottom-right
            float y = Canvas.H - Bottom - BoxH;
            FeedRoom.Claim(y);   // GTA's feed stays above the note
            Color Fade(Color c) => Color.FromArgb((int)(c.A * Num.Clamp01(a)), c.R, c.G, c.B);

            Art.Entry box = Art.Get("prog_box"), disc = Art.Get("prog_disc"), ring = Art.Get("prog_ring"), seg = Art.Get("prog_seg");
            if (box != null) Art.Draw(box, x, y, Fade(BoxColour));
            float gx = x + GaugeX, gy = y + (BoxH - Gauge) * 0.5f, cx = gx + Gauge * 0.5f, cy = gy + Gauge * 0.5f;
            Color col = ColourOf(n.Id);
            if (disc != null) Art.Draw(disc, gx, gy, Fade(DiscColour));
            if (ring != null) Art.Draw(ring, gx, gy, Fade(Color.FromArgb(70, col)));
            if (seg != null)
            {
                int steps = (int)Math.Round(Num.Clamp01(n.Frac) * 360f / 3f);
                Color fc = Fade(col);
                for (int i = 0; i < steps; i++) Canvas.Image(seg.Path, cx, cy, seg.W, seg.H, fc, true, i * 3f);
            }
            string icon = IconOf(n.Id);
            if (icon != null) Canvas.GamePart("vipause", icon, cx - 13f, cy - 13f, 26f, 26f, 0f, 0f, 1f, 1f, Fade(col));
            float size = NameCap / Math.Max(0.1f, TextKit.CapHeight(TextFace.Body, 100f) / 100f);
            float lift = TextKit.Baseline(TextFace.Body, size) - TextKit.CapHeight(TextFace.Body, size);
            float textTop = y + (BoxH - Line - NameCap) * 0.5f;
            Color white = Fade(Color.FromArgb(240, 240, 244));
            TextKit.Draw(Tr.T(n.Name), TextFace.Body, size, x + TextX, textTop - lift, white);
            TextKit.Draw("+" + n.Gain + "%", TextFace.Body, size, x + TextX, textTop + Line - lift, white);
        }
    }
}
