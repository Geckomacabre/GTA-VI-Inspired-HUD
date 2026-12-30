

using System;
using System.Windows.Forms;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViPadHold
{
    public static bool _viPadHoldDone;
    static ScriptSettings _phFrom;
    static bool _phOn;
    static int _phControl;

    static void PhRead(H hud)
    {
        ScriptSettings s = null;
        try { s = hud.Settings; } catch { }
        if (s == _phFrom) return;
        _phFrom = s;
        _phOn = false;
        _phControl = 0;
        if (s == null) return;
        try { _phOn = s.GetValue("SettingsMenu", "PadHold", false); } catch { }
        try { _phControl = s.GetValue("SettingsMenu", "PadControl", 0); } catch { }
        if (_phControl < 0 || _phControl > 400) _phControl = 0;
    }

    static bool PhHeld(H hud)
    {
        if (hud._settingsKey != Keys.None && H.ViKeyDown(hud._settingsKey)) return true;
        if (H.UsingPadStatic())
        {
            if (!_phOn) return false;
            return Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, _phControl) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, _phControl);
        }
        return Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, 0) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 0);
    }

    public static void GTA6Hud__UpdateAndDrawSettingsMenuCore(H hud, Ped player)
    {
        _viPadHoldDone = true;
        hud._settingsOpen = false;   // the old panel is retired (step 70)
        if (!GTA6Hud.Ref.SettingsMenuEnabled || !hud._assetsReady) return;
        if (Game.IsPaused || hud.Hidden(player) || hud._shopOpen || hud._servicesPump != 0 || hud._entryVehicle != null || hud._killCamera != null)
        {
            hud._settingsOpenHeld = false;
            hud._settingsHeldFor = 0f;
            return;
        }
        PhRead(hud);
        float dt = Math.Min(0.1f, Game.LastFrameTime / Math.Max(0.01f, Game.TimeScale));
        if (GTA6Hud.Ref.SettingsReplacesInteractionMenu) Game.DisableControlThisFrame(GTA.Control.InteractionMenu);
        bool inVehicle = player.IsInVehicle();
        bool held = PhHeld(hud);
        if (held)
        {
            if (!hud._settingsOpenHeld)
            {
                hud._cameraTapMode = inVehicle ? Function.Call<int>(Hash.GET_FOLLOW_VEHICLE_CAM_VIEW_MODE) : Function.Call<int>(Hash.GET_FOLLOW_PED_CAM_VIEW_MODE);
                hud._cameraTapVehicle = inVehicle;
            }
            hud._settingsHeldFor += dt;
            if (!hud._settingsHoldUsed && hud._settingsHeldFor >= GTA6Hud.Ref.SettingsHoldSeconds && !hud._wheelOpen)
            {
                hud._settingsHoldUsed = true;
                H.VhOpen(hud, player);
            }
            if (hud._settingsHoldUsed) Game.DisableControlThisFrame(GTA.Control.NextCamera);
        }
        else
        {
            if (hud._settingsOpenHeld && hud._settingsHoldUsed) hud._cameraRestoreUntil = Game.GameTime + 300;
            hud._settingsHeldFor = 0f;
            hud._settingsHoldUsed = false;
        }
        if (!held && Game.GameTime < hud._cameraRestoreUntil && hud._cameraTapVehicle == inVehicle)
        {
            int mode = inVehicle ? Function.Call<int>(Hash.GET_FOLLOW_VEHICLE_CAM_VIEW_MODE) : Function.Call<int>(Hash.GET_FOLLOW_PED_CAM_VIEW_MODE);
            if (mode != hud._cameraTapMode)
            {
                if (inVehicle) Function.Call(Hash.SET_FOLLOW_VEHICLE_CAM_VIEW_MODE, hud._cameraTapMode);
                else Function.Call(Hash.SET_FOLLOW_PED_CAM_VIEW_MODE, hud._cameraTapMode);
            }
        }
        hud._settingsOpenHeld = held;
    }
}
