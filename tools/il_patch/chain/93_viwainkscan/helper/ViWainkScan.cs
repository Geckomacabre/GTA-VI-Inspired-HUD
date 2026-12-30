

using System;
using System.Drawing;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;
using Lay = GTA6Hud.Lay;
using Ref = GTA6Hud.Ref;
using RefColor = GTA6Hud.RefColor;

public static class ViWainkScan
{
    public static bool _viWainkScanDone;
    public static int ViPromptFrame;
    public static Keys _vwsKey;
    public static bool _vwsCfgRead;
    public static int _vwsCfgAt;
    public static int _vwsAt;
    public static int _vwsCar;
    public static int _vrkCode;
    public static bool _vrkCfgRead;
    public static int _vrkCfgAt;

    static Keys VwsParse(string s, Keys def)
    {
        if (s == null) return def;
        s = s.Trim();
        if (s.Length == 0) return def;
        if (string.Equals(s, "None", StringComparison.OrdinalIgnoreCase)) return Keys.None;
        Keys k;
        if (Enum.TryParse(s, true, out k)) return k;
        return def;
    }

    // ---------------------------------------------------------------- N21: WAiNK only scans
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
        if (!_vwsCfgRead || now - _vwsCfgAt > 2000 || now - _vwsCfgAt < 0)
        {
            _vwsCfgRead = true;
            _vwsCfgAt = now;
            try { _vwsKey = VwsParse(h.Settings.GetValue("Waink", "ScanKey", "Q"), Keys.Q); } catch { _vwsKey = Keys.Q; }
        }
        bool pad = !Function.Call<bool>(Hash.IS_USING_KEYBOARD_AND_MOUSE, 2);
        bool pressed = pad ? Game.IsControlJustPressed(GTA.Control.Cover) : (_vwsKey != Keys.None && H.ViKeyDown(_vwsKey));
        int t = Game.GameTime;
        if (pressed)
        {
            _vwsAt = t;
            _vwsCar = car.Handle;
        }
        if (_vwsCar == car.Handle && t - _vwsAt >= 0 && t - _vwsAt < Ref.WainkPanelMs) VwsPanel(h, car);
        else VwsHint(h, car, pad);
    }

    static void VwsHint(H h, Vehicle car, bool pad)
    {
        if (!pad && _vwsKey == Keys.None) return;
        Vector3 pos = car.Position + new Vector3(0f, 0f, 1.1f);
        if (!GTA.UI.Screen.IsSphereVisible(pos, 0.4f)) return;
        PointF s = H.ViW2S(pos, true);
        if (s.X <= 0f && s.Y <= 0f) return;
        h.DrawWorldMarker(H.FromSprite(s.X), H.FromSprite(s.Y), "SCAN", "r1", _vwsKey.ToString(), false, false, true);
    }

    static void VwsPanel(H h, Vehicle car)
    {
        float w = Lay.U(Ref.WainkPanelW);
        float rh = Lay.U(Ref.WainkRowH);
        float x = Lay.CanvasWidth - w - Lay.U(Ref.WainkPanelRight);
        float y = Lay.U(Ref.WainkPanelTop);
        h.RoundPanel(x, y, w, rh * 3.6f, Lay.U(6f), RefColor.WainkPanel);
        float lx = x + Lay.U(10f);
        float rx = x + w - Lay.U(10f);
        float ty = y + Lay.U(7f);
        h.DrawTextAtCanvasY("WAiNK", lx, ty, Ref.WainkTitleCap, RefColor.WainkTitle, Alignment.Left);
        h.DrawTextAtCanvasY(car.LocalizedName.ToUpperInvariant(), rx, ty, Ref.WainkTitleCap, RefColor.WainkText, Alignment.Right);
        ty += rh * 1.5f;
        // GTA's own lock state, read only: 0 none, 1 unlocked, 2 and up locked in some way
        bool locked = Function.Call<int>(Hash.GET_VEHICLE_DOOR_LOCK_STATUS, car) >= 2;
        h.Row(lx, rx, ref ty, rh, "LOCKED", locked ? "YES" : "NO", locked ? RefColor.WainkWarn : RefColor.WainkGood);
        bool tracker = false;
        try
        {
            H.CarProfile p = h.ProfileOf(car);
            tracker = p != null && p.Tracker;
        }
        catch { }
        h.Row(lx, rx, ref ty, rh, "TRACKER", tracker ? "YES" : "NO", tracker ? RefColor.WainkBad : RefColor.WainkGood);
    }

    // ---------------------------------------------------------------- N59: the reload key
    public static int ViReloadKeyCode()
    {
        int now = H.VtTick();
        if (!_vrkCfgRead || now - _vrkCfgAt > 2000 || now - _vrkCfgAt < 0)
        {
            _vrkCfgRead = true;
            _vrkCfgAt = now;
            Keys k = Keys.F10;
            try
            {
                H h = H._vwHud;
                if (h != null) k = VwsParse(h.Settings.GetValue("Settings", "ReloadKey", "F10"), Keys.F10);
            }
            catch { }
            _vrkCode = k == Keys.None ? -1 : (int)k;
        }
        return _vrkCode;
    }

    // ---------------------------------------------------------------- N55: an E / Square prompt is on screen
    // DrawViBadge's own body, kept by the patcher as DrawViBadgeCore (calls to this stub go there)
    public static void ViCore__DrawViBadge(H h, float cx, float cy, float D, string glyph, string key, bool enabled, float hold, int alpha, bool world) { }
    public static void GTA6Hud__DrawViBadge(H h, float cx, float cy, float D, string glyph, string key, bool enabled, float hold, int alpha, bool world)
    {
        if (enabled && (world || hold >= 0f) && (key == "E" || glyph == "square"))
        {
            try { ViPromptFrame = Function.Call<int>(Hash.GET_FRAME_COUNT); } catch { }
        }
        ViCore__DrawViBadge(h, cx, cy, D, glyph, key, enabled, hold, alpha, world);
    }
}
