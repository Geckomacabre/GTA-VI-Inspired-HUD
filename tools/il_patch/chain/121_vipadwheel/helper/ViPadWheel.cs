// GTA6Hud chain step 121 (2026-12-13, on step 120 8b239084). Two reports; nothing here was seen in game.
//
// 1. GitHub #52 (Legacy, keyboard): in a car the Right arrow opens the weapon wheel.
//    [Wheel] VehicleOpenPadOnly = True (False: as before)
//  * Cause (UpdateAndDrawWeaponWheelCore): in a vehicle the wheel's open control is [Wheel] VehicleOpenControl = 190,
//    INPUT_FRONTEND_RIGHT. That is D-pad right on a pad and the Right arrow on a keyboard; the method reads it with
//    IS_DISABLED_CONTROL_PRESSED whatever the device, so holding Right arrow for 180 ms opened the wheel. The
//    keyboard's own wheel key there is Tab (control 37), read a few lines further down.
//  * Now, in a vehicle with the keyboard / mouse as the last input, the open control is 37 for that call (the field is
//    put back straight after), so only Tab opens the wheel and Right arrow is no longer read or taken from the game.
//  * Not changed: a pad (190 as before), on foot, and a vehicle with weapons while [Wheel] VehicleWeaponTab is on:
//    there Tab stays GTA's vehicle weapon switch, so VehicleOpenControl is still the keyboard's way to the wheel.
//
// 2. GitHub #50: PlayStation buttons on an Xbox pad.
//    [Controller] PressedFollowsStyle = True (False: as before)
//  * Cause (BadgeArt -> GetNamedIcon -> ControllerIcons.Resolve): a pad button's picture is Hud\Controllers\<style>\
//    glyph_<id>.png, and a held prompt swaps it for glyph_<id>_pressed.png. Only Hud\Prompts has the pressed pictures
//    (the PlayStation set), so with the Xbox style every hold prompt turned into the PlayStation button while held.
//  * Now a pressed picture that the style in use hasn't got is left out when that style isn't PlayStation: the prompt
//    keeps its own button (DrawViBadgeCore already falls back to the unpressed one). The ring still fills.
//  * Not fixed here: the pause menu / map / settings prompts ("I:glyph_*") come from the vipause texture atlas, which
//    has one set of buttons (PlayStation). That needs Xbox art in the atlas.
using System;
using GTA;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;

public static class ViPadWheel
{
    static bool _viPadWheelDone;
    static bool _vpwCfgRead;
    static int _vpwCfgAt;
    static bool _vpwPadOnly;
    static bool _vpwPressed;

    static void VpwCfg(H hud)
    {
        int now = H.VtTick();
        if (_vpwCfgRead && now - _vpwCfgAt < 2000 && now - _vpwCfgAt >= 0) return;
        _viPadWheelDone = true;
        _vpwCfgAt = now;
        _vpwPadOnly = true;
        _vpwPressed = true;
        if (hud == null) return;
        _vpwCfgRead = true;
        try
        {
            ScriptSettings s = hud.Settings;
            _vpwPadOnly = s.GetValue("Wheel", "VehicleOpenPadOnly", true);
            _vpwPressed = s.GetValue("Controller", "PressedFollowsStyle", true);
        }
        catch { }
    }

    // ---------------------------------------------------------------- 1. the wheel's key in a vehicle

    // UpdateAndDrawWeaponWheelCore as it was
    public static void ViCore__UpdateAndDrawWeaponWheelCore(H self, Ped player) { }

    public static void GTA6Hud__UpdateAndDrawWeaponWheelCore(H self, Ped player)
    {
        bool swap = false;
        try { swap = VpwKeyboardInCar(self, player); }
        catch { swap = false; }
        if (!swap)
        {
            ViCore__UpdateAndDrawWeaponWheelCore(self, player);
            return;
        }
        int keep = GTA6Hud.Ref.WheelVehicleOpenControl;
        GTA6Hud.Ref.WheelVehicleOpenControl = 37;   // INPUT_SELECT_WEAPON: Tab, the keyboard's wheel key
        try { ViCore__UpdateAndDrawWeaponWheelCore(self, player); }
        finally { GTA6Hud.Ref.WheelVehicleOpenControl = keep; }
    }

    static bool VpwKeyboardInCar(H self, Ped player)
    {
        VpwCfg(self);
        if (!_vpwPadOnly || player == null || !player.Exists() || !player.IsInVehicle()) return false;
        if (H.UsingPadStatic()) return false;
        if (GTA6Hud.Ref.WheelVehicleOpenControl == 37) return false;
        // a vehicle with weapons while Tab is kept for them: VehicleOpenControl stays the way to the wheel
        H.VkfCfg();
        if (H._vkfVehTab && H.ViArmed(player)) return false;
        return true;
    }

    // ---------------------------------------------------------------- 2. the pressed button picture

    // GetNamedIcon as it was
    public static CustomSprite ViCore__GetNamedIcon(H self, string file) { return null; }

    public static CustomSprite GTA6Hud__GetNamedIcon(H self, string file)
    {
        bool skip = false;
        try { skip = VpwNoPressed(self, file); }
        catch { skip = false; }
        if (skip) return null;
        return ViCore__GetNamedIcon(self, file);
    }

    // glyph_<id>_pressed.png that the style in use hasn't got, while it has glyph_<id>.png and isn't PlayStation
    static bool VpwNoPressed(H self, string file)
    {
        const string tail = "_pressed.png";
        if (file == null || file.Length <= 6 + tail.Length) return false;
        if (!file.StartsWith("glyph_", StringComparison.OrdinalIgnoreCase)) return false;
        if (!file.EndsWith(tail, StringComparison.OrdinalIgnoreCase)) return false;
        if (file.IndexOf('/') >= 0 || file.IndexOf('\\') >= 0) return false;
        VpwCfg(self);
        if (!_vpwPressed) return false;
        string dir = self._hudDir;
        if (string.IsNullOrEmpty(dir)) return false;
        string plain = file.Substring(0, file.Length - tail.Length) + ".png";
        string own = GTA6Hud.ControllerIcons.Resolve(dir, plain);
        if (own == null || !own.StartsWith("Controllers", StringComparison.OrdinalIgnoreCase)) return false;
        if (own.IndexOf("PlayStation", StringComparison.OrdinalIgnoreCase) >= 0) return false;
        string folder = System.IO.Path.GetDirectoryName(own);
        if (string.IsNullOrEmpty(folder)) return false;
        string want = System.IO.Path.Combine(dir, folder, file).ToLowerInvariant();
        if (_vpwHas == null) _vpwHas = new System.Collections.Generic.Dictionary<string, bool>();
        bool has;
        if (!_vpwHas.TryGetValue(want, out has))
        {
            has = System.IO.File.Exists(want);
            _vpwHas[want] = has;
        }
        return !has;
    }

    static System.Collections.Generic.Dictionary<string, bool> _vpwHas;
}
