// GTA6Hud chain step 52 (2026-12-03, on f4f1f762 = step 51): every HUD piece and menu switchable on its own, and
// "off" gives GTA V's own piece back. Keys (3.0 toggles GTA6Hud.md, "Keys for HUD OPTIONS"): a [Hud]/[Menus] key wins
// when the file has it, else the old key, else the default. Plus the forced-on fix: StatusBars, InteractMarkers,
// MinimapMode, [Notifications] Enabled and [VehicleCard] Enabled were set True (and True written back) on every load;
// now the player's values are read and never overwritten (the patcher turns those five SetValue calls into ViNoSet*).
using System;
using System.IO;
using GTA;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;
using R = GTA6Hud.Ref;

public static class ViToggles
{
    public static bool _viTogglesDone;
    public static H _viTgHud;
    // "Off" flags, so a field's default (false) is the VI piece, as before
    public static bool _viStarsOff, _viMoneyOff, _viWeaponOff, _viSubsOff, _viWheelOff, _viGunStoreOff, _viWardrobeOff;
    public static bool _viBarsHid;   // GTA6Hud hid GTA V's minimap bars this session (so turning them back on is ours to do)

    // [sec] key when the file has it (true/false/1/0), else cur
    public static bool ViK(ScriptSettings s, string sec, string key, bool cur)
    {
        if (s == null) return cur;
        string v = s.GetValue<string>(sec, key, null);
        if (v == null) return cur;
        v = v.Trim();
        if (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
        if (v == "0" || v.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
        return cur;
    }

    // stand-ins for the forced SetValue(..., true) calls: the player's value stays in the file
    public static void ViNoSetB(ScriptSettings s, string sec, string key, bool v) { }
    public static void ViNoSetI(ScriptSettings s, string sec, string key, int v) { }

    // both Ref.Load(Settings) calls (EnsureAssets, F10) come here
    public static void ViRefLoad(ScriptSettings s)
    {
        R.Load(s);
        ViStatics(s);
        if (_viTgHud != null) ViApply(_viTgHud);
    }

    public static void ViStatics(ScriptSettings s)
    {
        R.NotificationsEnabled = s.GetValue<bool>("Notifications", "Enabled", true);
        R.VehicleCardEnabled = ViK(s, "Hud", "VehicleCard", s.GetValue<bool>("VehicleCard", "Enabled", true));
        R.InteractEnabled = ViK(s, "Hud", "Prompts", R.InteractEnabled);
        R.HelpTextEnabled = ViK(s, "Hud", "HelpBox", R.HelpTextEnabled);
        R.LocationEnabled = ViK(s, "Hud", "Location", R.LocationEnabled);
        R.PauseMenuEnabled = ViK(s, "Menus", "PauseMenu", R.PauseMenuEnabled);
        R.AtmEnabled = ViK(s, "Menus", "Atm", R.AtmEnabled);
        R.SettingsReplacesInteractionMenu = ViK(s, "Menus", "InteractionMenuOnM", R.SettingsReplacesInteractionMenu);
        R.SwapEnabled = ViK(s, "Menus", "CharacterWheel", R.SwapEnabled);
        _viStarsOff = !ViK(s, "Hud", "WantedStars", true);
        _viMoneyOff = !ViK(s, "Hud", "Money", true);
        _viWeaponOff = !ViK(s, "Hud", "WeaponAmmo", true);
        _viSubsOff = !ViK(s, "Hud", "Subtitles", true);
        _viWheelOff = !ViK(s, "Menus", "WeaponWheel", true);
        _viGunStoreOff = !ViK(s, "Menus", "GunStore", true);
        _viWardrobeOff = !ViK(s, "Menus", "Wardrobe", true);
    }

    // the instance switches (and the ones read once, after they've been read)
    public static void ViApply(H hud)
    {
        ScriptSettings s = hud.Settings;
        if (s == null) return;
        int mm = s.GetValue<int>("Settings", "MinimapMode", 0);
        hud._minimapMode = (H.MinimapMode)(mm < 0 || mm > 2 ? 0 : mm);
        hud._barsOn = ViK(s, "Hud", "StatusBars", s.GetValue<bool>("Settings", "StatusBars", true));
        hud._markersOn = s.GetValue<bool>("Settings", "InteractMarkers", true);
        if (hud._customsLoaded) hud._customsEnabled = ViK(s, "Menus", "Customs", s.GetValue<bool>("Customs", "Enabled", true));
        if (hud._viceLoaded) ViCrosshair(hud, s);
    }

    static void ViCrosshair(H hud, ScriptSettings s)
    {
        bool on = ViK(s, "Hud", "Crosshair", s.GetValue<bool>("Reticle", "Enabled", H.ViceEnabled));
        try { if (File.Exists(Path.Combine(hud.BaseDirectory, "VicePoint.dll"))) on = false; } catch { }
        H.ViceEnabled = on;
    }

    // EnsureAssets: Ref.Load (above), then its own forced lines; the player's values go back over those
    public static void GTA6Hud__EnsureAssets(H hud)
    {
        _viTgHud = hud;
        ViCore__EnsureAssets(hud);
        if (hud.Settings != null) ViStatics(hud.Settings);
        ViApply(hud);
    }

    public static void GTA6Hud__LoadCustoms(H hud)
    {
        bool first = !hud._customsLoaded;
        ViCore__LoadCustoms(hud);
        if (first && hud.Settings != null) hud._customsEnabled = ViK(hud.Settings, "Menus", "Customs", hud._customsEnabled);
    }

    public static void GTA6Hud__ViceLoadSettings(H hud)
    {
        bool first = !hud._viceLoaded;
        ViCore__ViceLoadSettings(hud);
        if (first && hud.Settings != null) ViCrosshair(hud, hud.Settings);
    }

    // the hold-V menu's own rows keep the new keys in step (else a [Hud] key in the file would undo the row on reload)
    public static void GTA6Hud__SettingsToggle(H hud, int i)
    {
        ViCore__SettingsToggle(hud, i);
        ScriptSettings s = hud.Settings;
        if (s == null) return;
        if (i == 1) { s.SetValue<bool>("Hud", "StatusBars", hud._barsOn); H.ViSaveSettings(s); }
        else if (i == 4) { s.SetValue<bool>("Hud", "VehicleCard", R.VehicleCardEnabled); H.ViSaveSettings(s); }
    }

    // the originals, kept by the patcher as <Name>Core
    public static void ViCore__EnsureAssets(H hud) { }
    public static void ViCore__LoadCustoms(H hud) { }
    public static void ViCore__ViceLoadSettings(H hud) { }
    public static void ViCore__SettingsToggle(H hud, int i) { }
    public static void ViCore__DrawGunStorePrompt(H hud, Ped player) { }
    public static void ViCore__DrawWardrobePrompt(H hud, Ped player) { }
    public static void ViCore__DrawLockerPrompt(H hud, Ped player) { }

    // ---- what GTA6Hud hides of GTA V's: only what it draws itself ----

    public static void ViHide(HudComponent c)
    {
        int n = (int)c;
        if (n == 1 ? _viStarsOff : n == 2 ? _viWeaponOff : (n == 3 || n == 4 || n == 13) ? _viMoneyOff : false) return;
        Hud.HideComponentThisFrame(c);
    }

    // UpdateNativeShops' DISPLAY_CASH(false) while in a GTA V shop: only with the VI money on
    // (SHVDN's one-argument overload, as the original call: Function.Call(Hash, InputArgument))
    public static void ViCallMoney(Hash h, InputArgument a)
    {
        if (!_viMoneyOff) Function.Call(h, a);
    }

    public static void GTA6Hud__HideVanillaHudNowCore(H hud, Ped player)
    {
        if (!hud._assetsReady) return;
        ViHide((HudComponent)1);
        ViHide((HudComponent)3);
        ViHide((HudComponent)4);
        ViHide((HudComponent)13);
        ViHide((HudComponent)2);
        if (R.LocationEnabled && R.LocationHideVanilla)
        {
            Hud.HideComponentThisFrame((HudComponent)7);
            Hud.HideComponentThisFrame((HudComponent)9);
        }
        hud.HideVanillaHealthBars();
    }

    // GTA V's health/armour bars under the minimap: hidden only while the VI bars are on. Off again: the minimap movie
    // gets GTA V's own type back (MINIMAP.as SETUP_HEALTH_ARMOUR: 1 = the radar's bars, 2 = the big map's, 3 = the golf
    // clip, which is what VanillaBarsType=3 hides them with). Only after GTA6Hud hid them in this session.
    public static void GTA6Hud__HideVanillaHealthBars(H hud)
    {
        bool hide = R.HideVanillaBars && R.VanillaBarsType >= 0 && hud._barsOn;
        if (!hide && !_viBarsHid) return;
        if (Game.GameTime < hud._vanillaBarsTimer) return;
        hud._vanillaBarsTimer = Game.GameTime + 1000;
        if (hud._minimapSf == null) hud._minimapSf = new Scaleform("minimap");
        if (!hud._minimapSf.IsLoaded) return;
        if (hide)
        {
            hud._minimapSf.CallFunction("SETUP_HEALTH_ARMOUR", new object[1] { R.VanillaBarsType });
            _viBarsHid = true;
        }
        else
        {
            // 1 always: the big map (2) is GTA Online's; GTA6Hud never turns it on, and IS_BIGMAP_ACTIVE is FiveM's only
            hud._minimapSf.CallFunction("SETUP_HEALTH_ARMOUR", new object[1] { 1 });
            _viBarsHid = false;
        }
    }

    // the top-right stack, row by row: stars ([Hud] WantedStars), ammo + gun ([Hud] WeaponAmmo), cash ([Hud] Money);
    // Z (control 20) is GTA V's again with [Hud] Money off (its cash reveal); the VI peeks still read it
    public static void GTA6Hud__DrawTopRightClusterCore(H hud, Ped player)
    {
        if (!hud._assetsReady) return;
        ViHide((HudComponent)1);
        ViHide((HudComponent)3);
        ViHide((HudComponent)4);
        ViHide((HudComponent)13);
        ViHide((HudComponent)2);
        float dt = Game.LastFrameTime;
        hud.UpdateCashState(dt);
        Wanted wanted = Game.Player.Wanted;
        int heat = H._viStarLook > 0 ? H._viHeatStars : 0;
        bool stars = !_viStarsOff && (wanted.WantedLevel > 0 || heat > 0);
        if (!_viMoneyOff) Game.DisableControlThisFrame((Control)20);
        bool cash = !_viMoneyOff && (Function.Call<bool>(unchecked((Hash)(-2136817780763624675L)), 0, 20) || hud._wheelOpen || hud._servicesPump != 0
            || hud._cashVisibleFor > 0f || Game.GameTime < hud._atStationUntil);
        hud.UpdatePoliceIcons(player);
        bool police = R.PoliceIconsEnabled && hud.AnyPoliceIconOn();
        Weapon current = player.Weapons.Current;
        bool armed = !_viWeaponOff && current != null && (int)current.Hash != -1569615261;
        bool ammo = armed && current.AmmoInClip + current.Ammo > 0;
        float y = 24.557314f;
        if (stars)
        {
            H.ViStarsRow(hud, y, wanted, heat);
            y += 24.33889f;
        }
        if (police)
        {
            hud.DrawPoliceRow(y);
            y += 22.466667f;
        }
        if (ammo)
        {
            hud.DrawAmmoRow(y, current);
            y += R.AmmoRowH + R.StackRowGap;
        }
        if (armed)
        {
            hud.DrawGunRow(y, current);
            y += R.GunRowH + R.StackRowGap;
        }
        if (cash) y += hud.ViCashRows(y) + 6.864815f;
        H._viStackBottom = y;
        if (!_viMoneyOff) hud.DrawCashPopups(dt, R.CashPopupTop);
    }

    // the VI speech captions ([Hud] Subtitles); GTA V's own subtitles are never touched by them
    public static void GTA6Hud__DrawSubtitles(H hud)
    {
        try { H.ViBrCapture(hud); } catch { }
        if (!_viSubsOff) hud.DrawSubtitlesCore();
    }

    // [Menus] WeaponWheel off: GTA V's wheel (control 37 and the scroll are left to the game)
    public static void GTA6Hud__UpdateAndDrawWeaponWheel(H hud, Ped player)
    {
        H._viScrollMaskDone = true;
        if (_viWheelOff)
        {
            if (hud._wheelOpen) hud.CloseWheel(player);
            H._viLetScroll = true;
            return;
        }
        if (H._viScrollMode == 0) H.ViReadSettings(hud);
        H._viLetScroll = !hud._wheelOpen && (H._viScrollMode == 2 || H.ViArmed(player));
        hud.UpdateAndDrawWeaponWheelCore(player);
    }

    // [Hud] HelpBox off: GTA V's help box; GTA6Hud's own tips go to it instead of nowhere
    public static void GTA6Hud__UpdateAndDrawHelpText(H hud)
    {
        H._viInHelp = true;
        try
        {
            hud.UpdateAndDrawHelpTextCore();
            if (!R.HelpTextEnabled && Game.GameTime < hud._tipUntil && !string.IsNullOrEmpty(hud._tipText))
                Screen.ShowHelpTextThisFrame(hud._tipText, false);
        }
        finally
        {
            H._viInHelp = false;
        }
    }

    // [Menus] GunStore / Wardrobe off: no VI prompt at the counter or the stands, so GTA V's shop is the one used
    // (the wardrobe's outfit upkeep, WardrobeWatch, keeps running for clothes already worn)
    public static void GTA6Hud__DrawGunStorePrompt(H hud, Ped player)
    {
        if (_viGunStoreOff) { hud._gsClerk = null; return; }
        ViCore__DrawGunStorePrompt(hud, player);
    }

    public static void GTA6Hud__DrawWardrobePrompt(H hud, Ped player)
    {
        if (!_viWardrobeOff) ViCore__DrawWardrobePrompt(hud, player);
    }

    public static void GTA6Hud__DrawLockerPrompt(H hud, Ped player)
    {
        if (!_viWardrobeOff) ViCore__DrawLockerPrompt(hud, player);
    }
}
