// GTA6Hud chain step 24, on 9511f511 (2026-12-02): the pause menu's GAME list keeps only what works inside the VI menu.
//
// Beta test 3 (C2): LOAD GAME, NEW GAME and REPLAY MISSION each closed the VI menu and opened the game's own pause
// menu (LaunchVanilla). They are taken out; QUICK SAVE, SAVE GAME and QUIT GAME stay.
//
// Changed (each wrapped; the original kept as MethodCore):
//   BuildRowsCore   (step 17 wrapped BuildRows and kept the original as BuildRowsCore) page 4 without the three rows, matched by label;
//                   step 17's QUIT GAME row is added on top of this list.
//   PageRows    page 4 counts the three rows left (the original says 5), so the keyboard / pad list can't run past the end.
// Copied in by ..\patcher. Plain code only: no lambdas, LINQ, iterators, field initializers or static constructor.
using System;
using System.Collections.Generic;
using H = GTA6Hud.GTA6Hud;

public static class ViGameRows
{
    static bool _viGameRowsDone;   // the patcher's marker

    public static List<H.PmRow> ViCore__BuildRowsCore(H hud, int page) { return null; }

    public static List<H.PmRow> GTA6Hud__BuildRowsCore(H hud, int page)
    {
        _viGameRowsDone = true;
        List<H.PmRow> rows = ViCore__BuildRowsCore(hud, page);
        if (page == 4 && rows != null)
        {
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                string l = rows[i].Label;
                if (l == "LOAD GAME" || l == "NEW GAME" || l == "REPLAY MISSION") rows.RemoveAt(i);
            }
        }
        return rows;
    }

    public static int ViCore__PageRows(H hud, int page) { return 0; }

    public static int GTA6Hud__PageRows(H hud, int page)
    {
        if (page == 4) return 3;   // QUICK SAVE, SAVE GAME, QUIT GAME
        return ViCore__PageRows(hud, page);
    }
}
