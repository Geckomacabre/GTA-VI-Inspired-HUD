namespace ViExtras
{
    /// <summary>
    /// Room over the HUD's own things in the bottom-right corner, which GTA's feed keeps above (3.0; GTA VI keeps its
    /// other bottom-right things clear of its notifications). Each one calls Claim(top) every frame it's drawn, with its
    /// top edge in canvas px (frame coordinates, 1080 tall); FeedBesideMap lifts the feed's bottom edge over the highest.
    /// </summary>
    internal static class FeedRoom
    {
        private const long StaleMs = 150;
        private static float _top = Canvas.H;
        private static long _at = -StaleMs;

        public static void Claim(float top)
        {
            long now = RealTime.Ms;
            if (now - _at > StaleMs || top < _top) _top = top;
            _at = now;
        }

        /// <summary>The highest claimed top this moment, or the canvas's bottom when nothing is up.</summary>
        public static float Top => RealTime.Ms - _at <= StaleMs ? _top : Canvas.H;
    }
}
