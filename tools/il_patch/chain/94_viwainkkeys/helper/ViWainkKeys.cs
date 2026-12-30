

using System;
using System.Drawing;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;
using Ref = GTA6Hud.Ref;

public static class ViWainkKeys
{
    public static bool _viWainkKeysDone;
    public static int _vwkPad;
    public static bool _vwkCfgRead;
    public static int _vwkCfgAt;

    static string VwkGlyph(int control)
    {
        switch (control)
        {
            case 26: return "r3";
            case 44: return "r1";
            case 51: return "dpad_right";
            default: return null;
        }
    }

    public static void GTA6Hud__UpdateWaink(H h, Ped player)
    {
        if (!Ref.WainkEnabled || player == null || !player.Exists() || player.IsDead) return;
        if (player.IsInVehicle())
        {
            h._wainkTarget = null;
            return;
        }
        Vehicle car = h.NearestScannable(player);
        if (car == null)
        {
            h._wainkTarget = null;
            return;
        }
        if (car.Driver != null && car.Driver.Exists() && !car.Driver.IsDead) return;
        h._wainkTarget = car;
        int now = H.VtTick();
        if (!_vwkCfgRead || now - _vwkCfgAt > 2000 || now - _vwkCfgAt < 0)
        {
            _vwkCfgRead = true;
            _vwkCfgAt = now;
            try { H._vwsKey = H.VwsParse(h.Settings.GetValue("Waink", "ScanKey", "I"), Keys.I); } catch { H._vwsKey = Keys.I; }
            try { _vwkPad = h.Settings.GetValue("Waink", "ScanPadControl", 26); } catch { _vwkPad = 26; }
            if (_vwkPad < 0 || _vwkPad > 360) _vwkPad = -1;
        }
        bool pad = !Function.Call<bool>(Hash.IS_USING_KEYBOARD_AND_MOUSE, 2);
        bool pressed;
        if (pad)
        {
            pressed = false;
            if (_vwkPad >= 0)
            {
                // R3 (look behind) is WAiNK's only while it has a car to scan
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, _vwkPad, true);
                pressed = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, _vwkPad);
            }
        }
        else pressed = H._vwsKey != Keys.None && H.ViKeyDown(H._vwsKey);
        int t = Game.GameTime;
        if (pressed)
        {
            H._vwsAt = t;
            H._vwsCar = car.Handle;
        }
        if (H._vwsCar == car.Handle && t - H._vwsAt >= 0 && t - H._vwsAt < Ref.WainkPanelMs) H.VwsPanel(h, car);
        else H.VwsHint(h, car, pad);
    }

    public static void GTA6Hud__VwsHint(H h, Vehicle car, bool pad)
    {
        if (pad ? _vwkPad < 0 : H._vwsKey == Keys.None) return;
        Vector3 pos = car.Position + new Vector3(0f, 0f, 1.1f);
        if (!GTA.UI.Screen.IsSphereVisible(pos, 0.4f)) return;
        PointF s = H.ViW2S(pos, true);
        if (s.X <= 0f && s.Y <= 0f) return;
        h.DrawWorldMarker(H.FromSprite(s.X), H.FromSprite(s.Y), "SCAN", VwkGlyph(_vwkPad), H._vwsKey.ToString(), false, false, true);
    }
}
