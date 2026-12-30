// GTA6Hud chain step 115 (2026-12-11, on step 114 ad5e24eb). Two GitHub reports; causes are from the step 114
// decompile (build\dec of 114_vipolicefix) and GTA's control data (update.rpf x64\data\control\default.meta,
// settings.meta). Nothing here was seen in game.
//
// [HelpText] KeyNames = True (False: as before)
//  * GitHub #13 (12-09): GTA's help boxes said "Hold / to rotate left/right." and "Hold to increase altitude.":
//    HelpText.Clean drops every ~INPUT_...~ token but INPUT_CONTEXT / INPUT_PICKUP, so any other key vanished from
//    the HUD's help box. Now each ~INPUT_name~ becomes the key it is bound to right now (keyboard or pad, as GTA's
//    GET_CONTROL_INSTRUCTIONAL_BUTTONS_STRING says), in bold like the E. A token the HUD can't name (an unknown
//    input, ~INPUTGROUP_...~, no button) leaves that message to GTA's own help box instead of a gap. INPUT_CONTEXT /
//    INPUT_PICKUP stay [HelpText] ContextButton as before, and a message whose E comes from another input (INPUT_TALK)
//    isn't turned into an in-world prompt by ViHelpInWorld, which only context messages were before.
// [Wheel] VehicleWeaponTab = True (False: as before)
//  * GitHub #43: in a jet or a helicopter the weapon wouldn't switch on a keyboard. GTA's PC keys for
//    INPUT_VEH_SELECT_NEXT_WEAPON (99) are the wheel up and Tab, and INPUT_VEH_FLY_SELECT_NEXT_WEAPON (115) is mapped
//    identically. UpdateAndDrawWeaponWheelCore takes Tab (INPUT_SELECT_WEAPON, 37) in any vehicle on a keyboard as
//    the wheel's button: a hold opens the HUD's wheel, a tap runs its quick draw (Weapons.Select). In a vehicle with
//    weapons, while Tab is also down as the game's vehicle weapon switch (99 / 100 / 115 / 116 pressed with it), it
//    is now left to the game; [Wheel] VehicleOpenControl still opens the wheel. Pads never took this path.
using System;
using System.Collections.Generic;
using System.Text;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViKeysFix
{
    static bool _viKeysFixDone;
    static int _vkfCfgAt;
    static bool _vkfCfgRead;
    static bool _vkfNames;
    static bool _vkfVehTab;
    static Dictionary<string, int> _vkfInputs;
    static List<string> _vkfKeys;
    static bool _vkfUnnamed;
    static string _vkfFallback;
    static bool _vkfOtherE;
    static string _vkfNoWorld;

    static void VkfCfg()
    {
        H hud = H._vwHud;
        int now = H.VtTick();
        if (_vkfCfgRead && now - _vkfCfgAt < 2000 && now - _vkfCfgAt >= 0) return;
        _viKeysFixDone = true;
        _vkfCfgAt = now;
        _vkfNames = _vkfVehTab = true;
        if (hud == null) return;
        _vkfCfgRead = true;
        try
        {
            ScriptSettings s = hud.Settings;
            _vkfNames = s.GetValue("HelpText", "KeyNames", true);
            _vkfVehTab = s.GetValue("Wheel", "VehicleWeaponTab", true);
        }
        catch { }
    }

    // ---- #43: Tab in an armed vehicle ---------------------------------------------------------------------------

    // Stands for the first UsingPad() in UpdateAndDrawWeaponWheelCore, the one in "if (in a vehicle && !flag &&
    // !UsingPad()) { take Tab }": true skips taking Tab.
    public static bool VkfPadOrVehicleTab()
    {
        if (H.UsingPad()) return true;
        VkfCfg();
        if (!_vkfVehTab) return false;
        try
        {
            Ped player = Game.Player.Character;
            if (player == null || !player.Exists() || !player.IsInVehicle() || !H.ViArmed(player)) return false;
            return VkfDown(99) || VkfDown(100) || VkfDown(115) || VkfDown(116);
        }
        catch { return false; }
    }

    static bool VkfDown(int control)
    {
        return Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, control) || Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, control);
    }

    // ---- #13: the keys in GTA's help text -----------------------------------------------------------------------

    public static string HelpText__Clean(string raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return raw;
        }
        VkfCfg();
        StringBuilder stringBuilder = new StringBuilder(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            if (raw[i] != '~')
            {
                stringBuilder.Append(raw[i]);
                continue;
            }
            int num = raw.IndexOf('~', i + 1);
            if (num < 0)
            {
                break;
            }
            string text = raw.Substring(i + 1, num - i - 1);
            i = num;
            if (text == "a" || text == "INPUT_CONTEXT" || text == "INPUT_PICKUP")
            {
                stringBuilder.Append(GTA6Hud.Ref.HelpContextButton);
                VkfKey(GTA6Hud.Ref.HelpContextButton);
            }
            else if (text == "n")
            {
                stringBuilder.Append(' ');
            }
            else if (_vkfNames && text.StartsWith("INPUT", StringComparison.Ordinal))
            {
                string key = VkfKeyFor(text);
                if (key == null)
                {
                    _vkfUnnamed = true;
                    continue;
                }
                stringBuilder.Append(key);
                VkfKey(key);
                // another input on the context key (INPUT_TALK...): "Press E to ..." would now pass ViHelpInWorld's
                // test, which only the context prompts did before
                if (string.Equals(key, GTA6Hud.Ref.HelpContextButton, StringComparison.OrdinalIgnoreCase)) _vkfOtherE = true;
            }
        }
        return stringBuilder.ToString().Replace("  ", " ").Trim();
    }

    static void VkfKey(string key)
    {
        if (_vkfKeys != null && !string.IsNullOrEmpty(key) && !_vkfKeys.Contains(key)) _vkfKeys.Add(key);
    }

    // "INPUT_VEH_FLY_YAW_LEFT" -> "A" (or "LEFT-STICK" on a pad); null: no name for it
    static string VkfKeyFor(string token)
    {
        if (!token.StartsWith("INPUT_", StringComparison.Ordinal)) return null;   // ~INPUTGROUP_...~
        VkfTable();
        if (!_vkfInputs.TryGetValue(token.Substring(6), out int control)) return null;
        string raw = null;
        try { raw = Function.Call<string>(Hash.GET_CONTROL_INSTRUCTIONAL_BUTTONS_STRING, 0, control, true); }
        catch { }
        return VkfButton(raw);
    }

    // GTA's button string ("t_A", "b_1002", "b_30", several joined by '%') as words for the help box
    static string VkfButton(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return null;
        int pct = raw.IndexOf('%');
        if (pct > 0) raw = raw.Substring(0, pct);
        if (raw.Length < 3) return null;
        string kind = raw.Substring(0, 2), body = raw.Substring(2);
        if (kind == "t_" || kind == "T_")
        {
            if (body.Length == 0) return null;
            for (int i = 0; i < body.Length; i++) if (body[i] <= ' ' || body[i] > '~') return null;
            return body.ToUpperInvariant();
        }
        if (kind != "b_" || !int.TryParse(body, out int n)) return null;
        string pad = VkfPad(n);
        if (pad != null) return pad;
        return VkfKeyboard(n);
    }

    static bool VkfPs()
    {
        string style = GTA6Hud.ControllerIcons.Style ?? "";
        if (style.Equals("PlayStation", StringComparison.OrdinalIgnoreCase)) return true;
        if (style.Equals("Xbox", StringComparison.OrdinalIgnoreCase)) return false;
        return GTA6Hud.ControllerIcons._detected == "PlayStation";
    }

    // the pad buttons (ViExtras Art.cs PadIcons, after vice_hud's client_glyphs.lua)
    static string VkfPad(int n)
    {
        bool ps = VkfPs();
        switch (n)
        {
            case 4: return "D-PAD-UP";
            case 5: return "D-PAD-DOWN";
            case 6: return "D-PAD-LEFT";
            case 7: return "D-PAD-RIGHT";
            case 8: case 9: case 10: case 11: return "D-PAD";
            case 12: case 13: case 14: case 15: case 16: case 17: case 18: case 19: case 20: return "LEFT-STICK";
            case 21: case 22: case 23: case 24: case 25: case 26: case 27: case 28: case 29: return "RIGHT-STICK";
            case 30: return ps ? "CROSS" : "A";
            case 31: return ps ? "CIRCLE" : "B";
            case 32: return ps ? "SQUARE" : "X";
            case 33: return ps ? "TRIANGLE" : "Y";
            case 34: return ps ? "L1" : "LB";
            case 35: return ps ? "L2" : "LT";
            case 36: return ps ? "R1" : "RB";
            case 37: return ps ? "R2" : "RT";
            case 38: return ps ? "OPTIONS" : "START";
            case 39: return ps ? "TOUCHPAD" : "BACK";
        }
        return null;
    }

    // the keyboard and mouse codes (ViExtras Art.cs KbmIcons)
    static string VkfKeyboard(int n)
    {
        if (n >= 136 && n <= 145) return "NUM" + (n - 136);
        if (n >= 170 && n <= 181) return "F" + (n - 169);
        if (n >= 103 && n <= 107) return "MOUSE" + (n - 99);
        switch (n)
        {
            case 0: case 194: return "UP";
            case 1: case 195: return "DOWN";
            case 2: case 196: return "LEFT";
            case 3: case 197: return "RIGHT";
            case 100: return "LMB";
            case 101: return "RMB";
            case 102: return "MMB";
            case 115: return "WHEEL-UP";
            case 116: return "WHEEL-DOWN";
            case 130: return "NUM-";
            case 131: return "NUM+";
            case 198: case 210: return "DEL";
            case 199: return "ESC";
            case 200: case 211: return "INS";
            case 201: case 212: return "END";
            case 1000: case 1001: return "SHIFT";
            case 1002: return "TAB";
            case 1003: return "ENTER";
            case 1004: return "BACKSPACE";
            case 1008: case 1055: return "HOME";
            case 1009: case 1056: return "PGUP";
            case 1010: return "PGDN";
            case 1012: return "CAPS";
            case 1013: case 1014: return "CTRL";
            case 1015: case 1016: return "ALT";
            case 2000: return "SPACE";
        }
        return null;
    }

    // HelpText.Accept as it was, plus: the keys Clean put in are bold, and a message with a key it couldn't name is
    // GTA's own (no _text; ViHides lets GTA's box show)
    public static void HelpText__Accept(GTA6Hud.HelpText self, string label)
    {
        self._match = label;
        string localizedString = Game.GetLocalizedString(label);
        _vkfKeys = new List<string>();
        _vkfUnnamed = false;
        _vkfOtherE = false;
        self._text = GTA6Hud.HelpText.Clean(localizedString);
        List<string> keys = _vkfKeys;
        _vkfKeys = null;
        _vkfFallback = _vkfUnnamed ? label : null;
        _vkfNoWorld = _vkfOtherE ? label : null;
        if (_vkfUnnamed) self._text = null;
        List<string> list = new List<string>();
        int num = 0;
        while (!string.IsNullOrEmpty(localizedString) && num < localizedString.Length)
        {
            int num2 = localizedString.IndexOf("~h~", num, StringComparison.Ordinal);
            if (num2 < 0)
            {
                break;
            }
            int num3 = num2 + 3;
            int num4 = localizedString.IndexOf('~', num3);
            string text = GTA6Hud.HelpText.Clean((num4 < 0) ? localizedString.Substring(num3) : localizedString.Substring(num3, num4 - num3));
            if (!string.IsNullOrEmpty(text))
            {
                string[] array = text.Split(' ');
                foreach (string text2 in array)
                {
                    int j = 0;
                    int num5;
                    for (num5 = text2.Length; j < num5 && ".,:;!?()[]\"'".IndexOf(text2[j]) >= 0; j++)
                    {
                    }
                    while (num5 > j && ".,:;!?()[]\"'".IndexOf(text2[num5 - 1]) >= 0)
                    {
                        num5--;
                    }
                    if (num5 > j)
                    {
                        list.Add(text2.Substring(j, num5 - j));
                    }
                }
            }
            if (num4 < 0)
            {
                break;
            }
            num = ((num4 + 3 > localizedString.Length || (string.CompareOrdinal(localizedString, num4, "~h~", 0, 3) != 0 && string.CompareOrdinal(localizedString, num4, "~s~", 0, 3) != 0)) ? (num4 + 1) : (num4 + 3));
        }
        // the keys bold as the E was: only when this message named a key other than the E, so a message with just
        // the E (or none) is drawn exactly as before
        if (_vkfNames && keys != null && keys.Count > 0 && !(keys.Count == 1 && keys[0] == GTA6Hud.Ref.HelpContextButton))
        {
            for (int k = 0; k < keys.Count; k++)
            {
                // ViHbIsBold matches ignoring case: a key "A" or "UP" would also bold the words "a" / "up"
                if (!list.Contains(keys[k]) && !VkfPlainWord(self._text, keys[k])) list.Add(keys[k]);
            }
        }
        H._viHbBold = list;
        self._seen.Remove(label);
        self._seen.Insert(0, label);
        while (self._seen.Count > GTA6Hud.Ref.HelpTextRecentMax)
        {
            self._seen.RemoveAt(self._seen.Count - 1);
        }
    }

    // the text also has this word in another case ("a" beside the key "A")
    static bool VkfPlainWord(string text, string key)
    {
        if (string.IsNullOrEmpty(text)) return false;
        string[] words = text.Split(' ');
        for (int i = 0; i < words.Length; i++)
        {
            string w = words[i];
            int a = 0, b = w.Length;
            while (a < b && ".,:;!?()[]\"'/".IndexOf(w[a]) >= 0) a++;
            while (b > a && ".,:;!?()[]\"'/".IndexOf(w[b - 1]) >= 0) b--;
            w = w.Substring(a, b - a);
            if (string.Equals(w, key, StringComparison.OrdinalIgnoreCase) && !string.Equals(w, key, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    // ViHelpInWorld as it was, but not for a message whose "E" came from another input than the context one
    public static bool ViCore__ViHelpInWorld(H self, string text) { return false; }

    public static bool GTA6Hud__ViHelpInWorld(H self, string text)
    {
        if (_vkfNoWorld != null && self._help != null && self._help._match == _vkfNoWorld) return false;
        return ViCore__ViHelpInWorld(self, text);
    }

    // ViHides as it was, but a message left to GTA (a key the HUD couldn't name) isn't hidden
    public static bool HelpText__ViHides(GTA6Hud.HelpText self)
    {
        if (_vkfFallback != null && self._match != null && self._match == _vkfFallback) return false;
        if (GTA6Hud.Ref.HelpTextEnabled && self._labels.Count > 0)
        {
            return !GTA6Hud.HelpText.ViHelpUnknown;
        }
        return false;
    }

    // GTA's input names (INPUT_ dropped) to their control index, 0..360, as GTA V's control list has them
    static void VkfTable()
    {
        if (_vkfInputs != null) return;
        var d = new Dictionary<string, int>();   // string keys compare ordinally by default (the patcher can't copy the comparer overload)
        d.Add("NEXT_CAMERA", 0);
        d.Add("LOOK_LR", 1);
        d.Add("LOOK_UD", 2);
        d.Add("LOOK_UP_ONLY", 3);
        d.Add("LOOK_DOWN_ONLY", 4);
        d.Add("LOOK_LEFT_ONLY", 5);
        d.Add("LOOK_RIGHT_ONLY", 6);
        d.Add("CINEMATIC_SLOWMO", 7);
        d.Add("SCRIPTED_FLY_UD", 8);
        d.Add("SCRIPTED_FLY_LR", 9);
        d.Add("SCRIPTED_FLY_ZUP", 10);
        d.Add("SCRIPTED_FLY_ZDOWN", 11);
        d.Add("WEAPON_WHEEL_UD", 12);
        d.Add("WEAPON_WHEEL_LR", 13);
        d.Add("WEAPON_WHEEL_NEXT", 14);
        d.Add("WEAPON_WHEEL_PREV", 15);
        d.Add("SELECT_NEXT_WEAPON", 16);
        d.Add("SELECT_PREV_WEAPON", 17);
        d.Add("SKIP_CUTSCENE", 18);
        d.Add("CHARACTER_WHEEL", 19);
        d.Add("MULTIPLAYER_INFO", 20);
        d.Add("SPRINT", 21);
        d.Add("JUMP", 22);
        d.Add("ENTER", 23);
        d.Add("ATTACK", 24);
        d.Add("AIM", 25);
        d.Add("LOOK_BEHIND", 26);
        d.Add("PHONE", 27);
        d.Add("SPECIAL_ABILITY", 28);
        d.Add("SPECIAL_ABILITY_SECONDARY", 29);
        d.Add("MOVE_LR", 30);
        d.Add("MOVE_UD", 31);
        d.Add("MOVE_UP_ONLY", 32);
        d.Add("MOVE_DOWN_ONLY", 33);
        d.Add("MOVE_LEFT_ONLY", 34);
        d.Add("MOVE_RIGHT_ONLY", 35);
        d.Add("DUCK", 36);
        d.Add("SELECT_WEAPON", 37);
        d.Add("PICKUP", 38);
        d.Add("SNIPER_ZOOM", 39);
        d.Add("SNIPER_ZOOM_IN_ONLY", 40);
        d.Add("SNIPER_ZOOM_OUT_ONLY", 41);
        d.Add("SNIPER_ZOOM_IN_SECONDARY", 42);
        d.Add("SNIPER_ZOOM_OUT_SECONDARY", 43);
        d.Add("COVER", 44);
        d.Add("RELOAD", 45);
        d.Add("TALK", 46);
        d.Add("DETONATE", 47);
        d.Add("HUD_SPECIAL", 48);
        d.Add("ARREST", 49);
        d.Add("ACCURATE_AIM", 50);
        d.Add("CONTEXT", 51);
        d.Add("CONTEXT_SECONDARY", 52);
        d.Add("WEAPON_SPECIAL", 53);
        d.Add("WEAPON_SPECIAL_TWO", 54);
        d.Add("DIVE", 55);
        d.Add("DROP_WEAPON", 56);
        d.Add("DROP_AMMO", 57);
        d.Add("THROW_GRENADE", 58);
        d.Add("VEH_MOVE_LR", 59);
        d.Add("VEH_MOVE_UD", 60);
        d.Add("VEH_MOVE_UP_ONLY", 61);
        d.Add("VEH_MOVE_DOWN_ONLY", 62);
        d.Add("VEH_MOVE_LEFT_ONLY", 63);
        d.Add("VEH_MOVE_RIGHT_ONLY", 64);
        d.Add("VEH_SPECIAL", 65);
        d.Add("VEH_GUN_LR", 66);
        d.Add("VEH_GUN_UD", 67);
        d.Add("VEH_AIM", 68);
        d.Add("VEH_ATTACK", 69);
        d.Add("VEH_ATTACK2", 70);
        d.Add("VEH_ACCELERATE", 71);
        d.Add("VEH_BRAKE", 72);
        d.Add("VEH_DUCK", 73);
        d.Add("VEH_HEADLIGHT", 74);
        d.Add("VEH_EXIT", 75);
        d.Add("VEH_HANDBRAKE", 76);
        d.Add("VEH_HOTWIRE_LEFT", 77);
        d.Add("VEH_HOTWIRE_RIGHT", 78);
        d.Add("VEH_LOOK_BEHIND", 79);
        d.Add("VEH_CIN_CAM", 80);
        d.Add("VEH_NEXT_RADIO", 81);
        d.Add("VEH_PREV_RADIO", 82);
        d.Add("VEH_NEXT_RADIO_TRACK", 83);
        d.Add("VEH_PREV_RADIO_TRACK", 84);
        d.Add("VEH_RADIO_WHEEL", 85);
        d.Add("VEH_HORN", 86);
        d.Add("VEH_FLY_THROTTLE_UP", 87);
        d.Add("VEH_FLY_THROTTLE_DOWN", 88);
        d.Add("VEH_FLY_YAW_LEFT", 89);
        d.Add("VEH_FLY_YAW_RIGHT", 90);
        d.Add("VEH_PASSENGER_AIM", 91);
        d.Add("VEH_PASSENGER_ATTACK", 92);
        d.Add("VEH_SPECIAL_ABILITY_FRANKLIN", 93);
        d.Add("VEH_STUNT_UD", 94);
        d.Add("VEH_CINEMATIC_UD", 95);
        d.Add("VEH_CINEMATIC_UP_ONLY", 96);
        d.Add("VEH_CINEMATIC_DOWN_ONLY", 97);
        d.Add("VEH_CINEMATIC_LR", 98);
        d.Add("VEH_SELECT_NEXT_WEAPON", 99);
        d.Add("VEH_SELECT_PREV_WEAPON", 100);
        d.Add("VEH_ROOF", 101);
        d.Add("VEH_JUMP", 102);
        d.Add("VEH_GRAPPLING_HOOK", 103);
        d.Add("VEH_SHUFFLE", 104);
        d.Add("VEH_DROP_PROJECTILE", 105);
        d.Add("VEH_MOUSE_CONTROL_OVERRIDE", 106);
        d.Add("VEH_FLY_ROLL_LR", 107);
        d.Add("VEH_FLY_ROLL_LEFT_ONLY", 108);
        d.Add("VEH_FLY_ROLL_RIGHT_ONLY", 109);
        d.Add("VEH_FLY_PITCH_UD", 110);
        d.Add("VEH_FLY_PITCH_UP_ONLY", 111);
        d.Add("VEH_FLY_PITCH_DOWN_ONLY", 112);
        d.Add("VEH_FLY_UNDERCARRIAGE", 113);
        d.Add("VEH_FLY_ATTACK", 114);
        d.Add("VEH_FLY_SELECT_NEXT_WEAPON", 115);
        d.Add("VEH_FLY_SELECT_PREV_WEAPON", 116);
        d.Add("VEH_FLY_SELECT_TARGET_LEFT", 117);
        d.Add("VEH_FLY_SELECT_TARGET_RIGHT", 118);
        d.Add("VEH_FLY_VERTICAL_FLIGHT_MODE", 119);
        d.Add("VEH_FLY_DUCK", 120);
        d.Add("VEH_FLY_ATTACK_CAMERA", 121);
        d.Add("VEH_FLY_MOUSE_CONTROL_OVERRIDE", 122);
        d.Add("VEH_SUB_TURN_LR", 123);
        d.Add("VEH_SUB_TURN_LEFT_ONLY", 124);
        d.Add("VEH_SUB_TURN_RIGHT_ONLY", 125);
        d.Add("VEH_SUB_PITCH_UD", 126);
        d.Add("VEH_SUB_PITCH_UP_ONLY", 127);
        d.Add("VEH_SUB_PITCH_DOWN_ONLY", 128);
        d.Add("VEH_SUB_THROTTLE_UP", 129);
        d.Add("VEH_SUB_THROTTLE_DOWN", 130);
        d.Add("VEH_SUB_ASCEND", 131);
        d.Add("VEH_SUB_DESCEND", 132);
        d.Add("VEH_SUB_TURN_HARD_LEFT", 133);
        d.Add("VEH_SUB_TURN_HARD_RIGHT", 134);
        d.Add("VEH_SUB_MOUSE_CONTROL_OVERRIDE", 135);
        d.Add("VEH_PUSHBIKE_PEDAL", 136);
        d.Add("VEH_PUSHBIKE_SPRINT", 137);
        d.Add("VEH_PUSHBIKE_FRONT_BRAKE", 138);
        d.Add("VEH_PUSHBIKE_REAR_BRAKE", 139);
        d.Add("MELEE_ATTACK_LIGHT", 140);
        d.Add("MELEE_ATTACK_HEAVY", 141);
        d.Add("MELEE_ATTACK_ALTERNATE", 142);
        d.Add("MELEE_BLOCK", 143);
        d.Add("PARACHUTE_DEPLOY", 144);
        d.Add("PARACHUTE_DETACH", 145);
        d.Add("PARACHUTE_TURN_LR", 146);
        d.Add("PARACHUTE_TURN_LEFT_ONLY", 147);
        d.Add("PARACHUTE_TURN_RIGHT_ONLY", 148);
        d.Add("PARACHUTE_PITCH_UD", 149);
        d.Add("PARACHUTE_PITCH_UP_ONLY", 150);
        d.Add("PARACHUTE_PITCH_DOWN_ONLY", 151);
        d.Add("PARACHUTE_BRAKE_LEFT", 152);
        d.Add("PARACHUTE_BRAKE_RIGHT", 153);
        d.Add("PARACHUTE_SMOKE", 154);
        d.Add("PARACHUTE_PRECISION_LANDING", 155);
        d.Add("MAP", 156);
        d.Add("SELECT_WEAPON_UNARMED", 157);
        d.Add("SELECT_WEAPON_MELEE", 158);
        d.Add("SELECT_WEAPON_HANDGUN", 159);
        d.Add("SELECT_WEAPON_SHOTGUN", 160);
        d.Add("SELECT_WEAPON_SMG", 161);
        d.Add("SELECT_WEAPON_AUTO_RIFLE", 162);
        d.Add("SELECT_WEAPON_SNIPER", 163);
        d.Add("SELECT_WEAPON_HEAVY", 164);
        d.Add("SELECT_WEAPON_SPECIAL", 165);
        d.Add("SELECT_CHARACTER_MICHAEL", 166);
        d.Add("SELECT_CHARACTER_FRANKLIN", 167);
        d.Add("SELECT_CHARACTER_TREVOR", 168);
        d.Add("SELECT_CHARACTER_MULTIPLAYER", 169);
        d.Add("SAVE_REPLAY_CLIP", 170);
        d.Add("SPECIAL_ABILITY_PC", 171);
        d.Add("CELLPHONE_UP", 172);
        d.Add("CELLPHONE_DOWN", 173);
        d.Add("CELLPHONE_LEFT", 174);
        d.Add("CELLPHONE_RIGHT", 175);
        d.Add("CELLPHONE_SELECT", 176);
        d.Add("CELLPHONE_CANCEL", 177);
        d.Add("CELLPHONE_OPTION", 178);
        d.Add("CELLPHONE_EXTRA_OPTION", 179);
        d.Add("CELLPHONE_SCROLL_FORWARD", 180);
        d.Add("CELLPHONE_SCROLL_BACKWARD", 181);
        d.Add("CELLPHONE_CAMERA_FOCUS_LOCK", 182);
        d.Add("CELLPHONE_CAMERA_GRID", 183);
        d.Add("CELLPHONE_CAMERA_SELFIE", 184);
        d.Add("CELLPHONE_CAMERA_DOF", 185);
        d.Add("CELLPHONE_CAMERA_EXPRESSION", 186);
        d.Add("FRONTEND_DOWN", 187);
        d.Add("FRONTEND_UP", 188);
        d.Add("FRONTEND_LEFT", 189);
        d.Add("FRONTEND_RIGHT", 190);
        d.Add("FRONTEND_RDOWN", 191);
        d.Add("FRONTEND_RUP", 192);
        d.Add("FRONTEND_RLEFT", 193);
        d.Add("FRONTEND_RRIGHT", 194);
        d.Add("FRONTEND_AXIS_X", 195);
        d.Add("FRONTEND_AXIS_Y", 196);
        d.Add("FRONTEND_RIGHT_AXIS_X", 197);
        d.Add("FRONTEND_RIGHT_AXIS_Y", 198);
        d.Add("FRONTEND_PAUSE", 199);
        d.Add("FRONTEND_PAUSE_ALTERNATE", 200);
        d.Add("FRONTEND_ACCEPT", 201);
        d.Add("FRONTEND_CANCEL", 202);
        d.Add("FRONTEND_X", 203);
        d.Add("FRONTEND_Y", 204);
        d.Add("FRONTEND_LB", 205);
        d.Add("FRONTEND_RB", 206);
        d.Add("FRONTEND_LT", 207);
        d.Add("FRONTEND_RT", 208);
        d.Add("FRONTEND_LS", 209);
        d.Add("FRONTEND_RS", 210);
        d.Add("FRONTEND_LEADERBOARD", 211);
        d.Add("FRONTEND_SOCIAL_CLUB", 212);
        d.Add("FRONTEND_SOCIAL_CLUB_SECONDARY", 213);
        d.Add("FRONTEND_DELETE", 214);
        d.Add("FRONTEND_ENDSCREEN_ACCEPT", 215);
        d.Add("FRONTEND_ENDSCREEN_EXPAND", 216);
        d.Add("FRONTEND_SELECT", 217);
        d.Add("SCRIPT_LEFT_AXIS_X", 218);
        d.Add("SCRIPT_LEFT_AXIS_Y", 219);
        d.Add("SCRIPT_RIGHT_AXIS_X", 220);
        d.Add("SCRIPT_RIGHT_AXIS_Y", 221);
        d.Add("SCRIPT_RUP", 222);
        d.Add("SCRIPT_RDOWN", 223);
        d.Add("SCRIPT_RLEFT", 224);
        d.Add("SCRIPT_RRIGHT", 225);
        d.Add("SCRIPT_LB", 226);
        d.Add("SCRIPT_RB", 227);
        d.Add("SCRIPT_LT", 228);
        d.Add("SCRIPT_RT", 229);
        d.Add("SCRIPT_LS", 230);
        d.Add("SCRIPT_RS", 231);
        d.Add("SCRIPT_PAD_UP", 232);
        d.Add("SCRIPT_PAD_DOWN", 233);
        d.Add("SCRIPT_PAD_LEFT", 234);
        d.Add("SCRIPT_PAD_RIGHT", 235);
        d.Add("SCRIPT_SELECT", 236);
        d.Add("CURSOR_ACCEPT", 237);
        d.Add("CURSOR_CANCEL", 238);
        d.Add("CURSOR_X", 239);
        d.Add("CURSOR_Y", 240);
        d.Add("CURSOR_SCROLL_UP", 241);
        d.Add("CURSOR_SCROLL_DOWN", 242);
        d.Add("ENTER_CHEAT_CODE", 243);
        d.Add("INTERACTION_MENU", 244);
        d.Add("MP_TEXT_CHAT_ALL", 245);
        d.Add("MP_TEXT_CHAT_TEAM", 246);
        d.Add("MP_TEXT_CHAT_FRIENDS", 247);
        d.Add("MP_TEXT_CHAT_CREW", 248);
        d.Add("PUSH_TO_TALK", 249);
        d.Add("CREATOR_LS", 250);
        d.Add("CREATOR_RS", 251);
        d.Add("CREATOR_LT", 252);
        d.Add("CREATOR_RT", 253);
        d.Add("CREATOR_MENU_TOGGLE", 254);
        d.Add("CREATOR_ACCEPT", 255);
        d.Add("CREATOR_DELETE", 256);
        d.Add("ATTACK2", 257);
        d.Add("RAPPEL_JUMP", 258);
        d.Add("RAPPEL_LONG_JUMP", 259);
        d.Add("RAPPEL_SMASH_WINDOW", 260);
        d.Add("PREV_WEAPON", 261);
        d.Add("NEXT_WEAPON", 262);
        d.Add("MELEE_ATTACK1", 263);
        d.Add("MELEE_ATTACK2", 264);
        d.Add("WHISTLE", 265);
        d.Add("MOVE_LEFT", 266);
        d.Add("MOVE_RIGHT", 267);
        d.Add("MOVE_UP", 268);
        d.Add("MOVE_DOWN", 269);
        d.Add("LOOK_LEFT", 270);
        d.Add("LOOK_RIGHT", 271);
        d.Add("LOOK_UP", 272);
        d.Add("LOOK_DOWN", 273);
        d.Add("SNIPER_ZOOM_IN", 274);
        d.Add("SNIPER_ZOOM_OUT", 275);
        d.Add("SNIPER_ZOOM_IN_ALTERNATE", 276);
        d.Add("SNIPER_ZOOM_OUT_ALTERNATE", 277);
        d.Add("VEH_MOVE_LEFT", 278);
        d.Add("VEH_MOVE_RIGHT", 279);
        d.Add("VEH_MOVE_UP", 280);
        d.Add("VEH_MOVE_DOWN", 281);
        d.Add("VEH_GUN_LEFT", 282);
        d.Add("VEH_GUN_RIGHT", 283);
        d.Add("VEH_GUN_UP", 284);
        d.Add("VEH_GUN_DOWN", 285);
        d.Add("VEH_LOOK_LEFT", 286);
        d.Add("VEH_LOOK_RIGHT", 287);
        d.Add("REPLAY_START_STOP_RECORDING", 288);
        d.Add("REPLAY_START_STOP_RECORDING_SECONDARY", 289);
        d.Add("SCALED_LOOK_LR", 290);
        d.Add("SCALED_LOOK_UD", 291);
        d.Add("SCALED_LOOK_UP_ONLY", 292);
        d.Add("SCALED_LOOK_DOWN_ONLY", 293);
        d.Add("SCALED_LOOK_LEFT_ONLY", 294);
        d.Add("SCALED_LOOK_RIGHT_ONLY", 295);
        d.Add("REPLAY_MARKER_DELETE", 296);
        d.Add("REPLAY_CLIP_DELETE", 297);
        d.Add("REPLAY_PAUSE", 298);
        d.Add("REPLAY_REWIND", 299);
        d.Add("REPLAY_FFWD", 300);
        d.Add("REPLAY_NEWMARKER", 301);
        d.Add("REPLAY_RECORD", 302);
        d.Add("REPLAY_SCREENSHOT", 303);
        d.Add("REPLAY_HIDEHUD", 304);
        d.Add("REPLAY_STARTPOINT", 305);
        d.Add("REPLAY_ENDPOINT", 306);
        d.Add("REPLAY_ADVANCE", 307);
        d.Add("REPLAY_BACK", 308);
        d.Add("REPLAY_TOOLS", 309);
        d.Add("REPLAY_RESTART", 310);
        d.Add("REPLAY_SHOWHOTKEY", 311);
        d.Add("REPLAY_CYCLEMARKERLEFT", 312);
        d.Add("REPLAY_CYCLEMARKERRIGHT", 313);
        d.Add("REPLAY_FOVINCREASE", 314);
        d.Add("REPLAY_FOVDECREASE", 315);
        d.Add("REPLAY_CAMERAUP", 316);
        d.Add("REPLAY_CAMERADOWN", 317);
        d.Add("REPLAY_SAVE", 318);
        d.Add("REPLAY_TOGGLETIME", 319);
        d.Add("REPLAY_TOGGLETIPS", 320);
        d.Add("REPLAY_PREVIEW", 321);
        d.Add("REPLAY_TOGGLE_TIMELINE", 322);
        d.Add("REPLAY_TIMELINE_PICKUP_CLIP", 323);
        d.Add("REPLAY_TIMELINE_DUPLICATE_CLIP", 324);
        d.Add("REPLAY_TIMELINE_PLACE_CLIP", 325);
        d.Add("REPLAY_CTRL", 326);
        d.Add("REPLAY_TIMELINE_SAVE", 327);
        d.Add("REPLAY_PREVIEW_AUDIO", 328);
        d.Add("VEH_DRIVE_LOOK", 329);
        d.Add("VEH_DRIVE_LOOK2", 330);
        d.Add("VEH_FLY_ATTACK2", 331);
        d.Add("RADIO_WHEEL_UD", 332);
        d.Add("RADIO_WHEEL_LR", 333);
        d.Add("VEH_SLOWMO_UD", 334);
        d.Add("VEH_SLOWMO_UP_ONLY", 335);
        d.Add("VEH_SLOWMO_DOWN_ONLY", 336);
        d.Add("VEH_HYDRAULICS_CONTROL_TOGGLE", 337);
        d.Add("VEH_HYDRAULICS_CONTROL_LEFT", 338);
        d.Add("VEH_HYDRAULICS_CONTROL_RIGHT", 339);
        d.Add("VEH_HYDRAULICS_CONTROL_UP", 340);
        d.Add("VEH_HYDRAULICS_CONTROL_DOWN", 341);
        d.Add("VEH_HYDRAULICS_CONTROL_UD", 342);
        d.Add("VEH_HYDRAULICS_CONTROL_LR", 343);
        d.Add("SWITCH_VISOR", 344);
        d.Add("VEH_MELEE_HOLD", 345);
        d.Add("VEH_MELEE_LEFT", 346);
        d.Add("VEH_MELEE_RIGHT", 347);
        d.Add("MAP_POI", 348);
        d.Add("REPLAY_SNAPMATIC_PHOTO", 349);
        d.Add("VEH_CAR_JUMP", 350);
        d.Add("VEH_ROCKET_BOOST", 351);
        d.Add("VEH_FLY_BOOST", 352);
        d.Add("VEH_PARACHUTE", 353);
        d.Add("VEH_BIKE_WINGS", 354);
        d.Add("VEH_FLY_BOMB_BAY", 355);
        d.Add("VEH_FLY_COUNTER", 356);
        d.Add("VEH_TRANSFORM", 357);
        d.Add("QUAD_LOCO_REVERSE", 358);
        d.Add("RESPAWN_FASTER", 359);
        d.Add("HUDMARKER_SELECT", 360);
        _vkfInputs = d;
    }
}
