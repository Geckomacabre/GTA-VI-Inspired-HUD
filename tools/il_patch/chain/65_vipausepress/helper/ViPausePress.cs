

using System;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;
using R = GTA6Hud.Ref;

public static class ViPausePress
{
    public static bool _viPausePressDone;
    public static bool _vppWas;
    public static bool _vppEscWas;
    public static int _vppAt;
    public static int _vppFromState;
    public static int _vppLogs;

    static void VppLog(H hud, string line)
    {
        if (_vppLogs >= 12) return;
        _vppLogs++;
        try { hud.PauseLog(line); } catch { }
    }

    // a press of Esc / P / Start this frame, by any of three reads
    static bool VppPressed()
    {
        bool just = H.JustPressedDisabled(GTA.Control.FrontendPause) || H.JustPressedDisabled(GTA.Control.FrontendPauseAlternate);
        bool down = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, (int)GTA.Control.FrontendPause)
            || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, (int)GTA.Control.FrontendPauseAlternate);
        bool edge = down && !_vppWas;
        _vppWas = down;
        bool keys = false;
        if (!H.UsingPad())
        {
            // Esc only: GTA hard-wires it to 200; P is a rebindable control, read through 199 above
            bool esc = H.ViKeyDown(Keys.Escape);
            keys = esc && !_vppEscWas;
            _vppEscWas = esc;
        }
        else _vppEscWas = false;
        return just || edge || keys;
    }

    // why the menu may not open now, or null
    static string VppWhyNot(H hud, Ped player)
    {
        if (!R.PauseMenuEnabled) return "[PauseMenu] Enabled is off";
        int until = H.ViPauseHoldUntil, now = Game.GameTime;
        if (until != 0 && now < until && until - now < 3000) return "held by another menu (ViPauseHoldUntil)";
        if (H.ViHoldOff()) return "the screen is GTA's (loading, a warning or faded)";
        if (Function.Call<bool>(Hash.IS_PAUSE_MENU_ACTIVE)) return "GTA's own pause menu is up";
        if (player == null || !player.Exists()) return "no player";
        if (!H.ViTakeoverAllowed(hud, player))
        {
            string gta = H.ViGtaMenu(hud, player);
            if (gta != null) return "a GTA menu is in use: " + gta;
            if (hud._wPhase != 0 || hud._gsPhase != 0 || hud._customsPhase != 0 || hud._wheelOpen || hud._settingsOpen || hud._trunkOpen || hud._shopOpen)
                return "one of the HUD's own menus is open";
            return "cutscene, player switch, phone or not playing";
        }
        return null;
    }

    public static bool GTA6Hud__UpdatePauseMenu(H hud, Ped player)
    {
        int before = hud._pmState;
        bool pressed = VppPressed();
        bool result;
        try
        {
            result = hud.UpdatePauseMenuCore(player);
        }
        catch
        {
            try { hud.ShutdownPauseMenu(); } catch { }
            throw;
        }
        int tick = Environment.TickCount;
        int state = hud._pmState;

        // the hijack's reopen bookkeeping: done once the menu is up again, or stale after 2.5 s
        if (hud._pmReopenAt != 0 && (state == 1 || state == 2 || (state == 0 && !H._viReopenPending && tick - hud._pmReopenAt > 2500)))
            hud._pmReopenAt = 0;

        if (pressed && (before == 0 || before == 3) && state != 1 && state != 2)
        {
            _vppAt = tick == 0 ? 1 : tick;
            _vppFromState = before;
        }
        if (_vppAt == 0) return result;
        if (state == 1 || state == 2) { _vppAt = 0; return result; }   // it opened (by the frame check or the hijack)
        if (tick - _vppAt > 900)
        {
            string why = state == 0 ? VppWhyNot(hud, player) : "the menu was busy (state " + state + ")";
            VppLog(hud, "a pause press didn't open the VI pause menu: " + (why ?? "the press came too soon after closing"));
            _vppAt = 0;
            return result;
        }
        if (state != 0) return result;                                  // closing, or GTA's screens: wait
        if (tick - hud._pmClosedAt < 250) return result;                // the frame check's own guard: wait
        string whyNot = VppWhyNot(hud, player);
        if (whyNot != null)
        {
            // our own menus, a hold, a cutscene: the press belonged to them, as before
            VppLog(hud, "a pause press didn't open the VI pause menu: " + whyNot);
            _vppAt = 0;
            return result;
        }
        _vppAt = 0;
        H._viReopenNow = true;
        try { hud.OpenPauseMenu(player, false); }
        finally { H._viReopenNow = false; }
        if (hud._pmState != 0)
        {
            VppLog(hud, "opened the VI pause menu on a press the frame check missed (state " + _vppFromState + " then)");
            return true;
        }
        return result;
    }

    // step 61's fallback: only within 3 m of a spot where a wardrobe was seen in use
    public static bool GTA6Hud__VwNear(Vector3 p)
    {
        int n = H._vwSpotCount;
        float[] s = H._vwSpots;
        if (s == null) return false;
        for (int i = 0; i < n; i++)
        {
            float dx = s[i * 3] - p.X, dy = s[i * 3 + 1] - p.Y, dz = s[i * 3 + 2] - p.Z;
            if (dx * dx + dy * dy + dz * dz < 9f) return true;
        }
        return false;
    }
}
