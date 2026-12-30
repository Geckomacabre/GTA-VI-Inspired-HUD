// GTA6Hud chain step 36 (2026-12-02, on the step 33 top ce77c1e0): GTA6Hud's last English-only text into the player's
// language (scripts\Hud\Lang\<code>.txt, through its own ViTr).
//
// The patcher (Filters) puts a string filter in four places; nothing else changes:
//   ShowTip(text, ms)      text = ViTr(text) first. The tip was wrapped into lines in English (KitWrap / WrapText) and
//                          each line then looked up alone, so a translated tip never matched; now it is translated whole
//                          and wrapped in the player's language.
//   ViPlBlipsOn            each fence / gym blip's name through ViTr ("Fence: {0}" and "Gym: {0}" are in the files) as
//                          it is set on the blip.
//   ViPmGiveUp             the "pause menu's art isn't loaded" notice through ViTr.
//   VpLoadHelp             the help pages' file through ViHelpPath below: Hud\Lang\<code>\help.txt when the player's
//                          language has one, else Hud\PauseMenu\help.txt (English) as before.
// The helper only carries the marker and ViHelpPath (added to GTA6Hud as a private static method).
using System.IO;

public static class ViHudLang
{
    static bool _viHudLangDone;   // the patcher's marker

    public static void ViHlMark() { _viHudLangDone = true; }

    // The help file for the player's language ([Language] Use, or the game's language on Auto), if there is one.
    public static string ViHelpPath(string english)
    {
        try
        {
            string code = global::GTA6Hud.GTA6Hud.ViTrCode(global::GTA6Hud.GTA6Hud._viTrUse);
            if (string.IsNullOrEmpty(code)) return english;
            string dir = global::GTA6Hud.GTA6Hud.ViTrDir();
            string mine = Path.Combine(Path.Combine(dir, code), "help.txt");
            if (File.Exists(mine)) return mine;
            if (code == "es-MX")
            {
                mine = Path.Combine(Path.Combine(dir, "es"), "help.txt");
                if (File.Exists(mine)) return mine;
            }
        }
        catch
        {
        }
        return english;
    }
}
