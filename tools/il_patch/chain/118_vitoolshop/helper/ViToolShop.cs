// GTA6Hud chain step 118 (2026-12-11, on step 117 766c965a). A player report (GTA V Enhanced): "the You Tool shop doesn't
// work, the prompts just don't show up; it worked for a second until I bought the drill". Nothing here was seen in game.
//
// [Heists] ToolShopNote = True (False: as before)
//  * GTA6Hud's You Tool (UpdateStashAndShop, Senora Fwy, 4 m round YouTool) sells the drill, then the bolt cutters, one
//    prompt at a time, on foot with no wanted level. Once you own both, or while you're wanted, it draws nothing at all,
//    so the shop looks broken. Now, walking up to it when it has nothing to sell you, a notification says why: you
//    already have both tools, or it won't sell to you while you're wanted. Once each visit (6 m away resets it).
//  * Not changed: what it sells, the prices, the saved tools (rob state drill= / cutters=), and its prompts.
using System;
using GTA;
using GTA.Math;
using H = GTA6Hud.GTA6Hud;

public static class ViToolShop
{
    static bool _viToolShopDone;
    static bool _viToolShown;     // the note was shown (or the shop had a prompt) this visit

    // UpdateStashAndShop as it was
    public static bool ViCore__UpdateStashAndShop(H self, Ped player) { return false; }

    public static bool GTA6Hud__UpdateStashAndShop(H self, Ped player)
    {
        bool busy = ViCore__UpdateStashAndShop(self, player);
        try { ViToolTick(self, player, busy); }
        catch { }
        return busy;
    }

    static void ViToolTick(H hud, Ped player, bool busy)
    {
        _viToolShopDone = true;
        if (player == null || !player.Exists()) return;
        float d = Vector3.Distance(player.Position, H.YouTool);
        if (d > 6f) { _viToolShown = false; return; }
        if (_viToolShown || d >= 4f || player.IsInVehicle()) return;
        if (busy) { _viToolShown = true; return; }   // a prompt is up (a tool to buy, or the bag's stash)
        bool on = true;
        try { on = hud.Settings.GetValue("Heists", "ToolShopNote", true); }
        catch { }
        if (!on) { _viToolShown = true; return; }
        if (Game.Player.Wanted.WantedLevel > 0)
        {
            _viToolShown = true;
            H.Notify("You Tool won't sell to you while you're wanted.");
        }
        else if (hud._hasDrill && hud._hasCutters)
        {
            _viToolShown = true;
            H.Notify("You Tool: you already have a drill and bolt cutters.");
        }
    }
}
