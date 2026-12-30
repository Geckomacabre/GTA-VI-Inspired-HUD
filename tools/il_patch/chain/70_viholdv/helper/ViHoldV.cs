

using System;
using System.Collections.Generic;
using System.Windows.Forms;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViHoldV
{
    public static bool _viHoldVDone;

    // HUD OPTIONS keys that ON SCREEN already has (the GTA6Hud switches of SettingsRows)
    const string Alias = "|G6:WeaponsOnBack/Enabled|G6:WeaponsOnBack/EquipAnimations|G6:Music/Enabled|G6:Cinematics/KillCamera" +
        "|G6:Cinematics/CrashCamera|G6:Driving/SpinOuts|G6:Wheel/AllWeapons|G6X:MiniMap/DayNight|G6X:MiniMap/OnlyInVehicle" +
        "|G6X:MiniMap/SearchCircle|";

    // ---------------------------------------------------------------- hold V

    static void VhLog(H hud, string what)
    {
        try { hud.PauseLog("hold V: " + what); } catch { }
    }

    static void VhOpen(H hud, Ped player)
    {
        if (H.Bridge())
        {
            try
            {
                H._vbOpen.SetValue(null, true);
                VhLog(hud, "HUD OPTIONS");
                return;
            }
            catch { }
        }
        try
        {
            if (GTA6Hud.Ref.PauseMenuEnabled && hud._pmState == 0 && H.ViTakeoverAllowed(hud, player))
            {
                hud.OpenPauseMenu(player, false);
                if (hud._pmState != 0)
                {
                    hud.OpenPage(5);
                    VhLog(hud, "the pause menu's Settings (no ViExtras)");
                    return;
                }
            }
        }
        catch { }
        H.Notify("HUD OPTIONS isn't loaded (ViExtras)");
        VhLog(hud, "nothing (no ViExtras, pause menu off or held)");
    }

    public static void GTA6Hud__UpdateAndDrawSettingsMenuCore(H hud, Ped player)
    {
        _viHoldVDone = true;
        hud._settingsOpen = false;   // the old panel is retired
        if (!GTA6Hud.Ref.SettingsMenuEnabled || !hud._assetsReady) return;
        if (Game.IsPaused || hud.Hidden(player) || hud._shopOpen || hud._servicesPump != 0 || hud._entryVehicle != null || hud._killCamera != null)
        {
            hud._settingsOpenHeld = false;
            hud._settingsHeldFor = 0f;
            return;
        }
        float dt = Math.Min(0.1f, Game.LastFrameTime / Math.Max(0.01f, Game.TimeScale));
        if (GTA6Hud.Ref.SettingsReplacesInteractionMenu) Game.DisableControlThisFrame(GTA.Control.InteractionMenu);
        bool inVehicle = player.IsInVehicle();
        bool held = Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, 0) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 0)
            || (hud._settingsKey != Keys.None && H.ViKeyDown(hud._settingsKey));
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
                VhOpen(hud, player);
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

    // ---------------------------------------------------------------- the ViExtras hook

    // the old panel's row for a key, or -1
    static int VhRow(string key)
    {
        if (key == null) return -1;
        string k = key.Trim();
        if (k.Equals("WeaponsOnBack/Enabled", StringComparison.OrdinalIgnoreCase)) return 12;
        if (k.Equals("WeaponsOnBack/EquipAnimations", StringComparison.OrdinalIgnoreCase)) return 13;
        if (k.Equals("Music/Enabled", StringComparison.OrdinalIgnoreCase)) return 5;
        if (k.Equals("Cinematics/KillCamera", StringComparison.OrdinalIgnoreCase)) return 7;
        if (k.Equals("Cinematics/CrashCamera", StringComparison.OrdinalIgnoreCase)) return 8;
        if (k.Equals("MiniMap/DayNight", StringComparison.OrdinalIgnoreCase)) return 9;
        if (k.Equals("MiniMap/OnlyInVehicle", StringComparison.OrdinalIgnoreCase)) return 10;
        if (k.Equals("MiniMap/SearchCircle", StringComparison.OrdinalIgnoreCase)) return 11;
        if (k.Equals("Driving/SpinOuts", StringComparison.OrdinalIgnoreCase)) return 15;
        if (k.Equals("Wheel/AllWeapons", StringComparison.OrdinalIgnoreCase)) return 17;
        return -1;
    }

    public static string ViOptGet(string key)
    {
        try
        {
            H hud = H._viTgHud;
            int i = VhRow(key);
            if (hud == null || i < 0) return null;
            return hud.SettingsValue(i);
        }
        catch
        {
            return null;
        }
    }

    public static bool ViOptSet(string key, bool on)
    {
        try
        {
            H hud = H._viTgHud;
            int i = VhRow(key);
            if (hud == null || i < 0) return false;
            bool cur = hud.SettingsValue(i) == "ON";
            if (cur != on) hud.SettingsToggle(i);   // the switch, its side effects and the save, as the old row did
            else VhEffects(hud, i, on);              // already there (GTA6Hud re-read the file): the side effects only
            return true;
        }
        catch
        {
            return false;
        }
    }

    // what SettingsToggleCore / ViMenuToggleCore do besides flipping and saving
    static void VhEffects(H hud, int i, bool on)
    {
        if (i == 13 && !on) hud.FinishEquip(Game.Player.Character);
        else if (i == 7 || i == 8) hud.CloseKillCamera();
        else if (i == 5 && !on) hud._music.Stop();
        else if (i == 15 && !on)
        {
            for (int j = 0; j < hud._lowGrip.Count; j++)
            {
                Vehicle v = hud._lowGrip[j].v;
                if (v != null && v.Exists()) Function.Call(Hash.SET_VEHICLE_REDUCE_GRIP, v, false);
            }
            hud._lowGrip.Clear();
        }
        else if (i == 17)
        {
            H._viAllState = on ? 1 : 2;
            hud._weaponPage = 0;
        }
    }

    // ---------------------------------------------------------------- the pause tabs (step 63's VtRefresh)

    public static void GTA6Hud__VtRefresh(H hud)
    {
        if (H._vtState != 1 || H._vtTab <= 0) return;
        object r = H.VtCall(hud, H._vtRevM, null);
        if (H._vtState != 1) return;
        int rev = r is int ? (int)r : 0;
        int now = Environment.TickCount;
        if (H._vtRowsFor == H._vtTab + 1 && rev == H._vtRevSeen && now - H._vtAt < 500 && now - H._vtAt >= 0) return;
        string[][] raw = H.VtCall(hud, H._vtRowsM, new object[] { H._vtTab - 1 }) as string[][];
        if (H._vtState != 1) return;
        if (raw == null) raw = new string[0][];
        List<H.PmRow> on = null;
        try { on = hud.BuildRows(5); } catch { on = null; }
        List<string[]> keep = new List<string[]>();
        for (int i = 0; i < raw.Length; i++)
        {
            string[] row = raw[i];
            if (row == null || row.Length < 4 || row[0] == null) continue;
            if (on != null)
            {
                if (Alias.IndexOf("|" + row[0].Trim() + "|", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (row[0].StartsWith("G6:", StringComparison.Ordinal) && H.VtOnScreenHas(on, row[1])) continue;
            }
            keep.Add(row);
        }
        // copied by hand: the step-25 copier can't import List<T>.ToArray's T[] (nor generic enumerators)
        string[][] kept = new string[keep.Count][];
        for (int k = 0; k < kept.Length; k++) kept[k] = keep[k];
        H._vtRows = kept;
        H._vtVals = new string[H._vtRows.Length];
        H._vtNoteFor = 0;
        H._vtRowsFor = H._vtTab + 1;
        H._vtRevSeen = rev;
        H._vtAt = now;
        int n = H._vtRows.Length;
        if (H._vtSel[H._vtTab] >= n) H._vtSel[H._vtTab] = Math.Max(0, n - 1);
        if (H._vtScroll[H._vtTab] > Math.Max(0, n - 1)) H._vtScroll[H._vtTab] = Math.Max(0, n - 1);
    }
}
