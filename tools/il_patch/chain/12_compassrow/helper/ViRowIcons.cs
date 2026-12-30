

using System;
using System.Drawing;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViRowIcons
{
    static bool _viRowIconsDone;        // the patcher's "already patched" marker
    static int _viIconsAlwaysAt;
    static bool _viIconsAlways;         // [VehicleCard] IconsAlways

    const int Row = 27;
    const string Label = "COMPASS";

    // ---------------------------------------------------------------- 1. the COMPASS row

    // the originals (the patcher points these at ViMenuLabelsCore and the others)
    public static string[] ViCore__ViMenuLabels(string[] labels) { return labels; }
    public static int[] ViCore__ViMenuRows(int[] rows, int labels) { return rows; }
    public static string ViCore__ViMenuValue(H hud, int i) { return ""; }
    public static void ViCore__ViMenuToggle(H hud, int i) { }

    public static string[] GTA6Hud__ViMenuLabels(string[] labels)
    {
        string[] a = ViCore__ViMenuLabels(labels);
        if (a.Length != Row) return a;      // only once, on GTA6Hud's 14 + the fork's 13
        string[] b = new string[Row + 1];
        Array.Copy(a, b, Row);
        b[Row] = Label;
        return b;
    }

    public static int[] GTA6Hud__ViMenuRows(int[] rows, int labels)
    {
        if (labels != Row + 1) return ViCore__ViMenuRows(rows, labels);
        int[] a = ViCore__ViMenuRows(rows, Row);
        int[] b = new int[a.Length + 1];
        Array.Copy(a, b, a.Length);
        b[a.Length] = Row;
        return b;
    }

    public static string GTA6Hud__ViMenuValue(H hud, int i)
    {
        if (i == Row) return H.ViMenuExtras(false, "COMPASS");
        return ViCore__ViMenuValue(hud, i);
    }

    public static void GTA6Hud__ViMenuToggle(H hud, int i)
    {
        if (i == Row) H.ViMenuExtras(true, "COMPASS");
        else ViCore__ViMenuToggle(hud, i);
    }

    // ---------------------------------------------------------------- 2. the vehicle icons

    // GTA6Hud's DrawVehicleCard, with the icons (its gauges) only when ViIconsShown says so.
    public static void GTA6Hud__DrawVehicleCard(H hud, Ped player)
    {
        hud._vehCardTop = 0f;
        if (!GTA6Hud.Ref.VehicleCardEnabled || !hud._assetsReady) return;
        if (!player.IsInVehicle())
        {
            hud._lastVehicleHandle = 0;
            hud._vehCardFullFor = 0f;
            return;
        }
        Vehicle veh = player.CurrentVehicle;
        if (veh == null || !veh.Exists()) return;
        if (veh.Handle != hud._lastVehicleHandle)
        {
            hud._lastVehicleHandle = veh.Handle;
            hud._vehCardFullFor = GTA6Hud.Ref.VehCardFullSeconds;
        }
        else if (hud._vehCardFullFor > 0f)
        {
            hud._vehCardFullFor -= Game.LastFrameTime;
        }
        bool full = hud._vehCardFullFor > 0f;
        bool gauges = !veh.Model.IsBicycle && (full || ViIconsShown(hud, veh));
        if ((!full && !gauges) || !hud.KitReady()) return;
        float w = hud.KitStackWidth();
        float left = hud.KitStackLeft();
        float cx = left + w * 0.5f;
        float bottom = hud.KitCardBottom();
        string text = "", text2 = "", make = "";
        if (full)
        {
            text = hud.VehicleMake(veh);
            make = text;
            text2 = veh.LocalizedName;
            if (string.IsNullOrEmpty(text2) || text2 == "NULL") text2 = veh.DisplayName;
            text2 = (text2 ?? "VEHICLE").ToUpperInvariant();
            if (text.Length == 0 || text2.StartsWith(text, StringComparison.OrdinalIgnoreCase))
            {
                text = text2;
                text2 = "";
            }
        }
        float h = full ? 110f : 36.7f;
        float top = bottom - h;
        if (full)
        {
            hud.PmTexAt("hud_vehinfo_bg", left, top, w, 110f, Color.White);
            string brand = hud.BrandTexture(make);
            if (brand != null)
            {
                float by = top + 36.6f - 60f;
                float bh = 73.3f;
                float v0 = (top - by) / 120f;
                float v1 = (top + bh - by) / 120f;
                hud.PmTexUvAt(brand, cx - 60f, top, 120f, bh, Color.FromArgb(70, 255, 255, 255), 0f, v0, 1f, v1);
            }
            hud.KitText(text, 'C', 28f, left, top + 4f, w, 30f, Color.White, 1);
            if (text2.Length > 0) hud.KitText(text2, 'C', 27f, left, top + 33f, w, 30f, Color.FromArgb(186, 255, 255, 255), 1);
        }
        if (gauges) hud.DrawVehicleGauges(veh, cx, top + h - 18.35f);
        hud._vehCardTop = top;
    }

    // GTA VI's icon timing without the card: GTA6Hud's peek, or a low engine or tank; or always, by the setting.
    static bool ViIconsShown(H hud, Vehicle veh)
    {
        int now = Game.GameTime;
        if (now >= _viIconsAlwaysAt || now < _viIconsAlwaysAt - 5000)
        {
            _viIconsAlwaysAt = now + 2000;
            try { _viIconsAlways = hud.Settings.GetValue("VehicleCard", "IconsAlways", false); }
            catch { _viIconsAlways = false; }
        }
        if (_viIconsAlways) return true;
        if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 20)) return true;
        float low = GTA6Hud.Ref.VehGaugeLowFrac;
        if (veh.EngineHealth / 1000f <= low) return true;
        return hud.FuelFraction(veh) <= low;
    }
}
