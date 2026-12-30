

using System;
using System.Collections.Generic;
using System.Windows.Forms;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViEquipTile
{
    public static bool _viEquipTileDone;

    // ViExtras sets this to Game.GameTime every frame (by reflection): its binoculars take the tile's BINOCULARS pick
    public static int _viEquipExtAt;

    const int EtStartRing = 3;   // bottom right, as ViExtras' [Binoculars] WheelRing default
    const int EtFlashlight = 0;  // GTA6Hud.EquipmentNames / EquipmentIcons
    const int EtBinoculars = 1;

    // ---- settings (read when GTA6Hud's settings object changes) ----
    static ScriptSettings _etFrom;
    static bool _etRead, _etOn, _etBinoc, _etLight;

    // ---- state ----
    static bool _etPlaced;       // the last BuildSlots put the tile on a weapon tile
    static bool _etHeld;         // left / right held (edges only)

    static bool EtB(ScriptSettings s, string sec, string key, bool def)
    {
        bool v = def;
        try { if (s != null) v = s.GetValue(sec, key, def); } catch { }
        return v;
    }

    static void EtCfg()
    {
        ScriptSettings s = null;
        try { if (H._viTgHud != null) s = H._viTgHud.Settings; } catch { }
        if (_etRead && s == _etFrom) return;
        _etRead = true;
        _etFrom = s;
        _etOn = EtB(s, "Wheel", "EquipmentTile", true);
        _etBinoc = EtB(s, "Wheel", "EquipBinoculars", true);
        _etLight = EtB(s, "Wheel", "EquipFlashlight", true);
    }

    // the tile's entries, as GTA6Hud equipment indices, in that order
    static List<int> EtEntries()
    {
        List<int> l = new List<int>();
        if (_etLight)
        {
            Ped p = Game.Player.Character;
            if (p != null && p.Exists() && p.Weapons.HasWeapon(WeaponHash.Flashlight)) l.Add(EtFlashlight);
        }
        if (_etBinoc) l.Add(EtBinoculars);
        return l;
    }

    static void EtShow(H hud, ref H.WheelSlot s, List<int> entries)
    {
        int i = entries.IndexOf(hud._equipIndex);
        if (i < 0)
        {
            i = 0;
            hud._equipIndex = entries[0];
        }
        s.IsEquipment = true;
        s.Available = true;
        s.Label = H.EquipmentNames[hud._equipIndex];
        s.On = hud._equipActive == hud._equipIndex;
        s.VariationIndex = i;
        s.VariationCount = entries.Count;
    }

    // puts the tile on the first empty weapon tile clockwise from ring 3; true if it went on
    static bool EtFill(H hud)
    {
        EtCfg();
        if (!_etOn) return false;
        List<int> entries = EtEntries();
        if (entries.Count == 0) return false;
        List<H.WheelSlot> slots = hud._slots;
        int target = -1, best = int.MaxValue;
        for (int i = 0; i < slots.Count; i++)
        {
            H.WheelSlot s = slots[i];
            if (s.IsEquipment || s.Weapon != null || s.IsUnarmed || s.IsThrowables || s.IsConsumable) continue;
            int away = ((s.Ring - EtStartRing) % 8 + 8) % 8;
            if (away < best)
            {
                best = away;
                target = i;
            }
        }
        if (target < 0) return false;
        H.WheelSlot t = slots[target];
        EtShow(hud, ref t, entries);
        slots[target] = t;
        return true;
    }

    // ---- BuildSlots: the tile, after the weapons are laid out ----
    public static void ViCore__BuildSlots(H hud, Ped player) { }
    public static void GTA6Hud__BuildSlots(H hud, Ped player)
    {
        ViCore__BuildSlots(hud, player);
        bool was = _etPlaced;
        try { _etPlaced = EtFill(hud); } catch { _etPlaced = false; }
        // the ITEMS tiles were built inside BuildSlots, before this: build them again if the tile moved
        if (was != _etPlaced)
        {
            try { hud.BuildClothingSlots(player); } catch { }
        }
    }

    // ---- EquipmentSlot (the ITEMS tile): blank while the WEAPONS tab has the tile ----
    public static H.WheelSlot ViCore__EquipmentSlot(H hud) { return default(H.WheelSlot); }
    public static H.WheelSlot GTA6Hud__EquipmentSlot(H hud)
    {
        EtCfg();
        // the original's own empty tile (ring 5); it isn't called, as it would put _equipIndex back to the flashlight
        if (_etOn && _etPlaced) return new H.WheelSlot { Ring = 5, Label = "EQUIPMENT" };
        return ViCore__EquipmentSlot(hud);
    }

    // ---- HandleWheelTabInputCore: left / right / scroll on the tile changes the entry ----
    public static void ViCore__HandleWheelTabInputCore(H hud, Ped player) { }
    public static void GTA6Hud__HandleWheelTabInputCore(H hud, Ped player)
    {
        try { EtInput(hud); } catch { }
        ViCore__HandleWheelTabInputCore(hud, player);
    }

    static bool EtJust(int control)
    {
        return Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, control);
    }

    static void EtInput(H hud)
    {
        bool left = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 189) || H.ViKeyDown(Keys.Left);
        bool right = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 190) || H.ViKeyDown(Keys.Right);
        bool held = left || right;
        int step = 0;
        if (held && !_etHeld) step = right ? 1 : -1;
        _etHeld = held;

        EtCfg();
        if (!_etOn || !_etPlaced || !hud._wheelOpen || hud._wheelTab != H.WheelTab.Weapons) return;
        List<H.WheelSlot> slots = hud._slots;
        int h = hud._highlightIndex;
        if (h < 0 || h >= slots.Count || !slots[h].IsEquipment || slots[h].Weapon != null) return;
        List<int> entries = EtEntries();
        if (entries.Count < 2) return;    // nothing to change: left / right still turn the weapon page

        // as the ITEMS tile: the scroll (or aim / attack with [Wheel] Scroll = False)
        if (step == 0)
        {
            if (H._viScrollMode != 2 && (EtJust(242) || EtJust(14))) step = 1;
            else if (H._viScrollMode != 2 && (EtJust(241) || EtJust(15))) step = -1;
            else if (EtJust(24)) step = 1;
            else if (EtJust(25)) step = -1;
            Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 24, true);
            Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 25, true);
        }
        // left / right on the tile pick the entry, not the weapon page (the core reads this)
        if (held) hud._weaponPageDown = true;
        if (step == 0) return;

        int i = entries.IndexOf(hud._equipIndex);
        if (i < 0) i = 0;
        hud._equipIndex = entries[(i + step + entries.Count) % entries.Count];
        H.WheelSlot s = slots[h];
        EtShow(hud, ref s, entries);
        slots[h] = s;
        GTA6Hud.GameSfx.Hover();
    }

    // ---- CloseWheelCore: letting the wheel go on the tile uses its entry ----
    public static void ViCore__CloseWheelCore(H hud, Ped player) { }
    public static void GTA6Hud__CloseWheelCore(H hud, Ped player)
    {
        int use = -1;
        try
        {
            EtCfg();
            if (_etOn && _etPlaced && hud._wheelOpen && hud._wheelTab == H.WheelTab.Weapons)
            {
                List<H.WheelSlot> slots = hud._slots;
                int h = hud._highlightIndex;
                if (h >= 0 && h < slots.Count && slots[h].IsEquipment && slots[h].Weapon == null) use = hud._equipIndex;
            }
        }
        catch { }
        ViCore__CloseWheelCore(hud, player);
        if (use < 0 || player == null || !player.Exists()) return;
        try
        {
            // not when the wheel was shut for something else: dead, a cutscene / switch / fade (Hidden), the trunk,
            // the radio or the settings opening, or the wheel switched off (UpdateAndDrawWeaponWheel*)
            if (player.IsDead || H._viWheelOff || hud._trunkOpen || hud._settingsOpen || (hud._radio != null && hud._radio.IsOpen)) return;
            if (Function.Call<bool>(Hash.IS_CUTSCENE_PLAYING) || Function.Call<bool>(Hash.IS_PLAYER_SWITCH_IN_PROGRESS) ||
                Function.Call<bool>(Hash.IS_SCREEN_FADED_OUT)) return;
            // ViExtras' binoculars take it when ViExtras runs (it reads the pick itself, on the frame the wheel shuts)
            if (use == EtBinoculars && _viEquipExtAt != 0 && unchecked(Game.GameTime - _viEquipExtAt) < 2000) return;
            hud.UseEquipment(player, use);
        }
        catch { }
    }
}
