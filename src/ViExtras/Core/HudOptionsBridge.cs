// The link GTA6Hud's hold-Back menu uses to open HUD OPTIONS (its "All options" row, step 54), by reflection.
namespace ViExtras
{
    /// <summary>
    /// GTA6Hud finds this type by reflection. Its "All options" row closes GTA6Hud's own menu and sets OpenRequested;
    /// HUD OPTIONS (HudOptions) clears it on its own tick and opens, as F9 does. IsOpen is true while HUD OPTIONS
    /// shows, and GTA6Hud keeps its own menu shut then. This is the pad players' way in (PadCombo is False by default).
    /// </summary>
    public static class HudOptionsBridge
    {
        public static volatile bool OpenRequested;
        public static volatile bool IsOpen;
    }
}
