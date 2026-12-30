using System.Drawing;
using GTA;
using GTA.Math;
using GTA.Native;
using System.Windows.Forms;
using H = GTA6Hud.GTA6Hud;

static class ViInput
{
    static bool _viInputDone;
    static bool _v13Front, _v13Help, _v13Type, _v13Shop, _v13Bars, _v13Save, _v13Pad, _v13Bank;
    static void V13Load()
    {
        if (_viInputDone || H._viTgHud == null || H._viTgHud.Settings == null) return;
        var s = H._viTgHud.Settings;
        _v13Front = s.GetValue("Trunk", "FrontStorage", true);
        _v13Help = s.GetValue("Menus", "YieldToHelp", true);
        _v13Shop = s.GetValue("Menus", "NativeShopContext", false);
        _v13Type = s.GetValue("Menus", "IgnoreKeysWhileTyping", true);
        _v13Bars = s.GetValue("TopLeft", "ClearHelpText", true);
        _v13Save = s.GetValue("Settings", "SaveStatusBars", true);
        _v13Pad = s.GetValue("Controller", "PauseGlyphs", true);
        _v13Bank = s.GetValue("Branding", "BankBackdrop", true);
        _viInputDone = true;
    }
    static bool V13Front(Vehicle car)
    {
        V13Load();
        if (!_v13Front || car == null || !car.Exists()) return false;
        var model = (VehicleHash)car.Model.Hash;
        return (model == VehicleHash.Adder || model == VehicleHash.Ninef || model == VehicleHash.Ninef2)
            && Function.Call<bool>(Hash.GET_IS_DOOR_VALID, car, 4);
    }
    static int V13CurrentLid() => H._viTgHud != null && V13Front(H._viTgHud._trunkVehicle) ? 4 : 5;
    static Vector3 ViCore__BootPosition(Vehicle car) => Vector3.Zero;
    static Vector3 GTA6Hud__BootPosition(Vehicle car)
    {
        if (!V13Front(car)) return ViCore__BootPosition(car);
        return car.GetOffsetPosition(new Vector3(0f, car.Model.Dimensions.frontTopRight.Y * .86f, 0f));
    }
    static void ViCore__OpenTrunkLid(Vehicle car) {}
    static void GTA6Hud__OpenTrunkLid(Vehicle car)
    {
        if (!V13Front(car)) { ViCore__OpenTrunkLid(car); return; }
        Function.Call(Hash.SET_VEHICLE_DOOR_CONTROL, car, 4, 1, 1f);
        Function.Call(Hash.SET_VEHICLE_DOOR_OPEN, car, 4, false, false);
    }
    static bool ViCore__UpdateHood(H hud, Ped p) => false;
    static bool GTA6Hud__UpdateHood(H hud, Ped p)
    {
        V13Load();
        if (_v13Front && GTA6Hud.Ref.TrunkEnabled && !Game.IsMissionActive && !p.IsInVehicle()
            && V13Front(World.GetClosestVehicle(p.Position, 4.5f))) return false;
        return ViCore__UpdateHood(hud,p);
    }
    static bool ViCore__ViKeyDown(Keys key) => false;
    static bool GTA6Hud__ViKeyDown(Keys key)
    {
        if (!ViCore__ViKeyDown(key)) return false;
        V13Load();
        return !_v13Type || Function.Call<int>(Hash.UPDATE_ONSCREEN_KEYBOARD) != 0;
    }
    static void ViCore__DrawTopLeftBarsCoreCore(H hud, Ped p) {}
    static void GTA6Hud__DrawTopLeftBarsCoreCore(H hud, Ped p)
    {
        V13Load();
        if (!_v13Bars || !Function.Call<bool>(Hash.IS_HELP_MESSAGE_BEING_DISPLAYED))
            ViCore__DrawTopLeftBarsCoreCore(hud,p);
    }
    static bool V13Yield(H hud)
    {
        V13Load();
        return hud._wPhase == 0 && (_v13Shop || (_v13Help && Function.Call<bool>(Hash.IS_HELP_MESSAGE_BEING_DISPLAYED)));
    }
    static void ViCore__VshHold(H hud, Ped p) {}
    static void GTA6Hud__VshHold(H hud, Ped p)
    {
        if (V13Yield(hud)) { H._vshLatched = null; H._vshLogged = null; return; }
        ViCore__VshHold(hud,p);
    }
    static void ViCore__DrawWardrobePromptCoreCore(H hud, Ped p) {}
    static void GTA6Hud__DrawWardrobePromptCoreCore(H hud, Ped p)
    {
        if (!V13Yield(hud)) ViCore__DrawWardrobePromptCoreCore(hud,p);
    }
    static void ViCore__DrawLockerPromptCore(H hud, Ped p) {}
    static void GTA6Hud__DrawLockerPromptCore(H hud, Ped p)
    {
        if (!V13Yield(hud)) ViCore__DrawLockerPromptCore(hud,p);
    }
    static int ViCore__VhRow(string key) => -1;
    static int GTA6Hud__VhRow(string key)
    {
        V13Load();
        if (_v13Save && key == "Hud/StatusBars") return 1;
        return ViCore__VhRow(key);
    }
    static void GTA6Hud__SettingsToggle(H hud, int row)
    {
        hud.SettingsToggleCore(row);
        var s = hud.Settings;
        if (s == null) return;
        V13Load();
        if (row == 1)
        {
            // The core already saved Settings/StatusBars. Only mirror an existing legacy alias.
            if (_v13Save && s.GetValue<string>("Hud","StatusBars",null) == null) return;
            s.SetValue("Hud", "StatusBars", hud._barsOn);
        }
        else if (row == 4) s.SetValue("Hud", "VehicleCard", GTA6Hud.Ref.VehicleCardEnabled);
        else return;
        H.ViSaveSettings(s);
    }
    static bool ViCore__PmIconCoreCore(H hud, string key, float x, float y, float size, Color c, float rot) => false;
    static bool GTA6Hud__PmIconCoreCore(H hud, string key, float x, float y, float size, Color c, float rot)
    {
        if (key != null && key.StartsWith("I:glyph_") && rot == 0f)
        {
            V13Load();
            if (_v13Pad && !H.VkfPs())
            {
                string file = GTA6Hud.HudAssets.GlyphFileFor(key.Substring(8));
                if (file != null && hud.GetNamedIcon(file) != null)
                {
                    hud.SpriteRect(file, x - size * .5f, y - size * .5f, size, size, c);
                    return true;
                }
            }
        }
        return ViCore__PmIconCoreCore(hud,key,x,y,size,c,rot);
    }
    static void ViCore__AtmTex(H hud, string tex, float x, float y, float w, float h, Color c) {}
    static void GTA6Hud__AtmTex(H hud, string tex, float x, float y, float w, float h, Color c)
    {
        V13Load();
        if (_v13Bank && H.VbrV())
        {
            if (tex == "atm_bg" || tex == "atm_welcome")
            {
                hud.AtmRect(x,y,w,h,Color.FromArgb(c.A,34,38,48));
                hud.AtmRect(x,y+h-8,w,8,Color.FromArgb(c.A,184,35,46));
                if (tex == "atm_welcome") hud.AtmText("MAZE BANK",'B',52f,1f,544.5f,410f,c,1);
                return;
            }
            if (tex == "atm_logo" || tex == "atm_mark")
            {
                if (tex == "atm_logo") hud.AtmText("MAZE BANK",'B',46f,1f,x+w*.5f,y+h*.55f,c,1);
                else hud.AtmRect(x,y,w,h,Color.FromArgb(c.A,184,35,46));
                return;
            }
        }
        ViCore__AtmTex(hud,tex,x,y,w,h,c);
    }
}
