

using System;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViPauseSafe
{
    public static bool _viPauseSafeDone;

    // config (read every 2 s)
    public static int _vpsCfgAt;
    public static bool _vpsCfgRead;
    public static bool _vpsAside;      // StandAside
    public static bool _vpsAltGta;     // AltTabGta
    public static bool _vpsPhone;      // PhonePause
    public static int _vpsXmlAt;
    public static bool _vpsXmlRead;
    public static bool _vpsFocusPause; // GTA's PauseOnFocusLoss

    // GTA's frontend
    public static int _vpsFrontAt;     // last tick GTA's frontend was up while we were closed
    public static int _vpsReadyAt;     // first tick of state 15 (settled) for the current SP pause
    public static int _vpsReplacedAt;  // tick we replaced GTA's pause (0 = not waiting)
    public static bool _vpsGaveUp;     // replace failed: stand aside until GTA's frontend closes
    public static int _vpsFrontLogged;

    // focus
    public static bool _vpsFocusKnown;
    public static bool _vpsFocused;
    public static int _vpsUnfocusAt;   // last tick the window was not in front

    // phone
    public static bool _vpsPhoneHidden;

    // ---------------------------------------------------------------- config
    static void VpsCfg(H h)
    {
        int now = H.VtTick();
        if (_vpsCfgRead && now - _vpsCfgAt < 2000 && now - _vpsCfgAt >= 0) return;
        _vpsCfgRead = true;
        _vpsCfgAt = now;
        _vpsAside = true;
        _vpsAltGta = false;
        _vpsPhone = true;
        try { _vpsAside = h.Settings.GetValue("PauseMenu", "StandAside", true); } catch { }
        try { _vpsAltGta = h.Settings.GetValue("PauseMenu", "AltTabGta", false); } catch { }
        try { _vpsPhone = h.Settings.GetValue("PauseMenu", "PhonePause", true); } catch { }
        if (!_vpsXmlRead || now - _vpsXmlAt >= 10000 || now - _vpsXmlAt < 0)
        {
            _vpsXmlRead = true;
            _vpsXmlAt = now;
            _vpsFocusPause = VpsReadFocusPause();
        }
    }

    // GTA's own "Pause Game On Focus Loss" (settings.xml <PauseOnFocusLoss value="0|1" />); on when unreadable
    static bool VpsReadFocusPause()
    {
        try
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            if (string.IsNullOrEmpty(docs)) return true;
            string path = Path.Combine(docs, "Rockstar Games", H.VsEnhanced() ? "GTAV Enhanced" : "GTA V", "settings.xml");
            if (!File.Exists(path)) return true;
            string text = File.ReadAllText(path);
            int i = text.IndexOf("<PauseOnFocusLoss", StringComparison.OrdinalIgnoreCase);
            if (i < 0) return true;
            int v = text.IndexOf("value=\"", i, StringComparison.OrdinalIgnoreCase);
            if (v < 0 || v - i > 40) return true;
            char c = v + 7 < text.Length ? text[v + 7] : '1';
            return c != '0';
        }
        catch { return true; }
    }

    // ---------------------------------------------------------------- focus
    static bool VpsFocused()
    {
        // GTA6Hud's own check (GameFocus: user32 GetForegroundWindow's process is this one)
        try { return GTA6Hud.GameFocus.IsForeground(); } catch { return true; }
    }

    // ---------------------------------------------------------------- the frame (step 65's UpdatePauseMenu, plus the hand-over)
    public static bool GTA6Hud__UpdatePauseMenu(H h, Ped player)
    {
        VpsCfg(h);
        int now = H.VtTick();
        bool focused = VpsFocused();
        if (!focused) _vpsUnfocusAt = now;
        bool lostFocus = _vpsFocusKnown && _vpsFocused && !focused;
        _vpsFocusKnown = true;
        _vpsFocused = focused;

        bool front = false;
        int version = 0;
        int menuState = 0;
        try
        {
            front = Function.Call<bool>(Hash.IS_PAUSE_MENU_ACTIVE);
            if (front)
            {
                version = Function.Call<int>(Hash.GET_CURRENT_FRONTEND_MENU_VERSION);
                menuState = Function.Call<int>(Hash.GET_PAUSE_MENU_STATE);
            }
        }
        catch { }

        if (_vpsAside)
        {
            bool skip = VpsHandOver(h, player, now, front, version, menuState);
            if (skip)
            {
                // GTA's menu has the screen: nothing of ours this frame (no disables, no press read)
                H._vppAt = 0;
                VppSwallow();
                VpsPhoneRestore();
                return false;
            }
        }

        if (!_vpsAltGta && _vpsFocusPause && Ref_PauseMenuEnabled() && !front)
        {
            int st = h._pmState;
            bool can = st == 1 || st == 2 || st == 3;
            if (st == 0 && player != null && player.Exists())
            {
                bool allowed = false;
                try { allowed = H.ViTakeoverAllowed(h, player) && !H.ViHoldOff(); } catch { }
                if (allowed)
                {
                    can = true;
                    if (lostFocus)
                    {
                        // Alt-Tab: our pause instead of GTA's
                        h.PauseLog("Alt-Tab: the window lost focus, the VI pause menu opens (GTA's own focus pause is held back; [PauseMenu] AltTabGta = True gives it back)");
                        try { h.OpenPauseMenu(player, false); } catch { }
                    }
                }
            }
            if (can) Function.Call(Hash.DISABLE_FRONTEND_THIS_FRAME);
        }

        // step 65 (ViPausePress), as it was: the press edge, GTA6Hud's own frame, then the latch
        int pmState = h._pmState;
        bool pressed = H.VppPressed();
        bool result;
        try
        {
            result = h.UpdatePauseMenuCore(player);
        }
        catch
        {
            try { h.ShutdownPauseMenu(); } catch { }
            throw;
        }
        result = VpsStepSixtyFive(h, player, pmState, pressed, result);

        if (_vpsPhone) VpsPhoneTick(h);
        else VpsPhoneRestore();
        return result;
    }

    static bool Ref_PauseMenuEnabled()
    {
        return GTA6Hud.Ref.PauseMenuEnabled;
    }

    // returns true while GTA's frontend has the screen and we stay out of it
    static bool VpsHandOver(H h, Ped player, int now, bool front, int version, int menuState)
    {
        int st = h._pmState;
        if (st == 4 || st == 5)
        {
            // our own hand-over to GTA's menus (LOAD GAME, SAVE GAME, the Social Club): GTA6Hud's code handles it
            _vpsReplacedAt = 0;
            _vpsGaveUp = false;
            return false;
        }
        if (!front)
        {
            _vpsReadyAt = 0;
            _vpsReplacedAt = 0;
            if (_vpsGaveUp)
            {
                _vpsGaveUp = false;
                h.PauseLog("GTA's menu closed: the VI pause menu takes Esc / P again");
            }
            // the Esc / P that closed GTA's menu must not open ours
            if (st == 0 && _vpsFrontAt != 0 && now - _vpsFrontAt < 500 && now - _vpsFrontAt >= 0) return true;
            _vpsFrontLogged = 0;
            return false;
        }

        // GTA's frontend is up
        if (st != 0)
        {
            // still settled (15) after 0.6 s, or still up at all after 4 s: our close didn't take
            int since = now - _vpsReplacedAt;
            if (_vpsReplacedAt != 0 && since >= 0 && ((since > 600 && menuState == 15) || since > 4000))
            {
                // we replaced it and it's still there: never two menus at once
                _vpsReplacedAt = 0;
                _vpsGaveUp = true;
                h.PauseLog("GTA's pause menu stayed up after the VI menu took over (version 0x" + version.ToString("X8") + ", menu state " + menuState + "): the VI menu closes and stands aside");
                try { h.ShutdownPauseMenu(); } catch { }
                _vpsFrontAt = now;
                return true;
            }
            // the VI pause is open (GTA's code closes GTA's SP pause over it, as before)
            return false;
        }

        _vpsFrontAt = now;
        if (_vpsGaveUp) return true;
        bool sp = version == -718747678;   // FE_MENU_VERSION_SP_PAUSE
        bool fromAltTab = !_vpsFocused || (_vpsUnfocusAt != 0 && now - _vpsUnfocusAt < 1500 && now - _vpsUnfocusAt >= 0);
        if (_vpsFrontLogged < 3)
        {
            _vpsFrontLogged++;
            h.PauseLog("GTA's menu is up (version 0x" + version.ToString("X8") + ", menu state " + menuState + (fromAltTab ? ", Alt-Tab" : "") + "): " + (sp && !fromAltTab ? "the VI menu takes it over once it's ready" : "the VI menu stands aside"));
        }
        if (!sp || fromAltTab) return true;
        if (menuState != 15)
        {
            _vpsReadyAt = 0;
            return true;
        }
        if (_vpsReadyAt == 0) _vpsReadyAt = now;
        if (now - _vpsReadyAt < 250 && now - _vpsReadyAt >= 0) return true;
        // ready: GTA6Hud's own code replaces it this frame
        _vpsReadyAt = 0;
        _vpsReplacedAt = now;
        return false;
    }

    // Esc / P state for step 65's press edge, read and dropped while GTA's menu has the screen
    static void VppSwallow()
    {
        try { H.VppPressed(); } catch { }
    }

    // step 65 (ViPausePress): the latch after GTA6Hud's own frame, as it was
    static bool VpsStepSixtyFive(H h, Ped player, int pmState, bool flag, bool result)
    {
        int num = H.VtTick();
        int pmState2 = h._pmState;
        if (h._pmReopenAt != 0 && (pmState2 == 1 || pmState2 == 2 || (pmState2 == 0 && !H._viReopenPending && num - h._pmReopenAt > 2500)))
        {
            h._pmReopenAt = 0;
        }
        if (flag && (pmState == 0 || pmState == 3) && pmState2 != 1 && pmState2 != 2)
        {
            H._vppAt = (num == 0) ? 1 : num;
            H._vppFromState = pmState;
        }
        if (H._vppAt == 0) return result;
        if (pmState2 == 1 || pmState2 == 2)
        {
            H._vppAt = 0;
            return result;
        }
        if (num - H._vppAt > 900)
        {
            string text = (pmState2 == 0) ? H.VppWhyNot(h, player) : ("the menu was busy (state " + pmState2 + ")");
            H.VppLog(h, "a pause press didn't open the VI pause menu: " + (text ?? "the press came too soon after closing"));
            H._vppAt = 0;
            return result;
        }
        if (pmState2 != 0) return result;
        if (num - h._pmClosedAt < 250) return result;
        string text2 = H.VppWhyNot(h, player);
        if (text2 != null)
        {
            H.VppLog(h, "a pause press didn't open the VI pause menu: " + text2);
            H._vppAt = 0;
            return result;
        }
        H._vppAt = 0;
        H._viReopenNow = true;
        try
        {
            h.OpenPauseMenu(player, false);
        }
        finally
        {
            H._viReopenNow = false;
        }
        if (h._pmState != 0)
        {
            H.VppLog(h, "opened the VI pause menu on a press the frame check missed (state " + H._vppFromState + " then)");
            return true;
        }
        return result;
    }

    // ---------------------------------------------------------------- the closed state's Esc / P (state 0 of UpdatePauseMenuCoreCore)
    public static bool ViCore__PauseTakeoverAllowed(H h, Ped player) { return false; }
    public static bool GTA6Hud__PauseTakeoverAllowed(H h, Ped player)
    {
        if (_vpsAside && h._pmState == 0)
        {
            bool front = false;
            try { front = Function.Call<bool>(Hash.IS_PAUSE_MENU_ACTIVE); } catch { }
            if (front || _vpsGaveUp) return false;
            int now = H.VtTick();
            if (_vpsFrontAt != 0 && now - _vpsFrontAt < 500 && now - _vpsFrontAt >= 0) return false;
        }
        return ViCore__PauseTakeoverAllowed(h, player);
    }

    // ---------------------------------------------------------------- ViTakeoverAllowedCoreCore, with the phone optional
    public static bool ViCore__ViTakeoverAllowedCoreCore(H hud, Ped player) { return false; }
    public static bool GTA6Hud__ViTakeoverAllowedCoreCore(H hud, Ped player)
    {
        if (ViCore__ViTakeoverAllowedCoreCore(hud, player)) return true;
        if (!_vpsPhone || player == null || !player.Exists()) return false;
        // the original said no: say yes only when the phone was the one reason
        if (!Function.Call<bool>(Hash.IS_PED_RUNNING_MOBILE_PHONE_TASK, player)) return false;
        if (!GTA6Hud.Ref.PauseMenuEnabled) return false;
        if (Function.Call<bool>(Hash.IS_CUTSCENE_PLAYING)) return false;
        if (Game.IsLoading || Function.Call<bool>(Hash.GET_IS_LOADING_SCREEN_ACTIVE) || !Function.Call<bool>(Hash.IS_SCREEN_FADED_IN)) return false;
        if (Function.Call<bool>(Hash.IS_PLAYER_SWITCH_IN_PROGRESS) || Function.Call<bool>(Hash.IS_WARNING_MESSAGE_ACTIVE)) return false;
        if (player.IsDead || !Game.Player.IsPlaying) return false;
        if (hud._wPhase != 0 || hud._gsPhase != 0 || hud._customsPhase != 0 || hud._wheelOpen || hud._settingsOpen || hud._trunkOpen || hud._shopOpen) return false;
        // the phone's own camera app (appcamera) keeps the old rule: its buttons are the shutter
        if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, Game.GenerateHash("appcamera")) > 0) return false;
        return true;
    }

    // ---------------------------------------------------------------- the phone under the VI pause
    static void VpsPhoneTick(H h)
    {
        int st = h._pmState;
        bool open = st == 1 || st == 2 || st == 3;
        Ped me = Game.Player.Character;
        bool phone = me != null && me.Exists() && Function.Call<bool>(Hash.IS_PED_RUNNING_MOBILE_PHONE_TASK, me);
        if (!open || !phone)
        {
            VpsPhoneRestore();
            return;
        }
        // its buttons: INPUT_CELLPHONE_UP .. INPUT_CELLPHONE_CAMERA_EXPRESSION (172-186), on both control groups
        for (int c = 172; c <= 186; c++)
        {
            Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, c, true);
            Function.Call(Hash.DISABLE_CONTROL_ACTION, 2, c, true);
        }
        float upY;
        Vector3 live = VpsPhonePos(out upY);
        // only while it's up where cellphone_flashhand leaves it (ViExtras PhoneStage: its y is flashhand's "up" test)
        if (Math.Abs(live.Y - upY) > 0.01f) return;
        // far behind the phone camera's clip plane: not drawn (bug_2026-12-03_phone: past ~440 it vanished)
        Function.Call(Hash.SET_MOBILE_PHONE_POSITION, live.X, live.Y, -2000f);
        if (!_vpsPhoneHidden)
        {
            _vpsPhoneHidden = true;
            h.PauseLog("the phone was up: out of view and its buttons off while the VI pause menu is open");
        }
    }

    static void VpsPhoneRestore()
    {
        if (!_vpsPhoneHidden) return;
        _vpsPhoneHidden = false;
        try
        {
            float upY;
            Vector3 live = VpsPhonePos(out upY);
            if (Math.Abs(live.Y - upY) > 0.01f) return;   // flashhand has moved it since: it's flashhand's
            float sz = Function.Call<float>(Hash.GET_SAFE_ZONE_SIZE);
            // GTA's own up spot (as ViExtras' PhoneStage puts it back); the big phone places itself again next frame
            if (Function.Call<bool>(Hash.GET_IS_HIDEF)) Function.Call(Hash.SET_MOBILE_PHONE_POSITION, sz * 117.2f, upY, -113f);
            else Function.Call(Hash.SET_MOBILE_PHONE_POSITION, sz * 85.7f, upY, -91.5f);
        }
        catch { }
    }

    static Vector3 VpsPhonePos(out float upY)
    {
        var pos = new OutputArgument();
        Function.Call(Hash.GET_MOBILE_PHONE_POSITION, pos);
        float sz = Function.Call<float>(Hash.GET_SAFE_ZONE_SIZE);
        upY = sz * (Function.Call<bool>(Hash.GET_IS_HIDEF) ? -53.3f : -35.3f);
        return pos.GetResult<Vector3>();
    }
}
