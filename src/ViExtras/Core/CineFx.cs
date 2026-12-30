using System.Drawing;

namespace ViExtras
{

    internal sealed class CineFx
    {
        private const float PulseMs = 2600f;
        private long _since = -1;

        public float Strength = 1f;   // 0..2
        public float Bars = 0.032f;   // fraction of the screen's height
        public bool Pulse = true;

        public bool Active => _since >= 0;

        public void Show(bool on)
        {
            if (on && _since < 0) _since = RealTime.Ms;
            if (!on) _since = -1;
        }

        /// <summary>Call every frame while active.</summary>
        public void Draw()
        {
            if (_since < 0) return;
            float s = 1f;
            if (Pulse)
            {
                float t = (RealTime.Ms - _since) % PulseMs / PulseMs;
                // keyframes 0%, 100%: scale 1; 50%: scale 1.04; ease-in-out per segment
                float half = t < 0.5f ? t * 2f : (t - 0.5f) * 2f;
                float e = Num.EaseInOut(half);
                s = t < 0.5f ? Num.Lerp(1f, 1.04f, e) : Num.Lerp(1.04f, 1f, e);
            }

            // the whole screen, framed or not (a 16:9 frame on a wider screen would leave the sides unshaded)
            float w = Canvas.RealW, h = Canvas.H, left = Canvas.FullLeft;
            float strength = Num.Clamp(Strength, 0f, 2f);
            string art = Paths.Art("cine_vignette.png");
            // The art is strength 1. Above that CSS clamps each stop's alpha at 1;
            // a second, lighter pass is close enough.
            Canvas.Image(art, left + w * 0.5f, h * 0.5f, w * s, h * s, Canvas.Alpha(Color.White, Num.Clamp01(strength)), centered: true);
            if (strength > 1f)
                Canvas.Image(art, left + w * 0.5f, h * 0.5f, w * s, h * s, Canvas.Alpha(Color.White, strength - 1f), centered: true);

            // .cine-bar at scale 1: the full width, at the top and the bottom.
            float bar = Num.Clamp(Bars, 0f, 0.2f) * h;
            if (bar <= 0f) return;
            Canvas.Rect(left, 0f, w, bar, Color.Black);
            Canvas.Rect(left, h - bar, w, bar, Color.Black);
        }
    }
}
