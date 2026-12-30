using System;
using System.Reflection;
using GTA;
using GTA.Native;

namespace ViExtras
{

    public sealed class WheelHeadlights : Script
    {
        private const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Shared = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const int Headlight = 74;       // INPUT_VEH_HEADLIGHT
        private const int DpadRight = 190;      // INPUT_FRONTEND_RIGHT, GTA6Hud's default VehicleOpenControl
        private const int TapMs = 250;          // GTA6Hud opens the wheel after 180 ms held
        private const int GiveUpMs = 60000;     // GTA6Hud not found by then: stop looking

        private bool _looked, _down, _opened, _logged;
        private long _lookUntil = -1, _downAt;
        private int _pass;
        private readonly bool _releaseTap;
        private object _hud;
        private FieldInfo _open, _off, _ctl;

        public WheelHeadlights()
        {
            Paths.Init(this);
            if (!Config.Get("WeaponWheel", "HeadlightsOnTap", true)) return;
            _releaseTap = Config.Get("WeaponWheel", "ReleaseTap", true);
            Tick += OnTick;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!Look()) return;
            Ped p = Game.Player.Character;
            bool inCar = p != null && p.Exists() && p.IsInVehicle();
            if (!inCar || Game.LastInputMethod != InputMethod.GamePad || !Clash() || RadioWheel.IsOpen || Game.IsPaused)
            {
                _down = false;
                _pass = 0;
                return;
            }
            bool down = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, DpadRight)
                        || Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, DpadRight);
            // A tap sends control 74 on release. Do not disable it on that same tick.
            if (_pass > 0) _pass--;
            else if (!_releaseTap || down || !_down || _opened || RealTime.Ms - _downAt > TapMs)
                Game.DisableControlThisFrame(Control.VehicleHeadlight);
            if (down && !_down)
            {
                _downAt = RealTime.Ms;
                _opened = false;
            }
            // not a tap of its own: the wheel opened, or it's a chord (RB: the character cards; D-pad Left: the radio wheel)
            if (down && (Get(_open) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 206)
                              || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 189))) _opened = true;
            if (!down && _down && !_opened && RealTime.Ms - _downAt <= TapMs)
            {
                Function.Call(Hash.SET_CONTROL_VALUE_NEXT_FRAME, 0, Headlight, 1f);
                _pass = 2;   // the next two frames: GTA sees the press and its release
                if (!_logged)
                {
                    _logged = true;
                    Log.Write("WheelHeadlights", "a tap of D-pad Right in a vehicle went to GTA's headlights (logged once)");
                }
            }
            _down = down;
        }

        // GTA6Hud's wheel is on, and opens on D-pad Right in a vehicle
        private bool Clash()
        {
            // beta 11: also while the button is only pointed elsewhere for a moment (ViSwitch waits 350 ms for RB after
            // D-pad Right goes down, which was every tap: the tap then never reached the headlights)
            try { return !(bool)_off.GetValue(_off.IsStatic ? null : _hud) && ((int)_ctl.GetValue(null) == DpadRight || HudBridge.VehicleWheelButtonHeldFrom == DpadRight); }
            catch { return false; }
        }

        private bool Get(FieldInfo f)
        {
            try { return (bool)f.GetValue(_hud); }
            catch { return false; }
        }

        // GTA6Hud's wheel, its off switch and its vehicle button, found once; nothing happens if any is missing
        private bool Look()
        {
            if (_looked) return _hud != null;
            if (_lookUntil < 0) _lookUntil = RealTime.Ms + GiveUpMs;
            object hud = HudBridge.Gta6Hud();
            if (hud == null)
            {
                if (RealTime.Ms > _lookUntil) _looked = true;
                return false;
            }
            _looked = true;
            Type t = hud.GetType(), refs = t.Assembly.GetType("GTA6Hud.Ref", false);
            _open = t.GetField("_wheelOpen", Own);
            _off = t.GetField("_viWheelOff", Shared) ?? t.GetField("_viWheelOff", Own);
            _ctl = refs?.GetField("WheelVehicleOpenControl", Shared);
            bool ok = _open?.FieldType == typeof(bool) && _off?.FieldType == typeof(bool) && _ctl?.FieldType == typeof(int);
            Log.Write("WheelHeadlights", ok ? "found GTA6Hud's wheel; in a vehicle on a pad D-pad Right held is the wheel, a tap the headlights"
                                            : "GTA6Hud's wheel isn't as expected; the headlights are left as they are");
            if (ok) _hud = hud;
            return ok;
        }
    }
}
